using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Xml.Linq;
using HarmonyLib;
using UnityEngine;

internal static class ShiyanChecks
{
    static void Require(bool valid, string label)
    {
        if (!valid) throw new Exception("Shiyan-33: " + label);
    }

    public static void Run(Assembly mod, string mods)
    {
        var type = mod.GetType("GoldenDome.OrbitalSatellite", true);
        var sat = RuntimeHelpers.GetUninitializedObject(type);
        int Remaining(bool weapon, int tick) => (int)AccessTools.Method(type, "Remaining")
            .Invoke(sat, new object[] { weapon, tick });
        void Fire(bool weapon, int tick) => AccessTools.Method(type, "RecordShot")
            .Invoke(sat, new object[] { weapon, tick });
        int Rounds(int tick) => (int)AccessTools.Method(type, "MissileRounds").Invoke(sat, new object[] { tick });
        var spent = AccessTools.Field(type, "missileSpent");
        var ready = AccessTools.Field(type, "missileReadyAt");
        void ReloadSave()
        {
            var copy = RuntimeHelpers.GetUninitializedObject(type);
            foreach (var field in new[] { spent, ready, AccessTools.Field(type, "satelliteReadyAt") })
                field.SetValue(copy, field.GetValue(sat));
            sat = copy;
        }
        ready.SetValue(sat, 2550);
        Require(Rounds(50) == 6 && Remaining(false, 50) == 0 && (int)ready.GetValue(sat) == 0,
            "legacy single-shot deadline cleared");
        Fire(false, 50);
        Require(Rounds(50) == 5 && Remaining(false, 50) == 0 && (int)ready.GetValue(sat) == 30050,
            "first round starts background timer");
        ReloadSave();
        Require(Rounds(30049) == 5 && Rounds(30050) == 6, "partial refill survives save");
        for (int i = 1; i <= 5; i++)
        {
            Fire(false, 60000);
            Require(Rounds(60000) == 6 - i && Remaining(false, 60000) == 0, "immediate manual follow-up");
        }
        Fire(false, 87500);
        Require(Rounds(87500) == 0 && Remaining(false, 87500) == 2500, "last round inherits first deadline");
        Fire(true, 87501);
        Fire(false, 88000);
        ReloadSave();
        Require(Rounds(89999) == 0 && Remaining(false, 89999) == 1 && Remaining(true, 89999) == 177502,
            "empty fire ignored, saved reload and independent satellite attack");
        Require(Rounds(90000) == 6 && Remaining(false, 90000) == 0, "whole magazine refilled at deadline");
        Fire(false, 90000);
        Require(Rounds(90000) == 5 && (int)ready.GetValue(sat) == 120000 &&
            Remaining(true, 267500) == 1 && Remaining(true, 267501) == 0, "new cycle and independent satellite timer");
        ready.SetValue(sat, 0);
        Require(Rounds(91000) == 5 && (int)ready.GetValue(sat) == 121000, "legacy partial starts on load");
        Console.WriteLine("PASS Shiyan-33 first-shot timer, partial and empty refill, legacy and saved state");

        var math = mod.GetType("GoldenDome.OrbitMath", true);
        T Bind<T>(string name) where T : Delegate => AccessTools.Method(math, name).CreateDelegate<T>();
        var covers = Bind<Func<Vector3, Vector3, bool, bool>>("Covers");
        var advance = Bind<Func<Vector3, Vector3, float, Vector3>>("Advance");
        var contact = Bind<Func<Vector3, Vector3, float, bool>>("Contact");
        var success = Bind<Func<float, bool>>("SatelliteHit");
        Require(Enumerable.Range(0, 10000).Count(i => success(i / 10000f)) == 9000, "90 percent");
        var x = new Vector3(1, 0, 0);
        Vector3 At(float c) => new(c, MathF.Sqrt(1f - c * c), 0);
        var within = Bind<Func<Vector3, Vector3, float, bool>>("Within");
        float dome = (float)AccessTools.Field(math, "DomeCos").GetRawConstantValue();
        Require(Enumerable.Range(0, 10000).Count(i => within(x, At((i + .5f) / 5000f - 1), dome)) == 9500
            && within(x, At(-.9f), dome) && !within(x, At(-.901f), dome), "dome 95% cap");
        Console.WriteLine("PASS 9500/10000 dome coverage and antipodal exclusion");
        foreach (bool satellite in new[] { false, true })
        {
            float edge = satellite ? -0.2f : 0.3f;
            Require(covers(x, At(edge), satellite) && covers(x * 77, At(edge + .001f) * 44, satellite)
                && !covers(x, At(edge - .001f), satellite) && !covers(x, -x, satellite)
                && !covers(x, Vector3.zero, satellite), "cap boundary");
            int hits = Enumerable.Range(0, 10000)
                .Count(i => covers(x, At((i + 0.5f) / 5000f - 1), satellite));
            Require(hits == (satellite ? 6000 : 3500), "equal-area coverage");
        }

        Require(contact(-x, x, .1f) && !contact(-x + Vector3.up, x + Vector3.up, .1f)
            && contact(x, x, 1) && !contact(x, x, 0.99f), "swept collision");
        var pos = x * 110;
        var target = At(.31f) * 100;
        int ticks = 0;
        while (ticks++ < 300)
        {
            var before = pos - target;
            target = At(.31f - ticks * .001f) * 100;
            var next = advance(pos, target, 100);
            Require(next.magnitude >= 99.99f && (pos - next).magnitude <= 1.201f, "flight step");
            pos = next;
            if (contact(before, pos - target, 0.05f)) break;
        }
        Require(ticks > 1 && ticks <= 300, "moving target");
        var bodies = XDocument.Load(Path.Combine(mods, "3854506822/1.7/Defs/MissileDefs/MissileBody.xml"))
            .Root.Elements().Where(e => e.Element("aaStages") != null).ToList();
        double max = bodies.Max(b => b.Element("aaStages").Elements("li")
            .Sum(s => (double)s.Element("acceleration") * (int)s.Element("durationTicks")));
        float speed = (float)AccessTools.Field(math, "Speed").GetRawConstantValue();
        // Conservative allowance for an extra terminal ignition, starting speed
        // and the game's maximum gravity contribution over a 1200-tick pursuit.
        const double allowance = 0.001 + 1200 * 0.0005 * 0.0005;
        Require(bodies.All(b => (double)b.Element("dragAcceleration") <= 0) && speed > 2 * max + allowance,
            "speed margin");
        Require(bodies.Count >= 6 && speed > max, "base AA speed comparison");
        Console.WriteLine($"PASS cooldowns, 35/60% coverage, 90% gate, contact and moving target ({ticks} ticks), speed {speed} vs {max}");

        var def = XDocument.Load("1.7/Defs/KineticInterceptor.xml").Root.Element("WorldObjectDef");
        Require(def.Element("defName").Value == "GD_KineticInterceptor" &&
            mod.GetType(def.Element("worldObjectClass").Value, true).BaseType.FullName == "RimWorld.Planet.WorldObject"
            && def.Element("useDynamicDrawer").Value == "true", "kinetic world object");
        foreach (string name in new[] { "Missile", "Satellite" })
            Require(File.Exists($"1.7/Textures/UI/Icons/GD_Intercept{name}.png"), "command icon");
    }
}
