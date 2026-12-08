using System;
using BepInEx;
using BepInEx.Configuration;
using Gameplay.Rebuilding.Split;
using HarmonyLib;

[BepInPlugin("ling.ifz.buildinglimits", "IFZ Building Limits", "1.0.0")]
public sealed class BuildingLimits : BaseUnityPlugin
{
    private static ConfigEntry<bool> unlimitedArea;
    private static ConfigEntry<bool> relaxedSplit;

    private void Awake()
    {
        unlimitedArea = Config.Bind("Construction", "RemoveFootprintCap", true, "解除自建建筑占地面积上限");
        relaxedSplit = Config.Bind("Splitting", "AllowSmallOrComplexParts", true, "允许分割出较小、较窄或形状复杂的房屋");
        var harmony = new Harmony("ling.ifz.buildinglimits");
        Patch(harmony, "Gameplay.Rebuilding.CustomBuildings.CustomBuildingData",
            "IsBelowMaximalAreaSize", Type.EmptyTypes, "AreaPostfix");
        Patch(harmony, "Gameplay.Rebuilding.Split.BuildingSplitHandler",
            "CheckWrongDimensions", new[] { typeof(SplitFailReason).MakeByRefType() }, "SplitPostfix");
    }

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
