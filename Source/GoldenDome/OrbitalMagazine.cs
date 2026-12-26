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
    internal int Tubes { get; private set; } = Capacity;
    internal int Loaded => Math.Min(Tubes, Ready.Count);
    internal bool InTube(LoadedMissile missile)
    {
        int index = Ready.IndexOf(missile);
        return index >= 0 && index < Tubes;
    }
    internal int Free => Math.Max(0, Tubes - Ready.Count - Pending);

    // Existing paid orders wait for space. Never discard a missile in a free tube.
    internal LoadedMissile Resize(int members, Func<int, int> choose)
    {
        // During migration, keep any surplus at the back of the existing list.
        // Only the first Tubes rounds may launch. A spent round frees a tube for the next.
        int before = Tubes;
        Tubes = Math.Clamp(members, 0, Capacity);
        LoadedMissile lost = null;
        if (choose != null && Tubes < before && Ready.Count >= before)
        {
            int index = choose(before);
            lost = Ready[index];
            Ready.RemoveAt(index);
        }
        if (Pending > 0 && Ready.Count >= Tubes) Due = 0;
        return lost;
    }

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
        if (Pending <= 0 || Ready.Count >= Tubes) return false;
        if (Due == 0) Due = now + AssemblyTicks;
        if (now < Due) return false;
        while (Pending > 0 && now >= Due && Ready.Count < Tubes)
        {
            Ready.Add(new LoadedMissile { bodyDef = Order.bodyDef, warheadDef = Order.warheadDef });
            Pending--;
            Due += AssemblyTicks;
        }
        if (Pending > 0 && Ready.Count >= Tubes) Due = 0;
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
        body?.worldObjectDef?.worldObjectClass != null &&
        typeof(WorldObject_Missile).IsAssignableFrom(body.worldObjectDef.worldObjectClass) &&
        (body.aaStages is { Count: > 0 } || body.stages is { Count: > 0 } && body.maxRange > 0) &&
        Researched(body.researchPrerequisites);

    internal static bool AirPayload(MissileWarheadDef head) =>
        head?.payloadComps is { Count: > 0 } &&
        head.payloadComps.All(p => p is WorldObjectCompProperties_AntiAirPayload);

    internal static bool CanFly(MissileBodyDef body, MissileWarheadDef head) =>
        body != null && (AirPayload(head) ? body.aaStages is { Count: > 0 } :
            GroundPayload(head) && body.stages is { Count: > 0 } && body.maxRange > 0);

    internal static bool GroundPayload(MissileWarheadDef head) =>
        head?.payloadComps is { Count: > 0 } &&
        head.payloadComps.All(p => p is WorldObjectCompProperties_TacticalPayload or WorldObjectCompProperties_StrategicPayload);

    internal static bool Compatible(MissileBodyDef body, MissileWarheadDef head) =>
        CanFly(body, head) && Researched(head.researchPrerequisites) &&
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
