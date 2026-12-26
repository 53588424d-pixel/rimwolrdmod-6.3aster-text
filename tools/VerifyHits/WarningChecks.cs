using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;

static class WarningChecks
{
    // Back a real WorldComponent with the holder's list and hash set, without starting Unity.
    public static void Run(Assembly mod, Assembly irbm)
    {
        var game = Assembly.Load("Assembly-CSharp");
        object Empty(Type t) => RuntimeHelpers.GetUninitializedObject(t);
        FieldInfo Field(object obj, string name) => AccessTools.Field(obj.GetType(), name)
            ?? throw new MissingFieldException(name);
        void Set(object obj, string key, object value) => Field(obj, key).SetValue(obj, value);
        object NewField(object obj, string key)
        {
            var value = Activator.CreateInstance(Field(obj, key).FieldType);
            Set(obj, key, value);
            return value;
        }
        void Require(bool ok, string test)
        {
            if (!ok) throw new Exception("Warning network failed: " + test);
        }

        var player = Empty(game.GetType("RimWorld.Faction", true));
        var other = Empty(player.GetType());
        var world = Empty(game.GetType("RimWorld.Planet.World", true));
        var holder = Empty(Field(world, "worldObjects").FieldType);
        Set(world, "worldObjects", holder);
        var all = (IList)NewField(holder, "worldObjects");
        var set = NewField(holder, "worldObjectsHashSet");
        var network = Activator.CreateInstance(mod.GetType("GoldenDome.WarningNetwork", true), world);
        object Call(string method, params object[] args) =>
            AccessTools.Method(network.GetType(), method).Invoke(network, args);

        object Add(Type type, object owner, string defName)
        {
            var obj = Empty(type);
            var def = Empty(Field(obj, "def").FieldType);
            Set(def, "defName", defName);
            Set(obj, "def", def);
            Set(obj, "ID", all.Count + 1);
            Set(obj, "factionInt", owner);
            all.Add(obj);
            set.GetType().GetMethod("Add").Invoke(set, new[] { obj });
            return obj;
        }
        var single = mod.GetType("GoldenDome.OrbitalSatellite", true);
        var missile = irbm.GetType("IRBM.WorldObject_Missile", true);
        var foe = Add(missile, other, "foe");
        var own = Add(missile, player, "own");
        var test = Add(single, player, "GD_Shiyan33_Object");
        var sync = Add(single, player, "GD_SyncShiyan33_Object");
        var probe = Add(single, player, "GD_SyncProbe_Object");
        var foreign = Add(single, other, "GD_WarningSat_Object");
        var group = Add(mod.GetType("GoldenDome.CombatGroup", true), player, "GD_CombatGroup_Object");
        var control = Activator.CreateInstance(mod.GetType("GoldenDome.FireControl", true), true);
        Set(group, "Control", control);
        object Threat(object flight) => AccessTools.Method(mod.GetType("GoldenDome.InterceptorIndex"), "DirectThreat")
            .Invoke(null, new[] { flight, player });
        bool Bind(object flight, object target) => (bool)AccessTools.Method(group.GetType(), "BindInterceptor")
            .Invoke(null, new[] { flight, target });
        var interceptor = Empty(missile);
        Set(interceptor, "factionInt", other);
        Require(Bind(interceptor, group) && Threat(interceptor) == control, "foreign anti-satellite flight");
        Set(interceptor, "factionInt", player);
        Require(Threat(interceptor) == null, "player fire exempt");
        Set(interceptor, "factionInt", other);
        Require(Bind(interceptor, sync) && Threat(interceptor) == null, "different satellite");
        Require(Bind(interceptor, foe) && Field(interceptor, "targetMissile").GetValue(interceptor) == foe &&
            Field(interceptor, "targetSatellite").GetValue(interceptor) == null && Threat(interceptor) == null,
            "missile tracking without stale satellite");
        void Check(object target, int before, int after)
        {
            object[] args = { target, player, before, before > 0 };
            Call("Apply", args);
            Require((int)args[2] == after && (bool)args[3] == (after > 0), $"level {before} -> {after}");
        }
        Call("FinalizeInit", true);
        var paths = (IList)Field(network, "paths").GetValue(network);
        Call("Track", foe);
        Require(paths.Count == 2 && paths.Contains(foe) && paths.Contains(own), "trajectory rebuild and deduplication");
        Set(own, "isAntiAir", true);
        Call("FinalizeInit", true);
        Require(paths.Count == 1 && paths.Contains(foe), "no anti-air trajectory");
        Set(own, "isAntiAir", false);
        Console.WriteLine("PASS flight path rebuild, duplicate suppression and anti-air exclusion");
        Check(foe, 0, 0);
        Check(foe, 1, 1);
        var first = Add(single, player, "GD_WarningSat_Object");
        Call("FinalizeInit", true);
        Check(foe, 0, 2);
        Check(foe, 1, 2);
        Check(foe, 3, 3);
        Check(own, 0, 0);
        var second = Add(single, player, "GD_WarningSat_Object");
        Call("Register", second);
        Call("Register", second);
        Call("Unregister", first);
        Check(foe, 0, 2);
        Call("Unregister", second);
        Check(foe, 0, 0);
        Set(first, "destroyed", true);
        Set(second, "factionInt", other);
        Call("FinalizeInit", true);
        Check(foe, 0, 0);
        Set(foreign, "factionInt", player);
        Check(foe, 0, 2);
        var tracks = ((IEnumerable)Call("Targets")).Cast<object>().ToList();
        Require(tracks.SequenceEqual(new[] { foe, own, test, sync, probe, foreign, group, second }), "snapshot");
        var index = Activator.CreateInstance(mod.GetType("GoldenDome.InterceptorIndex", true), world);
        var count = AccessTools.Method(index.GetType(), "Count");
        int Count(object obj) => (int)count.Invoke(index, new[] { obj });
        var shot = Add(mod.GetType("GoldenDome.KineticInterceptor", true), player, "GD_KineticInterceptor");
        var aim = AccessTools.Property(shot.GetType(), "Aim");
        Set(shot, "satellite", foreign);
        Require(aim.GetValue(shot) == foreign && AccessTools.Property(shot.GetType(), "Target").GetValue(shot) == null,
            "satellite kinetic shot must not reserve a missile");
        Set(shot, "satellite", null);
        Set(shot, "target", foe);
        Require(aim.GetValue(shot) == foe, "legacy kinetic target");
        var settingsType = mod.GetType("GoldenDome.DomeSettings", true);
        var modType = mod.GetType("GoldenDome.DomeMod", true);
        Require(modType.BaseType.FullName == "Verse.Mod" && settingsType.BaseType.FullName == "Verse.ModSettings"
            && !(bool)settingsType.GetField("balanced").GetValue(Activator.CreateInstance(settingsType)), "settings defaults");
        Console.WriteLine("PASS kinetic missile and satellite references, mod settings types and default");
        AccessTools.Method(index.GetType(), "FinalizeInit").Invoke(index, new object[] { true });
        AccessTools.Method(index.GetType(), "Register").Invoke(index, new[] { shot });
        Require(Count(foe) == 1 && Count(own) == 0, "count after reload");
        Require(((IEnumerable)Call("Targets")).Cast<object>().Contains(shot), "track kinetic interceptor");
        var match = AccessTools.Method(single, "Matches");
        bool Match(object obj, bool sat) => (bool)match.Invoke(null, new object[] { obj, sat });
        Require(Match(own, false) && Match(first, true) && Match(foe, false) && !Match(foe, true) && !Match(group, false) && Match(group, true)
            && !Match(null, false) && !Match(null, true) && !Match(shot, true) && !Match(shot, false),
            "target class filters");
        AccessTools.Method(index.GetType(), "Unregister").Invoke(index, new[] { shot });
        Require(Count(foe) == 0, "release interceptor reservation");
        Console.WriteLine("PASS target class, track, interceptor count rebuild and release");
        set.GetType().GetMethod("Remove").Invoke(set, new[] { foe });
        Check(foe, 0, 0);
        set.GetType().GetMethod("Add").Invoke(set, new[] { foe });
        set.GetType().GetMethod("Remove").Invoke(set, new[] { foreign });
        Check(foe, 0, 0);
        set.GetType().GetMethod("Add").Invoke(set, new[] { foreign });
        Set(foe, "destroyed", true);
        Check(foe, 0, 0);
        Set(own, "destroyed", true);
        Require(!((IEnumerable)Call("Targets")).Cast<object>().Contains(own), "stale missile");
        Console.WriteLine("PASS warning rebuild, ownership, redundancy, removal, detection levels and tracks");

        // Verify the units in COVERAGE.md against RimWorld's real layer methods.
        var layer = Empty(game.GetType("RimWorld.Planet.PlanetLayer", true));
        Set(layer, "radius", 100f);
        foreach (float size in new[] { 1f, 0.5f })
        {
            Set(layer, "averageTileSize", size);
            foreach (float angle in new[] { 0f, MathF.PI / 2, MathF.PI })
            {
                var tiles = (float)layer.GetType().GetMethod("ApproxDistanceInTiles", new[] { typeof(float) })
                    .Invoke(layer, new object[] { angle });
                var degrees = (float)layer.GetType().GetMethod("TileRadiusToAngle", new[] { typeof(float) })
                    .Invoke(layer, new object[] { tiles });
                Require(Math.Abs(tiles - angle * 100 / size) < 0.0001, "radians to tiles");
                Require(Math.Abs(degrees - angle * 180 / MathF.PI) < 0.0001, "tiles to degrees");
            }
        }
        Console.WriteLine("PASS PlanetLayer coverage units at 0, 90 and 180 degrees for two tile scales");
    }
}
