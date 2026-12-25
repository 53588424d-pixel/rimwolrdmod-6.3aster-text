using System;
using System.Collections.Generic;
using HarmonyLib;
using IRBM;
using RimWorld.Planet;
using Verse;

namespace GoldenDome;

public sealed partial class InterceptorIndex : WorldComponent
{
    private readonly List<KineticInterceptor> shots = new();
    public InterceptorIndex(World world) : base(world) { }

    public override void FinalizeInit(bool fromLoad)
    {
        base.FinalizeInit(fromLoad);
        RestoreOrigins();
        shots.Clear();
        groups.Clear();
        foreach (var obj in world.worldObjects.AllWorldObjects)
            if (obj is KineticInterceptor shot) Register(shot);
            else if (obj is CombatGroup group) RegisterGroup(group);
    }

    internal void Register(KineticInterceptor shot)
    {
        if (!shots.Contains(shot)) shots.Add(shot);
    }

    internal void Unregister(KineticInterceptor shot) => shots.Remove(shot);

    internal int Count(WorldObject_Missile target)
    {
        if (target == null || target.Destroyed) return 0;
        int count = 0;
        foreach (var shot in shots)
            if (!shot.Destroyed && shot.Target == target && world.worldObjects.Contains(shot)) count++;
        foreach (var group in groups)
        {
            if (group.Destroyed || group.Control == null) continue;
            int locks = group.Control.Locks(target.ID);
            if (locks > 0 && group.Faction == RimWorld.Faction.OfPlayer && world.worldObjects.Contains(group))
                count += locks;
        }
        return count;
    }

    public static void AddCount(WorldObject_Missile __0, ref int __result) =>
        __result += Find.World?.GetComponent<InterceptorIndex>()?.Count(__0) ?? 0;
}

[StaticConstructorOnStartup]
internal static class InterceptorCountPatch
{
    static InterceptorCountPatch()
    {
        try
        {
            var original = AccessTools.DeclaredMethod(typeof(Building_MissileSilo),
                "CountActiveInterceptorsFor", new[] { typeof(WorldObject_Missile) });
            if (original?.ReturnType != typeof(int)) throw new MissingMethodException("IRBM interceptor count");
            new Harmony("goldendome.irbm.patch").Patch(original,
                postfix: new HarmonyMethod(typeof(InterceptorIndex), nameof(InterceptorIndex.AddCount)));
        }
        catch (Exception ex)
        {
            Log.WarningOnce("[GoldenDome] Ground silos cannot count orbital interceptors. " + ex, 7130063);
        }
    }
}
