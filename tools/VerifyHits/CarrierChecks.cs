using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Xml.Linq;
using HarmonyLib;

// Run only under --air. Substitute native world registration, but exercise
// the installed swarm model, its real components and our carrier bridge.
internal static class CarrierChecks
{
    static object holder, made, grid;
    static bool Grid(ref object __result) { __result = grid; return false; }
    static object Get(object o, string key) => AccessTools.Field(o.GetType(), key).GetValue(o);
    static void Set(object o, string key, object value) => AccessTools.Field(o.GetType(), key).SetValue(o, value);
    static void Require(bool ok, string message) { if (!ok) throw new Exception("Carrier: " + message); }
    static bool Objects(ref object __result) { __result = holder; return false; }
    static bool Make(ref object __result) { __result = made; return false; }
    static bool Move(object __instance, object __0) { Set(__instance, "tile", __0); return false; }
    static bool Remove(object __0)
    {
        ((IList)Get(holder, "worldObjects")).Remove(__0);
        var set = Get(holder, "worldObjectsHashSet");
        set.GetType().GetMethod("Remove").Invoke(set, new[] { __0 });
        return false;
    }
    static object NewField(object obj, string name)
    {
        var field = AccessTools.Field(obj.GetType(), name);
        var result = Activator.CreateInstance(field.FieldType);
        field.SetValue(obj, result);
        return result;
    }
    internal static void Run(string mods, Assembly mod, Assembly ldr)
    {
        var game = Assembly.Load("Assembly-CSharp");
        Type Game(string name) => game.GetType(name, true);
        object Blank(Type type) => RuntimeHelpers.GetUninitializedObject(type);
        object Air(string name) => Blank(ldr.GetType("LDR_Air." + name, true));
        var bridge = mod.GetType("GoldenDome.CarrierBridge", true);
        object Call(string method, params object[] args) => AccessTools.Method(bridge, method).Invoke(null, args);
        var station = Blank(mod.GetType("GoldenDome.AirCarrier", true));
        var faction = Blank(Game("RimWorld.Faction"));
        Set(station, "ID", 99);
        Set(station, "factionInt", faction);
        Set(station, "tile", Activator.CreateInstance(Game("RimWorld.Planet.PlanetTile"), 42));
        holder = Blank(Game("RimWorld.Planet.WorldObjectsHolder"));
        var all = (IList)NewField(holder, "worldObjects");
        var set = NewField(holder, "worldObjectsHashSet");
        void Add(object obj) { all.Add(obj); set.GetType().GetMethod("Add").Invoke(set, new[] { obj }); }
        Add(station);
        var patch = new Harmony("goldendome.offline.hangar");
        void Mock(MethodInfo method, string name) => patch.Patch(method, prefix: new HarmonyMethod(typeof(CarrierChecks), name));
        Mock(AccessTools.PropertyGetter(Game("Verse.Find"), "WorldObjects"), nameof(Objects));
        Mock(AccessTools.PropertySetter(Game("RimWorld.Planet.WorldObject"), "Tile"), nameof(Move));
        Mock(AccessTools.Method(holder.GetType(), "Remove"), nameof(Remove));
        var missile = Blank(Assembly.Load("IRBM").GetType("IRBM.WorldObject_Missile", true));
        Set(missile, "isAntiAir", true);
        Set(missile, "targetSatellite", station);
        var index = Blank(mod.GetType("GoldenDome.InterceptorIndex", true));
        bool Incoming() => (bool)AccessTools.Method(index.GetType(), "ThreatensSite")
            .Invoke(index, new[] { missile, faction });
        var state = Assembly.Load("IRBM_AA_LostLock").GetType("IRBM_AA_LostLock.LostLockStates", true)
            .GetMethod("Get").Invoke(null, new[] { missile });
        Set(state, "lost", false);
        Set(state, "externalTarget", null);
        Require(Incoming(), "incoming anti-satellite missile");
        Set(state, "lost", true);
        Require(!Incoming(), "lost lock still counted as incoming");
        Set(state, "lost", false);
        Set(state, "externalTarget", Air("WorldObject_AircraftSwarm"));
        Require(!Incoming(), "redirected missile still counted as incoming");
        Set(state, "externalTarget", null);
        var target = Blank(missile.GetType());
        Set(missile, "targetSatellite", null);
        Set(missile, "targetMissile", target);
        object Tracked() => AccessTools.Method(index.GetType(), "ReservedTarget").Invoke(null, new[] { missile });
        Require(Tracked() == target, "valid in-flight reservation");
        Set(state, "lost", true);
        Require(Tracked() == null, "lost lock prevents fresh interception");
        Set(state, "lost", false);
        Set(state, "externalTarget", station);
        Require(Tracked() == null, "redirected flight reserves old target");
        Set(state, "externalTarget", null);
        Set(missile, "targetMissile", null);
        var aircraft = Air("WorldObject_AircraftSwarm");
        Set(aircraft, "swarmCount", 2);
        Add(aircraft);
        var guide = AccessTools.Method(mod.GetType("GoldenDome.AirContacts", true), "Guide");
        Require((bool)guide.Invoke(null, new[] { missile, aircraft }) && Tracked() == aircraft,
            "registered aircraft target reserves an interception");
        grid = Blank(Game("RimWorld.Planet.WorldGrid"));
        var surface = Blank(AccessTools.Field(grid.GetType(), "surface").FieldType);
        Set(grid, "surface", surface);
        ((IDictionary)NewField(grid, "planetLayers")).Add(0, surface);
        Mock(AccessTools.PropertyGetter(Game("Verse.Find"), "WorldGrid"), nameof(Grid));
        Set(missile, "tile", Get(station, "tile"));
        Set(aircraft, "tile", Get(station, "tile"));
        Set(aircraft, "factionInt", faction);
        bool Escort() => (bool)AccessTools.Method(guide.DeclaringType, "ThreatensPlayer")
            .Invoke(null, new[] { missile, faction });
        Set(state, "externalTarget", aircraft);
        Set(missile, "targetMissile", target);
        Require(Tracked() == aircraft && Escort(), "aircraft supersedes old missile");
        Set(missile, "targetMissile", null);
        Set(missile, "targetSatellite", station);
        Require(!Incoming() && Tracked() == aircraft && Escort(), "aircraft supersedes old satellite");
        Set(state, "lost", true);
        Require(!Escort(), "lost flight must not trigger escort");
        Require(Tracked() == null, "lost flight must not reserve aircraft");
        Remove(aircraft);
        var bomber = Blank(AccessTools.Field(guide.DeclaringType, "Bomber").GetValue(null) as Type);
        Add(bomber);
        Set(bomber, "tile", Get(station, "tile"));
        Set(bomber, "factionInt", faction);
        var newShot = Blank(missile.GetType());
        Set(newShot, "isAntiAir", true);
        Set(newShot, "tile", Get(station, "tile"));
        Set(newShot, "targetMissile", target);
        missile = newShot;
        Require((bool)guide.Invoke(null, new[] { missile, bomber }) && Tracked() == bomber && Escort(),
            "bomber registry alone supersedes old missile");
        Remove(bomber);
        Console.WriteLine("PASS aircraft escort and reservations with stale missile and satellite fields");
        Console.WriteLine("PASS satellite protection and in-flight reservations recheck lost and redirected targets");
        var defType = Game("RimWorld.WorldObjectDef");
        Mock(AccessTools.Method(Game("RimWorld.Planet.WorldObjectMaker"), "MakeWorldObject", new[] { defType }), nameof(Make));
        var kinds = XDocument.Load(Path.Combine(mods, "3843324941/1.7/Defs/Carrier/Carrier_Kinds_Factions.xml")).Root;
        var textures = XDocument.Load(Path.Combine(mods, "3843324941/1.7/Defs/Carrier/Carrier_Swarms_Factions.xml"))
            .Root.Elements("WorldObjectDef").ToDictionary(x => (string)x.Element("defName"), x => (string)x.Element("texture"));
        NewField(station, "hangar");
        object Hangar(string method, params object[] args) => AccessTools.Method(station.GetType(), method).Invoke(station, args);
        var catalog = AccessTools.Field(ldr.GetType("LDR_Air.CompAircraftNest", true), "allKinds");
        var list = (IList)Activator.CreateInstance(catalog.FieldType);
        catalog.SetValue(null, list);
        foreach (var xml in kinds.Elements("LDR_Air.AircraftKindDef"))
        {
            var id = (string)xml.Element("defName");
            var model = Air("AircraftKindDef");
            Set(model, "defName", id);
            int size = (int)xml.Element("swarmSize");
            Set(model, "swarmSize", size);
            Set(model, "assemblyTicks", (int)xml.Element("assemblyTicks"));
            var defs = (IList)NewField(model, "costThingDefs");
            foreach (var value in xml.Element("costThingDefs").Elements())
            {
                var item = Blank(Game("Verse.ThingDef"));
                Set(item, "defName", value.Value);
                defs.Add(item);
            }
            Set(model, "costCounts", xml.Element("costCounts").Elements().Select(e => (int)e).ToList());
            list.Add(model);
            int components = (int)xml.Element("costCounts").Elements().ElementAt(1);
            var bill = (IDictionary)Call("Bill", model, size);
            Require((int)bill[defs[0]] == 240 && (int)bill[defs[1]] == components * size, "full bill");
            Require((int)((IDictionary)Call("Bill", model, 1))[defs[1]] == components, "replace losses only");
            var def = Blank(defType);
            made = Air("WorldObject_AircraftSwarm");
            Set(def, "worldObjectClass", made.GetType());
            Set(def, "canHaveFaction", true);
            Set(model, "swarmWorldObjectDef", def);
            string texture = textures[(string)xml.Element("swarmWorldObjectDef")];
            Set(def, "texture", texture);
            Require((string)Call("TexturePath", model) == texture &&
                File.Exists(Path.Combine(mods, "3843324941/1.7/Textures", texture + ".png")), "nest preview " + id);
            Set(made, "def", def);
            ((IList)NewField(made, "comps")).Add(Air("WorldObjectComp_AircraftSwarm"));
            var flight = Call("Create", model, size, station);
            Require(flight == made && Get(flight, "kindDef") == model && (int)Get(flight, "swarmCount") == size
                && Get(flight, "homeTile").Equals(Get(station, "tile")), "native flight initialization");
            Add(flight);
            Set(station, "wing", flight);
            Set(station, "modelId", id);
            Require((int)Hangar("Missing", model) == 0 && !(bool)Hangar("StartOrder", model, size, 100),
                "deployed model cannot be duplicated");
            Require(Call("Owner", flight) == station, "find mother station");
            var battle = Air("WorldObject_AirBattle");
            var component = Air("WorldObjectComp_AirBattle");
            ((IList)NewField(battle, "comps")).Add(component);
            Set(component, "parent", battle);
            var side = Air("AirBattleSide");
            Set(component, "sideA", side);
            Set(side, "faction", faction);
            var group = Air("AirBattleGroup");
            ((IList)NewField(side, "groups")).Add(group);
            Call("BattleJoined", component, flight, true);
            Require(Get(station, "wing") == battle && Get(station, "battleGroup") == group, "enter air battle");
            Remove(flight);
            var survivor = Air("WorldObject_AircraftSwarm");
            Set(survivor, "factionInt", faction);
            Set(survivor, "swarmCount", size - 1);
            Add(survivor);
            Call("AfterRestore", component, Air("AirBattleGroup"), true, all.Count - 1);
            Require(Call("Owner", survivor) == null, "ignore unrelated group");
            Call("AfterRestore", component, group, true, all.Count - 1);
            Require(Call("Owner", survivor) == station, "rebind after air battle");
            int Recover() => (int)AccessTools.Method(station.GetType(), "Recover").Invoke(station, new[] { survivor });
            Require(Recover() == size - 1 && Recover() == -1 && !all.Contains(survivor)
                && (int)Get(Hangar("Slot", id), "Aboard") == size - 1, "single survivor recovery");
            Require((int)Hangar("Missing", model) == 1 && (bool)Hangar("StartOrder", model, 1, list.Count * 100)
                && !(bool)Hangar("StartOrder", model, 1, 0), "only one replenishment per type");
        }
        Require(list.Count >= 22 && ((IEnumerable)Call("Models")).Cast<object>().SequenceEqual(list.Cast<object>()), "full nest catalog");
        Require(((IList)Get(station, "hangar")).Count == list.Count, "all aircraft types coexist");
        Remove(station); // completion without in-game notifications
        int first = (int)Get(station, "nextCompletion");
        Hangar("CompleteOrders", first);
        foreach (var model in list)
        {
            var slot = Hangar("Slot", Get(model, "defName"));
            int due = (int)Get(slot, "Due");
            Require((int)Get(slot, "Aboard") + (int)Get(slot, "Building") == (int)Get(model, "swarmSize") &&
                (due == 0 || due > first), "independent order deadlines");
        }
        Hangar("CompleteOrders", int.MaxValue);
        foreach (var model in list)
            Require((int)Get(Hangar("Slot", Get(model, "defName")), "Aboard") == (int)Get(model, "swarmSize"),
                "full simultaneous stock");
        Console.WriteLine($"PASS {list.Count} Terra textures, independent stock, parallel reinforcement and deployment guard");
        Console.WriteLine($"PASS {list.Count} Terra wing bills, launch, air battle identity, survivor recovery and duplicate prevention");
    }
}
