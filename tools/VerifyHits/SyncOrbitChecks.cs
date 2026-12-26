using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;

internal static class SyncOrbitChecks
{
    // Simulate the clock, surface and tile index only in the offline verifier.
    static object grid, clock;
    static bool Clock(ref object __result)
    {
        __result = clock;
        return false;
    }

    static bool Bounds(object __0, ref bool __result)
    {
        __result = (int)__0.GetType().GetField("tileId").GetValue(__0) is 1 or 2;
        return false;
    }

    // Simulate a known projection from orbit tile 77 to surface tile 2.
    static bool Closest(object[] __args, ref bool __result)
    {
        var query = __args[0];
        object Read(string field) => query.GetType().GetField(field).GetValue(query);
        var origin = Read("origin");
        __result = (int)origin.GetType().GetField("tileId").GetValue(origin) == 77
            && !(bool)Read("reachable") && !(bool)Read("checkBiome") && !(bool)Read("validSettlement");
        __args[1] = Activator.CreateInstance(origin.GetType(), 2);
        return false;
    }

    static bool MoveTile(object __instance, object __0)
    {
        AccessTools.Field(__instance.GetType(), "tile").SetValue(__instance, __0);
        return false;
    }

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

    static bool Spawned(ref bool __result) { __result = true; return false; }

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
        clock = Empty(game.GetType("Verse.TickManager", true));
        var surface = Empty(AccessTools.Field(gridType, "surface").FieldType);
        Set(grid, "surface", surface);
        var layers = (IDictionary)Activator.CreateInstance(AccessTools.Field(gridType, "planetLayers").FieldType);
        layers.Add(0, surface);
        var orbitalLayer = Empty(game.GetType("RimWorld.OrbitLayer", true));
        Set(orbitalLayer, "layerId", 1);
        layers.Add(1, orbitalLayer);
        Set(grid, "planetLayers", layers);
        var mock = new Harmony("goldendome.offline.surface");
        var finder = game.GetType("RimWorld.Planet.FastTileFinder", true);
        Set(surface, "finder", Empty(finder));
        mock.Patch(AccessTools.Method(finder, "Closest"), prefix: new HarmonyMethod(typeof(SyncOrbitChecks), nameof(Closest)));
        mock.Patch(AccessTools.PropertyGetter(game.GetType("Verse.Find", true), "TickManager"),
            prefix: new HarmonyMethod(typeof(SyncOrbitChecks), nameof(Clock)));
        mock.Patch(AccessTools.PropertySetter(game.GetType("RimWorld.Planet.WorldObject", true), "Tile"),
            prefix: new HarmonyMethod(typeof(SyncOrbitChecks), nameof(MoveTile)));
        mock.Patch(AccessTools.Method(gridType, "InBounds", new[] { tile }),
            prefix: new HarmonyMethod(typeof(SyncOrbitChecks), nameof(Bounds)));
        mock.Patch(AccessTools.PropertyGetter(game.GetType("Verse.Find", true), "WorldGrid"),
            prefix: new HarmonyMethod(typeof(SyncOrbitChecks), nameof(Grid)));
        mock.Patch(AccessTools.Method(gridType, "GetTileCenter", new[] { tile }),
            prefix: new HarmonyMethod(typeof(SyncOrbitChecks), nameof(Center)));
        Require((bool)AccessTools.Property(orbit, "Ready").GetValue(null), "patches");
        var add = AccessTools.Method(game.GetType("RimWorld.Planet.WorldObjectsHolder", true), "Add");
        Require(Harmony.GetPatchInfo(add)?.Prefixes.Any(p => p.PatchMethod.Name == "ProjectLaunch") == true,
            "launch projection patch");

