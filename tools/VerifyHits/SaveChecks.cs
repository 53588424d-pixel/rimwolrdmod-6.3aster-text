using System;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;

// Exercise the actual Verse value serializer in the offline process. The world
// clock installed by SyncOrbitChecks is at 60500. No game save is opened.
internal static class SaveChecks
{
    internal static void Run(Assembly mod)
    {
        var game = Assembly.Load("Assembly-CSharp");
        var scribe = game.GetType("Verse.Scribe", true);
        var saver = scribe.GetField("saver").GetValue(null);
        var loader = scribe.GetField("loader").GetValue(null);
        var mode = scribe.GetField("mode");
        object New(string type) => RuntimeHelpers.GetUninitializedObject(mod.GetType("GoldenDome." + type, true));
        void Set(object instance, string key, object value) => AccessTools.Field(instance.GetType(), key).SetValue(instance, value);
        object Get(object instance, string key) => AccessTools.Field(instance.GetType(), key).GetValue(instance);
        object Group()
        {
            var group = New("CombatGroup");
            Set(group, "remaining", 6);
            Set(group, "ammoVersion", 1);
            Set(group, "Control", Activator.CreateInstance(mod.GetType("GoldenDome.FireControl", true), true));
            return group;
        }
        object Slot(object group, int i) => ((Array)Get(Get(group, "Control"), "Slots")).GetValue(i);
        object dome = Group(), shiyan = New("OrbitalSatellite"), carrier = New("AirCarrier");
        var saveHangar = AccessTools.Method(carrier.GetType(), "SaveHangar");
        object Bay(string id) => AccessTools.Method(carrier.GetType(), "Slot").Invoke(carrier, new object[] { id });
        Set(carrier, "hangar", Activator.CreateInstance(AccessTools.Field(carrier.GetType(), "hangar").FieldType));
        foreach (var id in new[] { "A", "B" })
        {
            var slot = AccessTools.Method(carrier.GetType(), "EnsureSlot").Invoke(carrier, new object[] { id });
            Set(slot, "Aboard", id == "A" ? 4 : 2);
        }
        Set(Bay("B"), "Building", 3);
        Set(Bay("B"), "Due", 70000);
        Set(carrier, "modelId", "C");
        void Fields()
        {
            saveHangar.Invoke(carrier, null);
            AccessTools.Method(dome.GetType(), "SaveDefense").Invoke(dome, null);
            AccessTools.Method(shiyan.GetType(), "SaveWeapons").Invoke(shiyan, null);
        }
        Set(Slot(dome, 0), "Rounds", 4);
        Set(Slot(dome, 0), "ReloadAt", 61000);
        Set(Slot(dome, 1), "Rounds", 0);
        Set(Slot(dome, 1), "ReloadAt", 65000);
        Set(Slot(dome, 2), "Rounds", 3); // old partial magazine, no timer
        Set(Slot(dome, 3), "Rounds", 1);
        Set(Slot(dome, 3), "ReloadAt", 60500);
        Set(shiyan, "missileSpent", 5);
        Set(shiyan, "missileReadyAt", 61234);
        Set(shiyan, "satelliteReadyAt", 199000);
        string path = Path.Combine(Directory.CreateDirectory("artifacts").FullName, "scribe-" + Guid.NewGuid().ToString("N") + ".xml");
        try
        {
            saver.GetType().GetMethod("InitSaving").Invoke(saver, new object[] { path, "ammo" });
            Fields();
            saver.GetType().GetMethod("FinalizeSaving").Invoke(saver, null);
            carrier = New("AirCarrier");
            dome = Group();
            shiyan = New("OrbitalSatellite");
            loader.GetType().GetMethod("InitLoading").Invoke(loader, new object[] { path });
            Fields();
            // These isolated value fields have no world cross-references.
            mode.SetValue(null, Enum.Parse(mode.FieldType, "PostLoadInit"));
            Fields();
            void Expect(object obj, string field, int expected)
            {
                int actual = (int)Get(obj, field);
                if (actual != expected) throw new Exception($"Scribe {field}: {actual} != {expected}");
            }
            Expect(Slot(dome, 0), "Rounds", 4);
            Expect(Slot(dome, 0), "ReloadAt", 61000);
            Expect(Slot(dome, 1), "Rounds", 0);
            Expect(Slot(dome, 1), "ReloadAt", 65000);
            Expect(Slot(dome, 2), "Rounds", 3);
            Expect(Slot(dome, 2), "ReloadAt", 90500);
            Expect(Slot(dome, 3), "Rounds", 6);
            Expect(Slot(dome, 3), "ReloadAt", 0);
            Expect(Slot(dome, 4), "Rounds", 6);
            Expect(shiyan, "missileSpent", 5);
            Expect(shiyan, "missileReadyAt", 61234);
            Expect(shiyan, "satelliteReadyAt", 199000);
            Expect(Bay("A"), "Aboard", 4);
            Expect(Bay("B"), "Aboard", 2);
            Expect(Bay("B"), "Building", 3);
            Expect(carrier, "nextCompletion", 70000);
            if ((string)Get(carrier, "modelId") != "C") throw new Exception("Deployed model changed");
            scribe.GetMethod("ForceStop").Invoke(null, null);
            File.WriteAllText(path, "<ammo><gdAirModel>Legacy</gdAirModel><gdAboard>2</gdAboard>" +
                "<gdAirBuilding>4</gdAirBuilding><gdAirDue>72000</gdAirDue></ammo>");
            carrier = New("AirCarrier");
            Set(carrier, "hangar", Activator.CreateInstance(AccessTools.Field(carrier.GetType(), "hangar").FieldType));
            loader.GetType().GetMethod("InitLoading").Invoke(loader, new object[] { path });
            saveHangar.Invoke(carrier, null);
            Expect(Bay("Legacy"), "Aboard", 2);
            Expect(Bay("Legacy"), "Building", 4);
            Expect(carrier, "nextCompletion", 72000);
            Console.WriteLine("PASS multi-model hangar Scribe round trip and legacy paid order migration");
            Console.WriteLine("PASS Scribe XML round trip for Dome and Shiyan ammo, old partial and expired timers");
        }
        finally
        {
            scribe.GetMethod("ForceStop").Invoke(null, null);
            File.Delete(path);
        }
    }
}
