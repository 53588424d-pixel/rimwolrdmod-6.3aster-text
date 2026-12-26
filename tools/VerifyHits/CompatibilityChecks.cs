using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Xml.Linq;
using HarmonyLib;

internal static class CompatibilityChecks
{
    static object divertedTo;
    static MethodInfo bindDecoy;
    static void Divert(object __0) => bindDecoy.Invoke(null, new[] { __0, divertedTo });
    static bool SkipDraw() => false;

    private static void Require(bool ok, string what)
    {
        if (!ok) throw new InvalidOperationException("Optional compatibility: " + what);
    }

    internal static void Catalog(string mods, Assembly mod, Assembly irbm)
    {
        var air = mod.GetType("GoldenDome.AirContacts", true);
        Require(!(bool)AccessTools.Property(air, "CanEscort").GetValue(null), "absent air mods");
        Require(!(bool)AccessTools.Property(air, "CanEngage").GetValue(null) &&
            !(bool)AccessTools.Property(mod.GetType("GoldenDome.CarrierBridge", true), "Ready").GetValue(null),
            "no Terra combat or hangar without air DLL");
        var catalog = mod.GetType("GoldenDome.OrbitalCatalog", true);
        var dependencies = XDocument.Load("About/About.xml").Root.Element("modDependencies")
            .Elements("li").Select(li => li.Element("packageId").Value).ToHashSet();
        Require(dependencies.SetEquals(new[] { "brrainz.harmony", "kazepsi.irbm" }) &&
            !mod.GetReferencedAssemblies().Any(a => a.Name.StartsWith("LDR")), "optional Terra");
        Console.WriteLine("PASS base only, no Terra dependency");
        var core = Path.Combine(mods, "3854506822/1.7/Defs/MissileDefs/MissileBody.xml");
        var standard = XDocument.Load(core).Root.Elements("IRBM.MissileBodyDef")
            .Single(e => (string)e.Element("defName") == "IRBM_SM_6");
        var options = standard.Element("compatibleWarheads").Elements("li").Select(e => e.Value).ToHashSet();
        Require(standard.Element("stages").HasElements && standard.Element("aaStages").HasElements &&
            options.Contains("IRBM_Warhead_Tactical_HE") && options.Contains("IRBM_Warhead_AntiAir_Kinetic"),
            "SM-6 dual role");
        var hades = Path.Combine(mods, "3748354722/Defs");
        if (Directory.Exists(hades))
        {
            var defs = Directory.EnumerateFiles(hades, "*.xml", SearchOption.AllDirectories)
                .SelectMany(p => XDocument.Load(p).Root.Elements()).ToList();
            var chassis = defs.Single(d => (string)d.Element("defName") == "IRBM_HADES");
            var payload = defs.Single(d => (string)d.Element("defName") == "IRBM_Warhead_HADES");
            Require(chassis.Element("stages").HasElements && (int)chassis.Element("maxRange") > 0 &&
                chassis.Element("compatibleWarheads").Elements("li").Any(e => e.Value == "IRBM_Warhead_HADES") &&
                chassis.Element("researchPrerequisites").HasElements && payload.Element("researchPrerequisites").HasElements &&
                payload.Element("payloadComps").Elements("li").Any(e =>
                    (string)e.Attribute("Class") == "IRBM.WorldObjectCompProperties_StrategicPayload") &&
                payload.Descendants("YQY_CollapseFluid").Any(), "HADES live strategic recipe");
            Console.WriteLine("PASS SM-6 dual role and optional HADES XML");
        }
        var dir = Path.Combine(mods, "3843324941/1.7/Defs/MissileDefs");
        if (!Directory.Exists(dir)) { Console.WriteLine("SKIP Terra not installed"); return; }
        var elements = Directory.EnumerateFiles(dir, "*.xml")
            .SelectMany(p => XDocument.Load(p).Root.Elements("IRBM.MissileBodyDef")).ToList();
        var s500 = elements.Single(e => (string)e.Element("defName") == "LDR_S500_40N6M");
        Require(s500.Element("aaStages").HasElements && s500.Element("researchPrerequisites").HasElements &&
            elements.Any(e => (string)e.Attribute("Name") == (string)s500.Attribute("ParentName") &&
                e.Element("compatibleWarheads").HasElements), "S-500 inherited air payloads");
        var ids = (string[])AccessTools.Field(catalog, "Carriers").GetValue(null);
        Require(ids.Distinct().Count() == 10 && !ids.Contains("IRBM_HADES"), "carrier allowlist");
        var body = irbm.GetType("IRBM.MissileBodyDef", true);
        var head = irbm.GetType("IRBM.MissileWarheadDef", true);
        object Def(Type type, string id)
        {
            var def = RuntimeHelpers.GetUninitializedObject(type);
            AccessTools.Field(type, "defName").SetValue(def, id);
            return def;
        }
        IList List() => (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(head));
        var payloads = List();
        var allowed = (string[])AccessTools.Field(catalog, "SatellitePayloads").GetValue(null);
        Require(allowed.Length == 5 && allowed.ToHashSet().SetEquals(new[] { "GD_Warhead_CombatGroup", "GD_Warhead_AirCarrier",
            "GD_Warhead_Shiyan33", "GD_Warhead_WarningSat", "GD_Warhead_SyncShiyan33" }), "active Terra payloads");
        foreach (var id in allowed)
            payloads.Add(Def(head, id));
        var field = body.GetField("compatibleWarheads");
        bool Extend(object b) => (bool)AccessTools.Method(catalog, "Extend").Invoke(null, new object[] { b, payloads });
        int inherited = 0;
        foreach (var id in ids)
        {
            var xml = elements.Single(x => (string)x.Element("defName") == id);
            if (xml.Element("compatibleWarheads") == null)
            {
                string parent = (string)xml.Attribute("ParentName");
                Require(parent != null, id);
                xml = elements.Single(x => (string)x.Attribute("Name") == parent);
                inherited++;
            }
            var old = List();
            foreach (var h in xml.Element("compatibleWarheads").Elements("li")) old.Add(Def(head, h.Value));
            int originals = old.Count;
            var carrier = Def(body, id);
            field.SetValue(carrier, old);
            Require(Extend(carrier) && !Extend(carrier), "idempotence " + id);
            var updated = (IList)field.GetValue(carrier);
            Require(originals > 0 && old.Count == originals && updated.Count == originals + payloads.Count &&
                payloads.Cast<object>().All(updated.Contains), "parent isolation " + id);
            var other = Def(body, "LDR_Skiller");
            field.SetValue(other, old);
            Require(!Extend(other), "unrelated carrier");
        }
        Console.WriteLine($"PASS 10 Terra carriers x {payloads.Count} payloads, {inherited} inherited, repeat and isolation");
    }

