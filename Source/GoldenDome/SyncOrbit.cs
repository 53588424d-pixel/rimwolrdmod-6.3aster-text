using System;
using HarmonyLib;
using IRBM;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace GoldenDome;

public sealed partial class OrbitalSatellite
{
    private bool IsSyncProbe => def?.defName == "GD_SyncProbe_Object";
    internal bool Stationary => IsSyncProbe && SyncOrbit.Ready && Tile.Valid && Tile.Layer == Find.WorldGrid.Surface;

    // The native saved tile is the only anchor. Neither the random offset nor
    // the changing angle of the base orbit contributes to this position.
    public override Vector3 DrawPos => Stationary
        ? Tile.Layer.Origin + SyncOrbit.Position(Find.WorldGrid.GetTileCenter(Tile))
        : base.DrawPos;

    private Command_Action AnchorCommand() => new()
    {
        groupable = false,
        defaultLabel = "GD_SyncAnchor".Translate(),
        defaultDesc = "GD_SyncAnchorDesc".Translate(),
        icon = ContentFinder<Texture2D>.Get(def.texture),
        action = () => Find.WorldTargeter.BeginTargeting(target =>
        {
            if (Destroyed || !Spawned || Faction != Faction.OfPlayer || !Stationary) return true;
            if (!CanAnchor(target))
            {
                Messages.Message("GD_SyncChoose".Translate(), MessageTypeDefOf.RejectInput, false);
                return false;
            }
            Tile = target.Tile;
            Messages.Message("GD_SyncMoved".Translate(Label, Tile.tileId), this, MessageTypeDefOf.PositiveEvent, false);
            return true;
        }, canTargetTiles: true, extraLabelGetter: target => CanAnchor(target)
            ? "GD_SyncPreview".Translate(target.Tile.tileId) : "GD_SyncChoose".Translate(), showCancelButton: true)
    };

    private static bool CanAnchor(GlobalTargetInfo target) => target.IsValid && target.Tile.Valid
        && target.Tile.Layer == Find.WorldGrid.Surface && Find.WorldGrid.InBounds(target.Tile);
}

[StaticConstructorOnStartup]
internal static class SyncOrbit
{
    internal const int Height = 100;
    internal static bool Ready { get; }

    static SyncOrbit()
    {
        try
        {
            var harmony = new Harmony("goldendome.irbm.patch");
            var future = AccessTools.DeclaredMethod(typeof(WorldObject_Satellite), "GetFuturePosition", new[] { typeof(float) });
            var ai = AccessTools.DeclaredMethod(typeof(AIFactionMissileUtility), "IsSatelliteTargetable",
                new[] { typeof(WorldObject), typeof(WorldObject_Satellite) });
            if (future?.ReturnType != typeof(Vector3) || future.IsStatic || ai?.ReturnType != typeof(bool) || !ai.IsStatic)
                throw new MissingMethodException("IRBM satellite prediction or targeting changed");
            harmony.Patch(future, prefix: new HarmonyMethod(typeof(SyncOrbit), nameof(Predict)));
            harmony.Patch(ai, prefix: new HarmonyMethod(typeof(SyncOrbit), nameof(Targetable)));
            Ready = true;
        }
        catch (Exception error)
        {
            Log.WarningOnce("[GoldenDome] Fixed orbit unavailable. Probe uses IRBM orbit. " + error, 7130087);
        }
    }

    internal static Vector3 Position(Vector3 center) => center + center.normalized * Height;
    internal static bool AboveHorizon(Vector3 site, Vector3 satellite) =>
        site.sqrMagnitude > 0f && Vector3.Dot(satellite - site, site) >= 0f;

    private static bool Predict(WorldObject_Satellite __instance, ref Vector3 __result)
    {
        if (__instance is not OrbitalSatellite { Stationary: true } probe) return true;
        __result = probe.DrawPos;
        return false;
    }

    // A stationary satellite has no approach direction. Keep the horizon
    // check, leaving faction, inventory and actual fire decisions to IRBM.
    private static bool Targetable(WorldObject __0, WorldObject_Satellite __1, ref bool __result)
    {
        if (__1 is not OrbitalSatellite { Stationary: true } probe) return true;
        var layer = probe.Tile.Layer;
        __result = __0 != null && __0.Tile.Valid && __0.Tile.Layer == layer
            && AboveHorizon(__0.DrawPos - layer.Origin, probe.DrawPos - layer.Origin);
        return false;
    }
}
