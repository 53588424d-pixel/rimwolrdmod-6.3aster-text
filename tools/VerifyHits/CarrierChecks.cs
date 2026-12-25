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
    static object holder, made;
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
        var defType = Game("RimWorld.WorldObjectDef");
        Mock(AccessTools.Method(Game("RimWorld.Planet.WorldObjectMaker"), "MakeWorldObject", new[] { defType }), nameof(Make));
        var kinds = XDocument.Load(Path.Combine(mods, "3843324941/1.7/Defs/Carrier/Carrier_Kinds_Factions.xml")).Root;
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
            Set(made, "def", def);
            ((IList)NewField(made, "comps")).Add(Air("WorldObjectComp_AircraftSwarm"));
            var flight = Call("Create", model, size, station);
            Require(flight == made && Get(flight, "kindDef") == model && (int)Get(flight, "swarmCount") == size
                && Get(flight, "homeTile").Equals(Get(station, "tile")), "native flight initialization");
            Add(flight);
            Set(station, "wing", flight);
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
                && (int)Get(station, "aboard") == size - 1, "single survivor recovery");
        }
        Require(list.Count >= 22 && ((IEnumerable)Call("Models")).Cast<object>().SequenceEqual(list.Cast<object>()), "full nest catalog");
        Console.WriteLine($"PASS {list.Count} Terra wing bills, launch, air battle identity, survivor recovery and duplicate prevention");
    }
}
