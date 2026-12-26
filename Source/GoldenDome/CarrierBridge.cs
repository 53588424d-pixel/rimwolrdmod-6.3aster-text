using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Linq;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace GoldenDome;

// Bind the optional Tech From Terra assembly only when it is actually loaded.
[StaticConstructorOnStartup]
internal static class CarrierBridge
{
    private static readonly PropertyInfo kinds;
    private static readonly FieldInfo specialization, ability, family;
    private static readonly MethodInfo familyLabel;
    internal static bool Ready { get; }
    private static readonly Type kind, component, battleComp;
    private static readonly MethodInfo sideOf;
    private static readonly FieldInfo groups, groupCount;
    private static readonly FieldInfo size, duration, worldDef, formation;
    private static readonly PropertyInfo costs;
    private static readonly MethodInfo init, recall;

    static CarrierBridge()
    {
        var swarm = AirContacts.Swarm;
        if (swarm == null || !AirContacts.CanEngage) return;
        try
        {
            Type Air(string name) => swarm.Assembly.GetType("LDR_Air." + name, true);
            kind = Air("AircraftKindDef");
            component = Air("WorldObjectComp_AircraftSwarm");
            kinds = Air("CompAircraftNest").GetProperty("AllKinds");
            if (kinds?.PropertyType != typeof(List<>).MakeGenericType(kind)) throw new MissingMemberException("AllKinds");
            specialization = kind.GetField("specialty");
            ability = kind.GetField("ability");
            family = kind.GetField("subfaction");
            familyLabel = Air("AircraftFactionUtil").GetMethod("Label", new[] { Air("AircraftFaction") });
            size = kind.GetField("swarmSize");
            duration = kind.GetField("assemblyTicks");
            worldDef = kind.GetField("swarmWorldObjectDef");
            costs = kind.GetProperty("Costs");
            formation = swarm.GetField("formationId");
            init = swarm.GetMethod("InitSwarm", new[] { kind, typeof(int), typeof(PlanetTile), typeof(int), Air("SecondaryMissileDef") });
            recall = component.GetMethod("BeginReturn", Type.EmptyTypes);
            var land = AccessTools.DeclaredMethod(component, "CompleteReturn", Type.EmptyTypes);
            if (size?.FieldType != typeof(int) || duration?.FieldType != typeof(int) ||
                worldDef?.FieldType != typeof(WorldObjectDef) || formation?.FieldType != typeof(int) ||
                costs?.PropertyType != typeof(IEnumerable<KeyValuePair<ThingDef, int>>) ||
                init?.ReturnType != typeof(void) || recall?.ReturnType != typeof(void) || land?.ReturnType != typeof(void))
                throw new MissingMemberException("LDR_Air carrier interfaces");
            var harmony = new Harmony("goldendome.irbm.patch");
            battleComp = Air("WorldObjectComp_AirBattle");
            sideOf = battleComp.GetMethod("SideOf", new[] { typeof(Faction) });
            groups = Air("AirBattleSide").GetField("groups");
            groupCount = Air("AirBattleGroup").GetField("count");
            if (sideOf == null || groups == null || groupCount?.FieldType != typeof(int))
                throw new MissingMemberException("LDR air battle groups");
            harmony.Patch(AccessTools.DeclaredMethod(battleComp, "Begin", new[] { swarm, swarm }),
                postfix: new HarmonyMethod(typeof(CarrierBridge), nameof(BattleStarted)));
            harmony.Patch(AccessTools.DeclaredMethod(battleComp, "TryJoin", new[] { swarm }),
                postfix: new HarmonyMethod(typeof(CarrierBridge), nameof(BattleJoined)));
            harmony.Patch(AccessTools.DeclaredMethod(battleComp, "RestoreGroup", new[] {
                Air("AirBattleSide"), Air("AirBattleGroup"), typeof(PlanetTile), typeof(int) }),
                prefix: new HarmonyMethod(typeof(CarrierBridge), nameof(BeforeRestore)),
                postfix: new HarmonyMethod(typeof(CarrierBridge), nameof(AfterRestore)));
            harmony.Patch(land, prefix: new HarmonyMethod(typeof(CarrierBridge), nameof(Land)));
            // Ground nests enumerate every matching flight, including ones on
            // the same tile. Exclude only wings owned by our stations.
            foreach (string name in new[] { "AllActiveSwarms", "ActiveSwarms" })
            {
                var list = AccessTools.DeclaredMethod(Air("CompAircraftNest"), name);
                if (list?.ReturnType != typeof(List<>).MakeGenericType(swarm)) throw new MissingMethodException(name);
                harmony.Patch(list, postfix: new HarmonyMethod(typeof(CarrierBridge), nameof(ExcludeWings)));
            }
            Ready = true;
        }
        catch (Exception ex)
        {
            Log.WarningOnce("[GoldenDome] Carrier flight operations unavailable: " + ex, 7130091);
        }
    }

