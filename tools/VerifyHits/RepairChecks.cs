using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Xml.Linq;
using HarmonyLib;

internal static class RepairChecks
{
    static void Require(bool ok, string what)
    {
        if (!ok) throw new Exception("Repair check failed: " + what);
    }

    public static void Run(Assembly mod, Assembly irbm, XElement defs)
    {
        var game = Assembly.Load("Assembly-CSharp");
        object Empty(Type type) => RuntimeHelpers.GetUninitializedObject(type);
        void Set(object obj, string key, object value) => AccessTools.Field(obj.GetType(), key).SetValue(obj, value);
        object Read(object obj, string key) => AccessTools.Field(obj.GetType(), key).GetValue(obj);
        object Property(object obj, string key) => AccessTools.Property(obj.GetType(), key).GetValue(obj);
        Type Mod(string name) => mod.GetType("GoldenDome." + name, true);
        var repair = Mod("RepairableSatellite");
        var bill = AccessTools.Method(repair, "RepairBill");
        var restore = AccessTools.Method(repair, "TryRestore");
        bool Fix(object obj, int level, int points) => (bool)restore.Invoke(obj, new object[] { level, points });
        string[] items = { "Plasteel", "Uranium", "ComponentSpacer", "ComponentIndustrial", "AIPersonaCore", "OrbitalTargeterPowerBeam" };
        var materials = items.Select(name =>
        {
            var item = Empty(game.GetType("Verse.ThingDef", true));
            Set(item, "defName", name);
            return item;
        }).ToArray();

        void Check(string id, int[] prices, int maximum = 0, int[] unit = null)
        {
            string name = "GD_Warhead_" + id;
            var xml = defs.Elements("IRBM.MissileWarheadDef").Single(e => (string)e.Element("defName") == name);
            var list = xml.Element("costList");
            Require(list.Elements().Count() == prices.Count(x => x > 0), name);
            var payload = Empty(irbm.GetType("IRBM.MissileWarheadDef", true));
            var costs = (IList)Activator.CreateInstance(AccessTools.Field(payload.GetType(), "costList").FieldType);
            Set(payload, "costList", costs);
            for (int i = 0; i < items.Length; i++)
            {
                int amount = (int?)list.Element(items[i]) ?? 0;
                Require(amount == prices.ElementAtOrDefault(i), name + "/" + items[i]);
                if (amount <= 0) continue;
                var cost = Empty(game.GetType("Verse.ThingDefCountClass", true));
                Set(cost, "thingDef", materials[i]);
                Set(cost, "count", amount);
                costs.Add(cost);
            }
            if (maximum == 0) return;
            var obj = Empty(Mod(id));
            Require((string)Property(obj, "PayloadId") == name && (int)Property(obj, "IntegrityLimit") == maximum,
                name + " platform binding");
            for (int n = 0; n <= maximum; n++)
            {
                var result = (IDictionary)bill.Invoke(null, new object[] { payload, n, maximum });
                if (n == 0 || n == maximum) { Require(result.Count == 0, "invalid repair size"); continue; }
                Require(result.Count == unit.Length && !result.Contains(materials[4]) && !result.Contains(materials[5]),
                    "no rare components");
                for (int i = 0; i < unit.Length; ++i)
                    Require((int)result[materials[i]] == unit[i] * n, name + " repair x" + n);
            }
        }
        Check("CombatGroup", new[] { 600, 120, 50, 30, 1, 1 }, 6, new[] { 120, 24, 10, 6 });
        Check("Shiyan33", new[] { 130, 30, 15 });
        Check("SyncShiyan33", new[] { 160, 30, 20 });
        Check("WarningSat", new[] { 160, 30, 20 });
        Check("AirCarrier", new[] { 400, 120, 60, 0, 1 }, 3, new[] { 160, 48, 24 });
        Console.WriteLine("PASS five payload prices, all repair quantities and rare component exclusions");

        var group = Empty(Mod("CombatGroup"));
        var magazine = Activator.CreateInstance(Mod("OrbitalMagazine"));
        var control = Activator.CreateInstance(Mod("FireControl"), true);
        Set(group, "remaining", 2);
        Set(group, "magazine", magazine);
        Set(group, "Control", control);
        Set(control, "StrikeReadyAt", 75000);
        var channel = ((Array)Read(control, "Slots")).GetValue(2);
        Set(channel, "Until", 320);
        Set(channel, "Rounds", 2);
        AccessTools.Method(magazine.GetType(), "Resize").Invoke(magazine, new object[] { 2, null });
        var stock = (IList)Read(magazine, "Ready");
        stock.Add(Empty(irbm.GetType("IRBM.LoadedMissile", true)));
        stock.Add(Empty(irbm.GetType("IRBM.LoadedMissile", true)));
        Set(magazine, "Pending", 1);
        Require(!Fix(group, 2, -1) && !Fix(group, 2, 5) && Fix(group, 2, 1) && !Fix(group, 2, 1), "partial and stale repairs");
        Require((int)Property(magazine, "Tubes") == 3 && (int)Property(group, "Members") == 3 && stock.Count == 2,
            "one empty tube restored");
        Require(!(bool)AccessTools.Method(magazine.GetType(), "Advance").Invoke(magazine, new object[] { 100 })
            && (int)Read(magazine, "Due") == 2600, "paused order resumes");
        Require(Fix(group, 3, 3) && !Fix(group, 6, 1) && (int)Property(magazine, "Tubes") == 6 &&
            stock.Count == 2 && (int)Read(control, "StrikeReadyAt") == 75000 &&
            (int)Read(channel, "Until") == 320 && (int)Read(channel, "Rounds") == 2, "no restock or cooldown reset");

        var carrier = Empty(Mod("AirCarrier"));
        Require(!Fix(carrier, 0, 1), "no resurrection");
        Set(carrier, "hull", 1);
        Set(carrier, "hangar", Activator.CreateInstance(AccessTools.Field(carrier.GetType(), "hangar").FieldType));
        var stored = AccessTools.Method(carrier.GetType(), "EnsureSlot").Invoke(carrier, new object[] { "stored" });
        Set(stored, "Aboard", 4);
        Set(carrier, "modelId", "test");
        Require(Fix(carrier, 1, 1) && (int)Read(stored, "Aboard") == 4 && (string)Read(carrier, "modelId") == "test",
            "stored aircraft preserved");
        var flight = Empty(Mod("OrbitalSatellite"));
        Set(carrier, "wing", flight);
        Require(Fix(carrier, 2, 1) && !Fix(carrier, 3, 1) && Read(carrier, "wing") == flight &&
            (int)Read(stored, "Aboard") == 4, "wing reference preserved");
        Console.WriteLine("PASS integrity guards, tube recovery, pending order, timers, stock, hangar and deployed wing");
    }
}
