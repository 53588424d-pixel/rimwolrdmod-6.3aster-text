using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;

internal static class MagazineChecks
{
    private static void Check(bool value, string what)
    {
        if (!value) throw new InvalidOperationException("Orbital magazine: " + what);
    }

    internal static void Run(Assembly mod, Assembly irbm)
    {
        var game = Assembly.Load("Assembly-CSharp");
        var supply = mod.GetType("GoldenDome.OrbitalSupply", true);
        var adapter = mod.GetType("GoldenDome.CombatGroup+LaunchSession", true);
        Check(irbm.GetType("IRBM.IIRBMLauncher", true).IsAssignableFrom(adapter), "IRBM targeting adapter");
        Check(!mod.GetReferencedAssemblies().Any(a => a.Name == "UnityEngine.CoreModule"), "forwarder leaked");

        object Blank(Assembly a, string type) => RuntimeHelpers.GetUninitializedObject(a.GetType(type, true));
        void Set(object obj, string name, object value) => AccessTools.Field(obj.GetType(), name).SetValue(obj, value);
        object Get(object obj, string name) => AccessTools.Field(obj.GetType(), name).GetValue(obj);
        object RunSupply(string method, params object[] args) => AccessTools.Method(supply, method).Invoke(null, args);
        IList List(Type t) => (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(t));

        object steel = Blank(game, "Verse.ThingDef"), fuel = Blank(game, "Verse.ThingDef");
        Set(steel, "defName", "Steel");
        Set(fuel, "defName", "Chemfuel");
        var body = Blank(irbm, "IRBM.MissileBodyDef");
        var head = Blank(irbm, "IRBM.MissileWarheadDef");
        var nuclear = AccessTools.Method(mod.GetType("GoldenDome.NuclearPayload", true), "IsNuclear");
        bool IsNuclear(string id)
        {
            Set(head, "defName", id);
            return (bool)nuclear.Invoke(null, new[] { head });
        }
        Check(IsNuclear("IRBM_Warhead_Tactical_MiniNuke") && IsNuclear("IRBM_Warhead_Strategic_Surgical")
            && IsNuclear("IRBM_Warhead_Strategic_Standard_28MIRV") && IsNuclear("LDR_300WT_MIRV_Warhead")
            && IsNuclear("YQY_Warhead_NuclearAntiAir") && !IsNuclear("LDR_AIR_Warhead_Neutron")
            && !IsNuclear("IRBM_Warhead_Strategic_Thunderstorm") && !IsNuclear("IRBM_Warhead_Tactical_Thermobaric"),
            "nuclear warhead classification");
        Set(head, "drill", true);
        Check(!IsNuclear("IRBM_Warhead_Strategic_Standard"), "drill exemption");
        Set(head, "drill", false);
        Set(head, "defName", "test");
        var missile = Blank(irbm, "IRBM.LoadedMissile");
        Set(missile, "bodyDef", body);
        Set(missile, "warheadDef", head);
        var payloads = (IList)Activator.CreateInstance(AccessTools.Field(head.GetType(), "payloadComps").FieldType);
        Set(head, "payloadComps", payloads);
        var catalog = mod.GetType("GoldenDome.OrbitalCatalog", true);
        bool Matches(string kind) => (bool)AccessTools.Method(catalog, "Matches").Invoke(null, new[] {
            Enum.Parse(mod.GetType("GoldenDome.MissileFilter", true), kind), body, head });
        IList Stages(string name)
        {
            var stages = (IList)Activator.CreateInstance(AccessTools.Field(body.GetType(), name).FieldType);
            stages.Add(null);
            Set(body, name, stages);
            return stages;
        }
        var aa = Stages("aaStages");
        var ground = Stages("stages");
        Set(body, "maxRange", Convert.ChangeType(100, AccessTools.Field(body.GetType(), "maxRange").FieldType));
        foreach (var kind in new[] { "Tactical", "Strategic", "AntiAir", "Satellite" })
        {
            payloads.Clear();
            payloads.Add(Blank(irbm, "IRBM.WorldObjectCompProperties_" + kind + "Payload"));
            Check((bool)RunSupply("GroundPayload", head) == (kind is "Tactical" or "Strategic"), kind);
            Check((bool)RunSupply("AirPayload", head) == (kind == "AntiAir"), "air " + kind);
            Check((bool)RunSupply("CanFly", body, head) == (kind != "Satellite"), "dual body " + kind);
            if (kind == "Satellite") continue;
            Check(Matches(kind) && Matches("AntiAir") == (kind == "AntiAir"), "filter " + kind);
            var stages = kind == "AntiAir" ? aa : ground;
            stages.Clear();
            Check(!(bool)RunSupply("CanFly", body, head), "missing stages " + kind);
            stages.Add(null);
            if (kind == "Strategic")
            {
                Set(body, "defName", "IRBM_HADES");
                Check(Matches("Hades") && Matches("Strategic"), "HADES overlap");
                Set(body, "defName", "test");
            }
        }
        var key = AccessTools.Method(catalog, "SearchKey").CreateDelegate<Func<string, string>>();
        var search = AccessTools.Method(catalog, "Search").CreateDelegate<Func<string, string, string[], bool>>();
        Check(search(key("SM-6 标准-6"), key("YQY_Warhead_NuclearAntiAir"), new[] { key("sm6"), key("标准6"), key("nuclear") })
            && !search(key("SM-6"), key("AA"), new[] { key("DF5") }), "cross-field search");
        Console.WriteLine("PASS orbital missile pair filters, HADES, stage checks and search");

        var costType = game.GetType("Verse.ThingDefCountClass", true);
        object Cost(object def, int amount)
        {
            var result = RuntimeHelpers.GetUninitializedObject(costType);
            Set(result, "thingDef", def);
            Set(result, "count", amount);
            return result;
        }
        var first = List(costType);
        first.Add(Cost(steel, 6));
        first.Add(Cost(fuel, 3));
        var second = List(costType);
        second.Add(Cost(steel, 2));
        Set(body, "costList", first);
        Set(head, "costList", second);
        var bill = (IDictionary)RunSupply("Bill", body, head, 2);
        Check(bill.Count == 2 && (int)bill[steel] == 16 && (int)bill[fuel] == 6, "merged batch bill");
        var stacks = List(game.GetType("Verse.Thing", true));
        object Stack(int id, object def, int count)
        {
            var item = Blank(game, "Verse.ThingWithComps");
            Set(item, "def", def);
            Set(item, "stackCount", count);
            Set(item, "thingIDNumber", id);
            return item;
        }
        var a = Stack(1, steel, 10);
        stacks.Add(a);
        stacks.Add(a);
        stacks.Add(Stack(2, fuel, 6));
        Check(RunSupply("Plan", bill, stacks) == null && (int)Get(a, "stackCount") == 10,
            "overlapping beacons do not cover shortage");
        stacks.Add(Stack(3, steel, 25));
        var plan = (IList)RunSupply("Plan", bill, stacks);
        Check(plan.Count == 3 && (int)Get(plan[2], "Item2") == 6, "partial final stack");
        var magazine = Activator.CreateInstance(mod.GetType("GoldenDome.OrbitalMagazine", true));
        bool Act(string method, params object[] args) =>
            (bool)AccessTools.Method(magazine.GetType(), method).Invoke(magazine, args);
        var ready = (IList)Get(magazine, "Ready");
        Check(!Act("Schedule", missile, 7, 0) && Act("Schedule", missile, 6, 1) &&
            !Act("Schedule", missile, 1, 2), "capacity and duplicate orders");
        Check(!Act("Advance", 2500) && Act("Advance", 2501) && ready.Count == 1 &&
            !Act("Advance", 2501) && Act("Advance", 15001) && ready.Count == 6, "one hour per item");
        Check(!ReferenceEquals(ready[0], ready[1]) && Get(ready[0], "bodyDef") == body &&
            Get(ready[0], "warheadDef") == head && !Act("CanOrder", 1), "independent inventory");
        ready.RemoveAt(0);
        Check(Act("CanOrder", 1) && !Act("CanOrder", 2), "slot reused after launch");
        object Resize(int slots) => AccessTools.Method(magazine.GetType(), "Resize").Invoke(magazine,
            new object[] { slots, (Func<int, int>)(n => n / 2) });
        Check(Resize(5) == null && ready.Count == 5 && !Act("CanOrder", 1), "empty tube lost");
        var chosen = ready[2];
        Check(Resize(4) == chosen && ready.Count == 4 && !ready.Contains(chosen), "one random ready round lost");
        ready.Clear();
        Check(Resize(6) == null && Act("CanOrder", 6) && Resize(3) == null &&
            Act("CanOrder", 3) && !Act("CanOrder", 4), "open order loses three free tubes");
        Resize(4);
        Check(Act("Schedule", missile, 4, 20000) && Resize(3) == null && Act("Advance", 30000) &&
            ready.Count == 3 && (int)Get(magazine, "Pending") == 1 && !Act("Advance", 40000), "paid queue waits");
        ready.RemoveAt(0);
        Check(!Act("Advance", 41000) && Act("Advance", 43500) && ready.Count == 3 && !Act("CanOrder", 1), "queue resumes");
        var reserve = ready[2];
        AccessTools.Method(magazine.GetType(), "Resize").Invoke(magazine, new object[] { 2, null });
        Check(ready.Count == 3 && !Act("InTube", reserve) && Act("InTube", ready[0]), "legacy reserve retained");
        ready.RemoveAt(0);
        Check(Act("InTube", reserve) && !Act("CanOrder", 1), "legacy reserve enters free tube");
        Console.WriteLine("PASS tube damage, random loss, protected orders, legacy reserve and capacity");
        Console.WriteLine("PASS IRBM launcher interface, payload filters, batch bill, overlap, partial stack, timed inventory");
    }
}