        void Move(object obj, int id) => Set(obj, "tile", Activator.CreateInstance(tile, id));
        var groupType = mod.GetType("GoldenDome.CombatGroup", true);
        var shared = mod.GetType("GoldenDome.DomeSatellite", true);
        object Probe(int id, string name = "GD_SyncProbe_Object")
        {
            var obj = Empty(name == "GD_CombatGroup_Object" ? groupType : single);
            var def = Empty(AccessTools.Field(single, "def").FieldType);
            Set(def, "defName", name);
            Set(obj, "def", def);
            Move(obj, id);
            return obj;
        }
        var probe = Probe(1);
        var site = Probe(1);
        var launch = AccessTools.Method(orbit, "ProjectLaunch");
        launch.Invoke(null, new[] { probe });
        var space = Probe(1);
        Set(space, "tile", Activator.CreateInstance(tile, 77, 1));
        launch.Invoke(null, new[] { space });
        Require(Draw(space) == new Vector3(-220, 0, 0) && Draw(probe) == new Vector3(220, 0, 0),
            "orbital launch projects to surface, landed launch retains location");
        var ai = AccessTools.Method(irbm.GetType("IRBM.AIFactionMissileUtility", true), "IsSatelliteTargetable");
        var future = AccessTools.Method(shared, "GetFuturePosition");
        Vector3 Draw(object obj) => (Vector3)shared.GetProperty("DrawPos").GetValue(obj);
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
        var transfer = AccessTools.Method(shared, "BeginTransfer");
        var finish = AccessTools.Method(shared, "FinishTransfer");
        bool Start(object obj, int id, int now) => (bool)transfer.Invoke(obj, new[] { Activator.CreateInstance(tile, id), now });
        bool Arrive(object obj, int now) => (bool)finish.Invoke(obj, new object[] { now });
        Vector3 Forecast(float ticks) => (Vector3)future.Invoke(probe, new object[] { ticks });
        Set(clock, "ticksGameInt", 500);
        Require(!Start(probe, 2, 500) && !Start(probe, -1, 500) && !Start(probe, 3, 500)
            && Start(probe, 1, 500) && !Start(probe, 1, 501), "first order and invalid tiles");
        var mid = Forecast(1250);
        Require(MathF.Abs(mid.x) < .001f && MathF.Abs(mid.magnitude - 220) < .001f
            && Forecast(2500) == Draw(site) && Forecast(60000) == Draw(site), "antipode and predicted arrival");
        var loaded = Probe(2);
        foreach (string field in new[] { "transferTarget", "transferArrival", "transferReadyAt" })
            Set(loaded, field, AccessTools.Field(single, field).GetValue(probe));
        Set(clock, "ticksGameInt", 1750);
        Require(Draw(loaded) == mid && Draw(probe) == mid && Forecast(1250) == Draw(site), "restored mid-flight");
        Require(!Arrive(probe, 2999) && Arrive(probe, 3000) && !Arrive(probe, 3001)
            && Draw(probe) == Draw(site) && !Start(probe, 2, 60499) && Start(probe, 2, 60500)
            && Start(site, 2, 60500), "arrival once, independent day cooldown");
        var duration = AccessTools.Method(orbit, "Duration").CreateDelegate<Func<Vector3, Vector3, int>>();
        var arc = AccessTools.Method(orbit, "Arc").CreateDelegate<Func<Vector3, Vector3, float, Vector3>>();
        Require(duration(Vector3.right, Vector3.right) == 120 && duration(Vector3.up, Vector3.right) == 1250
            && duration(Vector3.up, -Vector3.up) == 2500, "distance-based duration");
        var half = arc(Vector3.up, Vector3.right, .5f);
        Require(half.x > .707f && half.y > .707f && MathF.Abs(half.magnitude - 1f) < .0001f, "short arc");
        bool Shiyan(object obj) => (bool)AccessTools.Property(single, "IsShiyan").GetValue(obj);
        Require(!Shiyan(probe) && Shiyan(Probe(1, "GD_Shiyan33_Object")), "legacy and ordinary weapon flags");
        var sync = Probe(1, "GD_SyncShiyan33_Object");
        var group = Probe(1, "GD_CombatGroup_Object");
        Set(group, "remaining", 3);
        Require(Shiyan(sync), "synchronous Shiyan weapons");
        foreach (var antiSat in new[] { true, false })
            AccessTools.Method(single, "RecordShot").Invoke(sync, new object[] { antiSat, 500 });
        var anchor = Probe(1);
        var range = AccessTools.Method(groupType, "InRange");
        bool Covers() => (bool)range.Invoke(group, new[] { anchor });
        Require(Covers(), "old Dome anchors at saved tile");
        foreach (var unit in new[] { sync, group })
        {
            Set(clock, "ticksGameInt", 500);
            Require(Draw(unit) == Draw(anchor) && Start(unit, 2, 500), "launch tile and first transfer");
            var prediction = (Vector3)future.Invoke(unit, new object[] { 1250f });
            Set(clock, "ticksGameInt", 1750);
            Require(Draw(unit) == prediction && MathF.Abs(prediction.magnitude - 220f) < .001f,
                "operational flight prediction");
            Require(Arrive(unit, 3000) && !Start(unit, 1, 60499) && Start(unit, 1, 60500),
                "operational cooldown");
        }
        Set(clock, "ticksGameInt", 60500);
        Require(!Covers() && (int)AccessTools.Property(groupType, "Members").GetValue(group) == 3,
            "coverage follows new location, damaged group stays damaged");
        int Remaining(bool antiSat) => (int)AccessTools.Method(single, "Remaining")
            .Invoke(sync, new object[] { antiSat, 60500 });
        Require(Remaining(false) == 0 && Remaining(true) == 120000, "weapon timers independent of transfer");
        Require((int)AccessTools.Method(single, "MissileRounds").Invoke(sync, new object[] { 60500 }) == 6,
            "partial magazine refills during transfer cooldown");
        Console.WriteLine("PASS synchronous Shiyan and Dome transfers, independent weapons, damage and coverage");
        var ordinary = AccessTools.Field(single, "def").GetValue(probe);
        foreach (string name in new[] { "GD_WarningSat_Object", "GD_Shiyan33_Object" })
        {
            Set(ordinary, "defName", name);
            Require((bool)AccessTools.Method(orbit, "Predict").Invoke(null, new object[] { probe, 0f, Vector3.zero })
                && (bool)AccessTools.Method(orbit, "Targetable").Invoke(null, new object[] { site, probe, false }),
                "ordinary satellite pass-through");
        }
        CheckOrbitalArc();
        void CheckOrbitalArc()
        {
            var missile = Empty(irbm.GetType("IRBM.WorldObject_Missile", true));
            var flight = Empty(irbm.GetType("IRBM.WorldObjectComp_Missile", true));
            var index = Empty(mod.GetType("GoldenDome.InterceptorIndex", true));
            object Read(object obj, string name) => AccessTools.Field(obj.GetType(), name).GetValue(obj);
            IList ListField(object obj, string name)
            {
                var list = (IList)Activator.CreateInstance(AccessTools.Field(obj.GetType(), name).FieldType);
                Set(obj, name, list);
                return list;
            }
            ListField(index, "origins");
            ListField(missile, "comps").Add(flight);
            Set(flight, "parent", missile);
            Set(flight, "bodyDef", Empty(AccessTools.Field(flight.GetType(), "bodyDef").FieldType));
            Set(flight, "rangeRatio", 0.42f);
            Set(flight, "sphericalDistance", 0.1f);
            Set(missile, "initialTile", Activator.CreateInstance(tile, 1));
            Set(missile, "destinationTile", Activator.CreateInstance(tile, 2));
            Set(missile, "cachedEndVec", new Vector3(119.4005f, 11.98f, 0f));
            float Length() => (float)Read(flight, "totalArcLength");
            float Compute(float radius)
            {
                Set(missile, "cachedStartVec", new Vector3(radius, 0, 0));
                Set(missile, "cachedSphericalDistance", -1f);
                AccessTools.Method(flight.GetType(), "PrecomputeArcLength").Invoke(flight, null);
                return Length();
            }
            float orbital = Compute(220f);
            AccessTools.Method(index.GetType(), "RememberOrigin").Invoke(index, new[] { missile });
            float traveled = orbital * 0.65f;
            Set(flight, "distanceTraveled", traveled);
            Set(flight, "progress", 0.65f);
            float surface = Compute(120f);
            Require(surface > 0 && surface < traveled, "surface table would trigger early arrival");
            var spawned = AccessTools.PropertyGetter(game.GetType("RimWorld.Planet.WorldObject", true), "Spawned");
            mock.Patch(spawned, prefix: new HarmonyMethod(typeof(SyncOrbitChecks), nameof(Spawned)));
            try
            {
                void Restore() => AccessTools.Method(index.GetType(), "RestoreOrigins").Invoke(index, null);
                Restore();
                Require(Math.Abs(Length() - orbital) < 0.00001f && Length() > traveled &&
                    ((float[])Read(flight, "arcLengthTable"))[^1] == Length() &&
                    (float)Read(flight, "distanceTraveled") == traveled && (float)Read(flight, "progress") == 0.65f &&
                    (float)Read(flight, "rangeRatio") == 0.42f, "restore orbital arc without restarting flight");
                Set(flight, "isAntiAirMode", true);
                Compute(120f);
                Restore();
                Require(Length() == surface, "anti-air mode does not rebuild ballistic arc");
                Console.WriteLine($"PASS orbital arc {surface:F4} -> {orbital:F4}, saved distance {traveled:F4}, AA bypass");
            }
            finally { mock.Unpatch(spawned, AccessTools.Method(typeof(SyncOrbitChecks), nameof(Spawned))); }
        }
        Console.WriteLine("PASS fixed height, arc, forecast, restored flight, arrival, 60000-tick cooldown, AI horizon, pass-through");
    }
}