    // Explicit opt-in offline check against the locally installed workshop DLLs.
    private static readonly string[] AirFiles =
    {
        "3843324941/1.7/Assemblies/LDR_Air.dll",
        "3843324941/1.7/IRBMAdapter/Assemblies/LDR_Air_IRBM.dll",
        "3722200231/Assemblies/IRBMpach(harmony2).dll",
        "3847889761/Assemblies/IRBM_AA_LostLock.dll",
        "3859576109/Assemblies/IRBM_AA_Overhaul.dll"
    };

    // Optional integrations resolve once per process. Test each independently.
    internal static void SingleAir(string mods, Assembly mod, bool terra)
    {
        Assembly Load(int index) => Assembly.LoadFrom(Path.Combine(mods, AirFiles[index]));
        var addon = Load(terra ? 0 : 2);
        if (terra) Load(1);
        var air = mod.GetType("GoldenDome.AirContacts", true);
        var bridge = mod.GetType("GoldenDome.CarrierBridge", true);
        bool Flag(Type type, string key) => (bool)AccessTools.Property(type, key).GetValue(null);
        Require(Flag(air, "CanAim") && Flag(air, "CanEscort") && Flag(air, "CanEngage") == terra &&
                Flag(bridge, "Ready") == terra, "isolated aircraft capabilities");
        var craft = RuntimeHelpers.GetUninitializedObject(addon.GetType(terra
            ? "LDR_Air.WorldObject_AircraftSwarm" : "YQYIRBMpack.WorldObject_StrategicBomber", true));
        if (terra) AccessTools.Field(craft.GetType(), "swarmCount").SetValue(craft, 2);
        var missile = RuntimeHelpers.GetUninitializedObject(Assembly.Load("IRBM").GetType("IRBM.WorldObject_Missile", true));
        Require((bool)AccessTools.Method(air, "Guide").Invoke(null, new[] { missile, craft }) &&
                (bool)AccessTools.Method(air, "StillTracking").Invoke(null, new[] { missile, craft }),
                "air guidance without LostLock");
        Console.WriteLine(terra ? "PASS Terra alone, carrier and guidance" : "PASS bombers alone, guidance without carrier");
    }

