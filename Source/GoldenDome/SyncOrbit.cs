using System;
using HarmonyLib;
using IRBM;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace GoldenDome;

// Keep the concrete save types, sharing only the orbital mechanics.
public abstract class DomeSatellite : WorldObject_Satellite
{
    internal abstract bool UsesSyncOrbit { get; }
    internal bool HasSyncOrbit => UsesSyncOrbit && SyncOrbit.Ready && Tile.Valid && Tile.Layer == Find.WorldGrid.Surface;
    private PlanetTile transferTarget = PlanetTile.Invalid;
    private int transferArrival, transferReadyAt;
    protected bool Moving => transferArrival > 0 && transferTarget.Valid;
    protected virtual string TransferBlock => null;
    private int DepartedAt => transferReadyAt - GenDate.TicksPerDay;

    public override void ExposeData()
    {
        base.ExposeData();
        if (!UsesSyncOrbit) return;
        Scribe_Values.Look(ref transferTarget, "gdTransferTarget", PlanetTile.Invalid);
        Scribe_Values.Look(ref transferArrival, "gdTransferArrival", 0);
        Scribe_Values.Look(ref transferReadyAt, "gdTransferReadyAt", 0);
        if (Scribe.mode == LoadSaveMode.PostLoadInit && (!Moving || transferArrival <= DepartedAt
            || transferArrival > transferReadyAt || !SurfaceTile(transferTarget)))
            ClearFlight();
    }

    private void ClearFlight()
    {
        transferTarget = PlanetTile.Invalid;
        transferArrival = 0;
    }

    // The saved Tile is the departure point until arrival. Display and IRBM
    // targeting sample the same arc without changing the world index each tick.
    public override Vector3 DrawPos => HasSyncOrbit ? SyncPosition(0f) : base.DrawPos;

    internal Vector3 SyncPosition(float ahead)
    {
        var grid = Find.WorldGrid;
        var start = SyncOrbit.Position(grid.GetTileCenter(Tile));
        if (!Moving) return Tile.Layer.Origin + start;
        var end = SyncOrbit.Position(grid.GetTileCenter(transferTarget));
        float elapsed = (Find.TickManager.TicksGame - DepartedAt) + ahead;
        return Tile.Layer.Origin + SyncOrbit.Arc(start, end, elapsed / (transferArrival - DepartedAt));
    }

    protected override void Tick()
    {
        base.Tick();
        if (Moving && !Destroyed && FinishTransfer(Find.TickManager.TicksGame) && Faction == Faction.OfPlayer)
            Messages.Message("GD_SyncMoved".Translate(Label, Tile.tileId), this, MessageTypeDefOf.PositiveEvent, false);
    }

    private bool FinishTransfer(int now)
    {
        if (!Moving || now < transferArrival || !HasSyncOrbit) return false;
        Tile = transferTarget;
        ClearFlight();
        return true;
    }

    protected string SyncStatus()
    {
        if (!HasSyncOrbit) return "GD_SyncFallback".Translate();
        int now = Find.TickManager.TicksGame;
        var status = Moving
            ? "GD_SyncMoving".Translate(Tile.tileId, transferTarget.tileId, Math.Max(0, transferArrival - now).ToStringTicksToPeriod())
            : "GD_SyncStatus".Translate(Tile.tileId, SyncOrbit.Height);
        return status.ToString() + "\n" + "GD_SyncCooldown".Translate(TransferState(now));
    }

    private string TransferState(int now) => now >= transferReadyAt ? "GD_Ready".Translate()
        : "GD_Reloading".Translate((transferReadyAt - now).ToStringTicksToPeriod());

    protected Command_Action TransferCommand()
    {
        var command = new Command_Action
        {
            groupable = false,
            defaultLabel = "GD_SyncAnchor".Translate(),
            defaultDesc = "GD_SyncAnchorDesc".Translate(),
            icon = ContentFinder<Texture2D>.Get(def.texture),
            action = () => Find.WorldTargeter.BeginTargeting(SelectDestination, canTargetTiles: true,
                extraLabelGetter: Preview, showCancelButton: true)
        };
        int now = Find.TickManager.TicksGame;
        if (TransferBlock is string reason) command.Disable(reason.Translate());
        else if (Moving || now < transferReadyAt) command.Disable(TransferState(now));
        return command;
    }

    private static bool SurfaceTile(PlanetTile tile) => tile.Valid && tile.Layer == Find.WorldGrid.Surface
        && Find.WorldGrid.InBounds(tile);

    private int FlightTime(PlanetTile target) => SyncOrbit.Duration(Find.WorldGrid.GetTileCenter(Tile),
        Find.WorldGrid.GetTileCenter(target));

