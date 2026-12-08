using System;
using BepInEx;
using HarmonyLib;

[BepInPlugin("ling.ifz.flatterrain", "IFZ Flat Terrain", "1.0.0")]
public sealed class FlatTerrain : BaseUnityPlugin
{
    private void Awake()
    {
        var map = AccessTools.TypeByName("MapEssentials.Map");
        var getter = map == null ? null : AccessTools.PropertyGetter(map, "TerrainElevationState");
        if (getter == null || getter.ReturnType != typeof(bool))
        {
            Logger.LogWarning("Terrain elevation switch unavailable in this game version.");
            return;
        }
        new Harmony("ling.ifz.flatterrain").Patch(getter,
            prefix: new HarmonyMethod(typeof(FlatTerrain), "ForceFlatTerrain"));
        Logger.LogInfo("Patched TerrainElevationState");
    }

    private static bool ForceFlatTerrain(ref bool __result)
    {
        __result = false;
        return false;
    }
}