    internal static void Air(string mods, Assembly mod)
    {
        var loaded = AirFiles.Select(f => Assembly.LoadFrom(Path.Combine(mods, f))).ToArray();
        var air = mod.GetType("GoldenDome.AirContacts", true);
        Require((bool)AccessTools.Property(air, "CanEscort").GetValue(null), "escort enabled");
        var bridge = mod.GetType("GoldenDome.CarrierBridge", true);
        Require((bool)AccessTools.Property(bridge, "Ready").GetValue(null), "carrier landing hooks");
        foreach (string name in new[] { "SwarmTarget", "BomberTarget", "LockState", "Decoy", "Kind", "Count", "Vehicle", "Lost", "External" })
            Require(AccessTools.Field(air, name).GetValue(null) != null, name);
        bool Visible(Assembly asm, string name)
        {
            var obj = RuntimeHelpers.GetUninitializedObject(asm.GetType(name, true));
            return (bool)AccessTools.Method(air, "Visible").Invoke(null, new[] { obj });
        }
        Require(Visible(loaded[0], "LDR_Air.WorldObject_AircraftSwarm") &&
            Visible(loaded[0], "LDR_Air.WorldObject_AirOrdnance") &&
            Visible(loaded[2], "YQYIRBMpack.WorldObject_StrategicBomber"), "supported air contacts");
        Require(!Visible(loaded[0], "LDR_Air.WorldObject_AirBattle") &&
            !Visible(loaded[2], "YQYIRBMpack.WorldObject_UnderwaterVehicle") &&
            !Visible(loaded[4], "IRBM_AA_LostLock.WorldObject_AADecoy"), "excluded contacts");
        var missileType = Assembly.Load("IRBM").GetType("IRBM.WorldObject_Missile", true);
        var incoming = RuntimeHelpers.GetUninitializedObject(missileType);
        var second = RuntimeHelpers.GetUninitializedObject(missileType);
        object AirObject(int index, string name) => RuntimeHelpers.GetUninitializedObject(loaded[index].GetType(name, true));
        var swarm = AirObject(0, "LDR_Air.WorldObject_AircraftSwarm");
        var count = AccessTools.Field(swarm.GetType(), "swarmCount");
        count.SetValue(swarm, 2);
        bool Loss() => (bool)AccessTools.Method(air, "TakeLoss").Invoke(null, new[] { swarm });
        Require(!Loss() && (int)count.GetValue(swarm) == 1 && Loss() && (int)count.GetValue(swarm) == 0,
            "one airframe per hit");
        Console.WriteLine("PASS native aircraft loss and carrier hook installation");
        var bomber = AirObject(2, "YQYIRBMpack.WorldObject_StrategicBomber");
        var decoy = AirObject(4, "IRBM_AA_LostLock.WorldObject_AADecoy");
        var matches = AccessTools.Method(mod.GetType("GoldenDome.OrbitalSatellite", true), "Matches");
        bool Manual(object obj) => (bool)matches.Invoke(null, new object[] { obj, false });
        count.SetValue(swarm, 2);
        Require(Manual(swarm) && Manual(bomber) && !Manual(decoy) && AccessTools.Field(air, "Report").GetValue(null) != null,
            "manual Terra and YQY targets and shot-down registry");
        Console.WriteLine("PASS manual bomber and squadron targets, decoy excluded");
        object Target(object m) => AccessTools.Method(air, "CurrentAircraft").Invoke(null, new[] { m });
        bool Guide(object m, object target) => (bool)AccessTools.Method(air, "Guide").Invoke(null, new[] { m, target });
        Require(Guide(incoming, swarm) && Guide(second, bomber), "orbital air guidance");
        Require(Target(incoming) == swarm && Target(second) == bomber, "both target registries");
        var state = loaded[3].GetType("IRBM_AA_LostLock.LostLockStates", true)
            .GetMethod("Get").Invoke(null, new[] { incoming });
        var lost = state.GetType().GetField("lost");
        var external = state.GetType().GetField("externalTarget");
        bool Tracking(object obj) => (bool)AccessTools.Method(air, "StillTracking").Invoke(null, new[] { incoming, obj });
        lost.SetValue(state, true);
        Require(!Tracking(swarm), "direct threat lost");
        Require(Target(incoming) == null, "lost lock suppresses stale registry");
        lost.SetValue(state, false);
        external.SetValue(state, bomber);
        Require(!Tracking(swarm) && Tracking(bomber), "direct threat redirected");
        Require(Target(incoming) == bomber, "new target takes precedence");
        external.SetValue(state, decoy);
        Require(Target(incoming) == null, "no escort on decoy");
        Console.WriteLine("PASS optional air types, registry delegates, lost lock, decoy, air battle and submerged exclusions");
        // Drive the actual diversion binding inside Bind, without a running world or a random roll.
        var patch = new Harmony("goldendome.offline.decoy");
        var bind = loaded[2].GetType("YQYIRBMpack.BomberAntiAirRegistry", true).GetMethod("Bind");
        var draw = AccessTools.PropertyGetter(Assembly.Load("Assembly-CSharp").GetType("RimWorld.Planet.WorldObject"), "DrawPos");
        var overhaul = loaded[4].GetType("IRBM_AA_LostLock.DecoyOverhaul", true);
        bindDecoy = AccessTools.Method(overhaul, "Bind");
        divertedTo = decoy;
        patch.Patch(draw, prefix: new HarmonyMethod(typeof(CompatibilityChecks), nameof(SkipDraw)));
        patch.Patch(bind, postfix: new HarmonyMethod(typeof(CompatibilityChecks), nameof(Divert)));
        try
        {
            var diverted = RuntimeHelpers.GetUninitializedObject(missileType);
            Require(Guide(diverted, bomber) && Target(diverted) == null &&
                (bool)AccessTools.Method(overhaul, "IsBoundToDecoy").Invoke(null, new[] { diverted }),
                "at-bind diversion consumes the shot without reserving the bomber");
            Console.WriteLine("PASS immediate bomber decoy binding accepted without aircraft reservation");
        }
        finally
        {
            patch.Unpatch(bind, AccessTools.Method(typeof(CompatibilityChecks), nameof(Divert)));
            patch.Unpatch(draw, AccessTools.Method(typeof(CompatibilityChecks), nameof(SkipDraw)));
        }
        CarrierChecks.Run(mods, mod, loaded[0]);
    }
}