    private TaggedString Preview(GlobalTargetInfo target)
    {
        if (!target.IsValid || !SurfaceTile(target.Tile)) return "GD_SyncChoose".Translate();
        if (target.Tile == Tile) return "GD_SyncSame".Translate();
        return "GD_SyncPreview".Translate(target.Tile.tileId, FlightTime(target.Tile).ToStringTicksToPeriod());
    }

    private bool SelectDestination(GlobalTargetInfo target)
    {
        if (Destroyed || !Spawned || Faction != Faction.OfPlayer || !HasSyncOrbit || TransferBlock != null) return true;
        int now = Find.TickManager.TicksGame;
        if (Moving || now < transferReadyAt) return true;
        if (!target.IsValid || !BeginTransfer(target.Tile, now))
        {
            Messages.Message(Preview(target), MessageTypeDefOf.RejectInput, false);
            return false;
        }
        return true;
    }

    private bool BeginTransfer(PlanetTile target, int now)
    {
        if (Moving || now < transferReadyAt || TransferBlock != null || !SurfaceTile(target) || target == Tile) return false;
        transferArrival = now + FlightTime(target);
        transferTarget = target;
        transferReadyAt = now + GenDate.TicksPerDay;
        return true;
    }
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
            Log.WarningOnce("[GoldenDome] Fixed orbit unavailable. Using IRBM orbits. " + error, 7130087);
        }
        if (!Ready) return;
        try
        {
            var add = AccessTools.DeclaredMethod(typeof(WorldObjectsHolder), "Add", new[] { typeof(WorldObject) });
            new Harmony("goldendome.irbm.patch").Patch(add, prefix: new HarmonyMethod(typeof(SyncOrbit), nameof(ProjectLaunch)));
        }
        catch (Exception error)
        {
            Log.WarningOnce("[GoldenDome] Orbit-layer launch projection unavailable. " + error, 7130088);
        }
    }

    // IRBM already supplies the actual launch map tile, including after landing
    // a gravship. Only project orbit-layer launches, before Add caches the layer.
    private static void ProjectLaunch(WorldObject __0)
    {
        if (__0 is not DomeSatellite { UsesSyncOrbit: true } satellite || !satellite.Tile.Valid
            || satellite.Tile.Layer is not OrbitLayer) return;
        try
        {
            var query = new FastTileFinder.TileQueryParams(satellite.Tile, reachable: false, checkBiome: false, validSettlement: false);
            if (Find.WorldGrid.Surface.FastTileFinder.Closest(query, out var tile)) satellite.Tile = tile;
        }
        catch (Exception error)
        {
            Log.WarningOnce("[GoldenDome] Cannot resolve orbit-layer launch location. " + error, 7130089);
        }
    }

    internal static Vector3 Position(Vector3 center) => center + center.normalized * Height;
    internal static int Duration(Vector3 from, Vector3 to)
    {
        float angle = MathF.Acos(Math.Clamp(Vector3.Dot(from.normalized, to.normalized), -1f, 1f));
        return Math.Max(120, (int)MathF.Round(GenDate.TicksPerHour * angle / MathF.PI));
    }

    internal static Vector3 Arc(Vector3 start, Vector3 end, float progress)
    {
        if (progress <= 0f) return start;
        if (progress >= 1f) return end;
        var u = start.normalized;
        var v = end.normalized;
        var normal = Vector3.Cross(u, v);
        float dot = Vector3.Dot(u, v);
        float angle = MathF.Atan2(normal.magnitude, dot) * progress;
        // Opposite tiles have no unique shortest arc. Pick a stable plane.
        if (normal.sqrMagnitude < 1e-10f)
            normal = Vector3.Cross(u, MathF.Abs(u.y) < 0.9f ? Vector3.up : Vector3.right);
        var tangent = Vector3.Cross(normal.normalized, u);
        float radius = start.magnitude + (end.magnitude - start.magnitude) * progress;
        return (u * MathF.Cos(angle) + tangent * MathF.Sin(angle)) * radius;
    }
    internal static bool AboveHorizon(Vector3 site, Vector3 satellite) =>
        site.sqrMagnitude > 0f && Vector3.Dot(satellite - site, site) >= 0f;

    private static bool Predict(WorldObject_Satellite __instance, float __0, ref Vector3 __result)
    {
        if (__instance is not DomeSatellite { HasSyncOrbit: true } satellite) return true;
        __result = satellite.SyncPosition(__0);
        return false;
    }

    // A synchronous satellite has no regular approach direction. Keep the horizon
    // check, leaving faction, inventory and actual fire decisions to IRBM.
    private static bool Targetable(WorldObject __0, WorldObject_Satellite __1, ref bool __result)
    {
        if (__1 is not DomeSatellite { HasSyncOrbit: true } satellite) return true;
        var layer = satellite.Tile.Layer;
        __result = __0 != null && __0.Tile.Valid && __0.Tile.Layer == layer
            && AboveHorizon(__0.DrawPos - layer.Origin, satellite.DrawPos - layer.Origin);
        return false;
    }
}
