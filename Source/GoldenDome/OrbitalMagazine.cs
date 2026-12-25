using System;
using System.Collections.Generic;
using System.Linq;
using IRBM;
using RimWorld;
using Verse;

namespace GoldenDome;

internal sealed class OrbitalMagazine : IExposable
{
    public OrbitalMagazine() { }

    internal const int Capacity = 6, AssemblyTicks = 2500;
    internal List<LoadedMissile> Ready = new();
    internal LoadedMissile Order;
    internal int Pending, Due;
    internal int Free => Capacity - Ready.Count - Pending;

    internal bool CanOrder(int count) => Pending == 0 && count > 0 && count <= Free;

    internal bool Schedule(LoadedMissile missile, int count, int now)
    {
        if (!CanOrder(count) || !Valid(missile)) return false;
        Order = missile;
        Pending = count;
        Due = now + AssemblyTicks;
        return true;
    }

    internal bool Advance(int now)
    {
        if (Pending <= 0 || now < Due) return false;
        while (Pending > 0 && now >= Due)
        {
            Ready.Add(new LoadedMissile { bodyDef = Order.bodyDef, warheadDef = Order.warheadDef });
            Pending--;
            Due += AssemblyTicks;
        }
        if (Pending == 0)
        {
            Order = null;
            Due = 0;
        }
        return true;
    }

    private static bool Valid(LoadedMissile m) => m?.bodyDef != null && m.warheadDef != null;

    public void ExposeData()
    {
        Scribe_Collections.Look(ref Ready, "stock", LookMode.Deep);
        Scribe_Deep.Look(ref Order, "order");
        Scribe_Values.Look(ref Pending, "pending", 0);
        Scribe_Values.Look(ref Due, "due", 0);
        if (Scribe.mode != LoadSaveMode.PostLoadInit) return;
        Ready ??= new();
        Ready.RemoveAll(m => !Valid(m));
        Pending = Valid(Order) ? Math.Clamp(Pending, 0, Math.Max(0, Capacity - Ready.Count)) : 0;
        if (Pending == 0) Order = null;
    }
}

internal static class OrbitalSupply
{
    internal static bool Researched(List<ResearchProjectDef> tech) =>
        tech is { Count: > 0 } && tech.All(r => r != null && r.IsFinished);

    internal static bool BodySupported(MissileBodyDef body) =>
        body?.worldObjectDef?.worldObjectClass != null && OrbitalCatalog.AllowedBody(body.defName) &&
        typeof(WorldObject_Missile).IsAssignableFrom(body.worldObjectDef.worldObjectClass) &&
        body.stages is { Count: > 0 } && body.maxRange > 0 && Researched(body.researchPrerequisites);

    internal static bool GroundPayload(MissileWarheadDef head) =>
        head?.payloadComps is { Count: > 0 } &&
        head.payloadComps.All(p => p is WorldObjectCompProperties_TacticalPayload or WorldObjectCompProperties_StrategicPayload);

    internal static bool Compatible(MissileBodyDef body, MissileWarheadDef head) =>
        body != null && OrbitalCatalog.AllowedBody(body.defName) && GroundPayload(head) && OrbitalCatalog.AllowedHead(head.defName) && Researched(head.researchPrerequisites) &&
        (body.compatibleWarheads.NullOrEmpty() || body.compatibleWarheads.Contains(head));

    internal static Dictionary<ThingDef, int> Bill(MissileBodyDef body, MissileWarheadDef head, int count)
    {
        var totals = new Dictionary<ThingDef, int>();
        if (body == null || head == null || count < 1 || count > OrbitalMagazine.Capacity) return totals;
        foreach (var list in new[] { body.costList, head.costList })
        {
            if (list == null) continue;
            foreach (var item in list)
            {
                if (item?.thingDef == null || item.count <= 0) return new();
                long total = totals.GetValueOrDefault(item.thingDef) + (long)item.count * count;
                if (total > int.MaxValue) return new();
                totals[item.thingDef] = (int)total;
            }
        }
        return totals;
    }

    internal static bool Home(Map map) => map != null && Find.Maps.Contains(map) && map.IsPlayerHome && !map.IsPocketMap;

    // Scan only when a bill changes or the player accepts it. Overlapping beacons share stacks.
    internal static IEnumerable<Thing> Materials(Map map)
    {
        if (!Home(map)) yield break;
        var seen = new HashSet<IntVec3>();
        foreach (var beacon in Building_OrbitalTradeBeacon.AllPowered(map))
            foreach (var cell in beacon.TradeableCells)
            {
                if (!seen.Add(cell)) continue;
                foreach (var thing in cell.GetThingList(map))
                    if (thing.def.category == ThingCategory.Item && thing.Spawned && !thing.IsForbidden(Faction.OfPlayer)
                        && !thing.IsBurning() && thing.stackCount > 0)
                        yield return thing;
            }
    }

    internal static List<(Thing stack, int quantity)> Plan(Dictionary<ThingDef, int> bill, IEnumerable<Thing> stacks)
    {
        if (bill.Count == 0) return null;
        var left = new Dictionary<ThingDef, int>(bill);
        var plan = new List<(Thing, int)>();
        var seen = new HashSet<Thing>();
        foreach (var stack in stacks)
        {
            if (!left.TryGetValue(stack.def, out int need) || !seen.Add(stack)) continue;
            int take = Math.Min(need, stack.stackCount);
            if (take <= 0) continue;
            plan.Add((stack, take));
            if (take == need) left.Remove(stack.def);
            else left[stack.def] = need - take;
            if (left.Count == 0) return plan;
        }
        return null;
    }

    internal static bool Assemble(OrbitalMagazine magazine, Map map, MissileBodyDef body,
        MissileWarheadDef head, int count, int now)
    {
        if (!magazine.CanOrder(count) || !Home(map) || !BodySupported(body) || !Compatible(body, head)) return false;
        return Pay(map, Bill(body, head, count), () =>
            magazine.Schedule(new LoadedMissile { bodyDef = body, warheadDef = head }, count, now));
    }

    internal static bool Pay(Map map, Dictionary<ThingDef, int> bill, Func<bool> commit)
    {
        if (!Home(map)) return false;
        var plan = Plan(bill, Materials(map));
        if (plan == null) return false;
        var taken = new List<(Thing item, IntVec3 cell)>();
        bool committed = false;
        try
        {
            foreach (var (stack, quantity) in plan)
            {
                if (!stack.Spawned || stack.Map != map || stack.stackCount < quantity) return false;
                var cell = stack.Position;
                taken.Add((stack.SplitOff(quantity), cell));
            }
            committed = commit();
            return committed;
        }
        finally
        {
            foreach (var (item, cell) in taken)
                if (committed) item.Destroy(DestroyMode.Vanish);
                else GenPlace.TryPlaceThing(item, cell, map, ThingPlaceMode.Near);
        }
    }
}