    internal static IEnumerable<Def> Models() => Ready && kinds.GetValue(null) is IEnumerable list
        ? list.Cast<Def>().Where(model => model != null && Capacity(model) > 0 &&
            worldDef.GetValue(model) is WorldObjectDef def && AirContacts.Swarm.IsAssignableFrom(def.worldObjectClass))
        : Enumerable.Empty<Def>();
    internal static Def Model(string id) => Ready && !string.IsNullOrEmpty(id)
        ? GenDefDatabase.GetDefSilentFail(kind, id) : null;
    internal static string Role(Def model) => specialization?.GetValue(model) as string ?? "";
    internal static string Ability(Def model) => ability?.GetValue(model) as string ?? "";
    internal static string Family(Def model) => family == null ? "" :
        familyLabel?.Invoke(null, new[] { family.GetValue(model) })?.ToString() ?? "";
    internal static string TexturePath(Def model) => (worldDef?.GetValue(model) as WorldObjectDef)?.texture;
    internal static int Capacity(Def model) => (int)size.GetValue(model);
    internal static int Ticks(Def model) => (int)duration.GetValue(model);
    internal static Dictionary<ThingDef, int> Bill(Def model, int count)
    {
        var bill = new Dictionary<ThingDef, int>();
        if (count <= 0 || count > Capacity(model)) return bill;
        foreach (var pair in (IEnumerable<KeyValuePair<ThingDef, int>>)costs.GetValue(model))
        {
            if (pair.Key == null || pair.Value <= 0) return new();
            bill[pair.Key] = checked(bill.GetValueOrDefault(pair.Key) + pair.Value * count);
        }
        return bill;
    }

    internal static WorldObject Create(Def model, int count, AirCarrier station)
    {
        if (worldDef.GetValue(model) is not WorldObjectDef def || !AirContacts.Swarm.IsAssignableFrom(def.worldObjectClass))
            return null;
        var wing = WorldObjectMaker.MakeWorldObject(def);
        if (wing.GetComponent(component) == null) return null;
        init.Invoke(wing, new object[] { model, count, station.Tile, 0, null });
        formation.SetValue(wing, -station.ID - 1);
        wing.Tile = station.Tile;
        wing.SetFaction(station.Faction);
        return wing;
    }

    internal static void Recall(WorldObject wing) => recall.Invoke(wing.GetComponent(component), null);

    internal static int Survivors(object group) => group == null ? 0 : (int)groupCount.GetValue(group);

    internal static IList Side(WorldObject battle, Faction faction)
    {
        if (!Ready || battle?.GetComponent(battleComp) is not WorldObjectComp comp) return null;
        var side = sideOf.Invoke(comp, new object[] { faction });
        return side == null ? null : groups.GetValue(side) as IList;
    }

    private static void BattleStarted(WorldObjectComp __instance, WorldObject __0, WorldObject __1)
    {
        Owner(__0)?.EnterBattle(__instance.parent);
        Owner(__1)?.EnterBattle(__instance.parent);
    }

    private static void BattleJoined(WorldObjectComp __instance, WorldObject __0, bool __result)
    {
        if (__result) Owner(__0)?.EnterBattle(__instance.parent);
    }

    private static void BeforeRestore(out int __state) => __state = Find.WorldObjects.AllWorldObjects.Count;

    // RestoreGroup creates a replacement object for exactly one surviving group.
    // Match the battle and group object before binding its newly spawned flight.
    private static void AfterRestore(WorldObjectComp __instance, object __1, bool __result, int __state)
    {
        if (!Ready || !__result) return;
        var all = Find.WorldObjects.AllWorldObjects;
        for (int i = __state; i < all.Count; i++)
        {
            var flight = all[i];
            if (!AirContacts.IsFlight(flight)) continue;
            foreach (var obj in all)
                if (obj is AirCarrier station && station.Rebind(__instance.parent, __1, flight))
                {
                    formation.SetValue(flight, -station.ID - 1);
                    return;
                }
        }
    }

    private static AirCarrier Owner(WorldObject wing)
    {
        if (!Ready || wing == null || !AirContacts.Swarm.IsInstanceOfType(wing) ||
            formation.GetValue(wing) is not int id || id >= 0) return null;
        foreach (var obj in Find.WorldObjects.AllWorldObjects)
            if (obj.ID == -id - 1 && obj is AirCarrier station && station.Owns(wing)) return station;
        return null;
    }

    private static void ExcludeWings(IList __result)
    {
        if (!Ready || __result == null) return;
        for (int i = __result.Count - 1; i >= 0; --i)
            if (Owner(__result[i] as WorldObject) != null) __result.RemoveAt(i);
    }

    private static bool Land(WorldObjectComp __instance)
    {
        var wing = __instance.parent;
        var station = Owner(wing);
        if (station == null) return true; // An orphan follows the normal ground-nest return path.
        int survivors = station.Recover(wing);
        if (survivors >= 0)
            Messages.Message("GD_WingHome".Translate(station.Label, survivors), station, MessageTypeDefOf.PositiveEvent, false);
        return false;
    }
}
