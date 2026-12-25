using System;
using System.Collections;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;

internal static class SyncOrbitChecks
{
    // Only in the offline verifier. Replace the two lookups that need a running
    // game and a native vertex buffer, keeping the real IRBM methods patched.
    static object grid;
    static bool Grid(ref object __result)
    {
        __result = grid;
        return false;
    }

    static bool Center(object __0, ref Vector3 __result)
    {
        int tile = (int)__0.GetType().GetField("tileId").GetValue(__0);
        __result = new Vector3(tile == 1 ? 120 : -120, 0, 0);
        return false;
    }

    public static void Run(Assembly mod, Assembly irbm)
    {
        var game = Assembly.Load("Assembly-CSharp");
        var orbit = mod.GetType("GoldenDome.SyncOrbit", true);
        var single = mod.GetType("GoldenDome.OrbitalSatellite", true);
        var tile = game.GetType("RimWorld.Planet.PlanetTile", true);
        var gridType = game.GetType("RimWorld.Planet.WorldGrid", true);
        object Empty(Type type) => RuntimeHelpers.GetUninitializedObject(type);
        void Set(object obj, string name, object value) => AccessTools.Field(obj.GetType(), name).SetValue(obj, value);
        void Require(bool ok, string test)
        {
            if (!ok) throw new Exception("Sync orbit: " + test);
        }
        grid = Empty(gridType);
        var surface = Empty(AccessTools.Field(gridType, "surface").FieldType);
        Set(grid, "surface", surface);
        var layers = (IDictionary)Activator.CreateInstance(AccessTools.Field(gridType, "planetLayers").FieldType);
        layers.Add(0, surface);
        Set(grid, "planetLayers", layers);
        var mock = new Harmony("goldendome.offline.surface");
        mock.Patch(AccessTools.PropertyGetter(game.GetType("Verse.Find", true), "WorldGrid"),
            prefix: new HarmonyMethod(typeof(SyncOrbitChecks), nameof(Grid)));
        mock.Patch(AccessTools.Method(gridType, "GetTileCenter", new[] { tile }),
            prefix: new HarmonyMethod(typeof(SyncOrbitChecks), nameof(Center)));
        Require((bool)AccessTools.Property(orbit, "Ready").GetValue(null), "patches");

        void Move(object obj, int id) => Set(obj, "tile", Activator.CreateInstance(tile, id));
        object Probe(int id)
        {
            var obj = Empty(single);
            var def = Empty(AccessTools.Field(single, "def").FieldType);
            Set(def, "defName", "GD_SyncProbe_Object");
            Set(obj, "def", def);
            Move(obj, id);
            return obj;
        }
        var probe = Probe(1);
        var site = Probe(1);
        var ai = AccessTools.Method(irbm.GetType("IRBM.AIFactionMissileUtility", true), "IsSatelliteTargetable");
        var future = AccessTools.Method(single, "GetFuturePosition");
        Vector3 Draw(object obj) => (Vector3)single.GetProperty("DrawPos").GetValue(obj);
        bool Visible() => (bool)ai.Invoke(null, new[] { site, probe });
        Require(Visible(), "overhead");
        foreach (int id in new[] { 1, 2 })
        {
            Move(probe, id);
            var expected = new Vector3(id == 1 ? 220 : -220, 0, 0);
            foreach (float t in new[] { 0f, 80f, 60000f, 180000f })
            {
                Set(probe, "orbitAngle", t % 359);
                Require(Draw(probe) == expected && (Vector3)future.Invoke(probe, new object[] { t }) == expected,
                    "position and lead");
            }
            Require(Draw(Probe(id)) == expected, "rebuild from tile");
        }
        Require(!Visible(), "below horizon");
        var ordinary = AccessTools.Field(single, "def").GetValue(probe);
        foreach (string name in new[] { "GD_WarningSat_Object", "GD_Shiyan33_Object" })
        {
            Set(ordinary, "defName", name);
            Require((bool)AccessTools.Method(orbit, "Predict").Invoke(null, new object[] { probe, Vector3.zero })
                && (bool)AccessTools.Method(orbit, "Targetable").Invoke(null, new object[] { site, probe, false }),
                "ordinary satellite pass-through");
        }
        Console.WriteLine("PASS fixed height, relocation, prediction, rebuild, AI horizon, ordinary satellite pass-through");
    }
}
