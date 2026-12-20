using System;
using BepInEx;
using BepInEx.Configuration;
using Gameplay.Rebuilding.Split;
using HarmonyLib;
using Gameplay.Rebuilding.CustomBuildings;
using GameCustomization;
using UnityEngine;
using UnityEngine.UI;

[assembly: System.Reflection.AssemblyVersion("1.2.1.0")]

[BepInPlugin("ling.ifz.buildinglimits", "IFZ Building Limits", "1.2.1")]
public sealed class BuildingLimits : BaseUnityPlugin
{
    private static ConfigEntry<bool> unlimitedArea;
    private static ConfigEntry<bool> relaxedSplit;

    private void Awake()
    {
        unlimitedArea = Config.Bind("Construction", "RemoveFootprintCap", true, "解除自建建筑占地面积上限");
        relaxedSplit = Config.Bind("Splitting", "AllowSmallOrComplexParts", true, "允许分割出较小、较窄或形状复杂的房屋");
        var harmony = new Harmony("ling.ifz.buildinglimits");
        TerrainSettings.Install(harmony);
        if (Config.Bind("Construction", "HeightLimit120m", true, "将自建建筑高度上限设为 120 米").Value)
        {
            try
            {
                var panel = AccessTools.TypeByName("UI.InfoPanels.BuildingCustomizationInfoPanel");
                var inject = panel == null ? null : AccessTools.DeclaredMethod(panel, "Inject");
                if (inject == null || inject.GetParameters().Length == 0 ||
                    inject.GetParameters()[0].ParameterType != typeof(CustomBuildingConfig))
                    Logger.LogWarning("Unsupported game version: building height configuration");
                else
                {
                    harmony.Patch(inject, prefix: new HarmonyMethod(typeof(BuildingLimits), "HeightPrefix"));
                    Logger.LogInfo("Patched custom building height limit (120 m)");
                }
            }
            catch (Exception error) { Logger.LogError("Height limit: " + error); }
        }
        Patch(harmony, "Gameplay.Rebuilding.CustomBuildings.CustomBuildingData",
            "IsBelowMaximalAreaSize", Type.EmptyTypes, "AreaPostfix");
        Patch(harmony, "Gameplay.Rebuilding.Split.BuildingSplitHandler",
            "CheckWrongDimensions", new[] { typeof(SplitFailReason).MakeByRefType() }, "SplitPostfix");
    }

    private void Start() { TerrainSettings.RemoveLegacyOverride(); }

    private void Patch(Harmony harmony, string typeName, string method, Type[] arguments, string postfix)
    {
        try
        {
            var type = AccessTools.TypeByName(typeName);
            var target = type == null ? null : AccessTools.DeclaredMethod(type, method, arguments);
            if (target == null || target.ReturnType != typeof(bool))
            {
                Logger.LogWarning("Unsupported game version: " + typeName + "." + method);
                return;
            }
            harmony.Patch(target, postfix: new HarmonyMethod(typeof(BuildingLimits), postfix));
            Logger.LogInfo("Patched " + method);
        }
        catch (Exception error)
        {
            Logger.LogError(method + ": " + error);
        }
    }

    // Apply before slider initialization so shape confirmation reads the same limit.
    private static void HeightPrefix(CustomBuildingConfig __0)
    {
        if (__0 != null) __0.MaxBuildingHeight = 120f;
    }

    private static void AreaPostfix(ref bool __result)
    {
        if (unlimitedArea.Value)
            __result = true;
    }

    private static void SplitPostfix(ref bool __result, ref SplitFailReason __0)
    {
        if (relaxedSplit.Value && __result &&
            (__0 == SplitFailReason.SmallSurface || __0 == SplitFailReason.WrongDimensions))
        {
            __0 = SplitFailReason.None;
            __result = false;
        }
    }
}

internal static class TerrainSettings
{
    internal static void Install(Harmony harmony)
    {
        harmony.Patch(AccessTools.Method(typeof(GameCustomize), "Initialize"),
            prefix: new HarmonyMethod(typeof(TerrainSettings), "DefaultOff"));
        harmony.Patch(AccessTools.Method(typeof(MoreSettings), "Open"),
            postfix: new HarmonyMethod(typeof(TerrainSettings), "ShowToggle"));
    }

    private static void DefaultOff(GameCustomizeConfig ____gameCustomizeConfig)
    {
        if (____gameCustomizeConfig != null)
            ____gameCustomizeConfig.defaultTerrainElevation = false;
        RemoveLegacyOverride();
    }

    private static void ShowToggle(TerrainElevation ___terrainElevation, GameCustomize ____customize, FriendlyFire ___friendlyFire)
    {
        RemoveLegacyOverride();
        if (___terrainElevation == null || ____customize == null) return;

        // Align the restored row with Friendly Fire, one native row below it.
        if (___friendlyFire != null)
        {
            var target = ___terrainElevation.transform as RectTransform;
            var reference = ___friendlyFire.transform as RectTransform;
            if (target != null && reference != null)
            {
                var parent = reference.parent;
                if (target.parent != parent) target.SetParent(parent, false);
                target.anchorMin = reference.anchorMin;
                target.anchorMax = reference.anchorMax;
                target.pivot = reference.pivot;
                target.sizeDelta = reference.sizeDelta;
                target.localScale = reference.localScale;
                target.anchoredPosition3D = reference.anchoredPosition3D - new Vector3(0, Mathf.Max(48f, reference.rect.height + 24f), 0);
                target.SetSiblingIndex(reference.GetSiblingIndex() + 1);
            }
        }
        ___terrainElevation.gameObject.SetActive(true);
        var toggle = AccessTools.Field(typeof(TerrainElevation), "toggle").GetValue(___terrainElevation) as Toggle;
        if (toggle != null)
        {
            toggle.gameObject.SetActive(true);
            toggle.interactable = true;
            toggle.SetIsOnWithoutNotify(____customize.TerrainElevation);
        }
    }

    internal static void RemoveLegacyOverride()
    {
        var map = AccessTools.TypeByName("MapEssentials.Map");
        var getter = map == null ? null : AccessTools.PropertyGetter(map, "TerrainElevationState");
        if (getter != null)
            new Harmony("ling.ifz.buildinglimits").Unpatch(getter, HarmonyPatchType.Prefix, "ling.ifz.flatterrain");
    }
}



