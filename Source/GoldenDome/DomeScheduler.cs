using System.Collections.Generic;
using IRBM;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace GoldenDome;

public sealed partial class InterceptorIndex
{
    private readonly List<CombatGroup> groups = new();
    private readonly List<CombatGroup> active = new();
    private readonly List<MapParent> sites = new();
    private readonly List<WorldObject_Missile> missiles = new();
    private readonly Dictionary<int, WorldObject> targets = new();
    private readonly Dictionary<int, Track> detected = new();
    private readonly List<Track> ordered = new();

    internal void RegisterGroup(CombatGroup group)
    {
        if (!groups.Contains(group)) groups.Add(group);
    }

    internal void RemoveGroup(CombatGroup group) => groups.Remove(group);

    public override void WorldComponentTick()
    {
        base.WorldComponentTick();
        int now = Find.TickManager.TicksGame;
        if (now % 600 == 0) PruneOrigins();
        if (groups.Count == 0 || now % FireControl.Interval != 0) return;
        var player = Faction.OfPlayer;
        if (player == null) return;
        active.Clear();
        foreach (var group in groups)
        {
            bool valid = !group.Destroyed && world.worldObjects.Contains(group) &&
                group.Faction == player && group.Tile.Valid;
            if (valid) group.UpdateMagazine(now);
            if (!valid)
            {
                group.Control.Cancel();
                continue;
            }
            group.Control.Sync(DomeMod.Balanced, now);
            if (group.Control.NeedsScan(group.Members, now)) active.Add(group);
        }
        if (active.Count == 0) return;

        try
        {
            Scan(player, now);
        }
        finally
        {
            // A failed optional callback must not leave stale IDs in the next scan.
            active.Clear();
            sites.Clear();
            missiles.Clear();
            targets.Clear();
            detected.Clear();
            ordered.Clear();
        }
    }

    private void Scan(Faction player, int now)
    {
        bool general = active.Exists(group => group.Control.Mode != FireMode.Standby);
        Collect(player, general, general && active.Exists(group => group.Control.Escort),
            general && AirContacts.CanEngage && active.Exists(group => group.Control.EngageAircraft));
        if (ordered.Count > 0) CountGroundAssignments(player);
        foreach (var group in active)
            group.Control.Refresh(detected, group.Tile.Layer.LayerID, group.Members, now,
                track => group.InRange(targets[track.Id]), deferFire: true);
        if (ordered.Count > 0)
        {
            ordered.Sort(Track.Priority);
            if (ordered[0].Nuclear || ordered.Exists(t => t.Defends != null))
                foreach (var group in active)
                    group.Control.Prioritize(ordered, detected, group.Tile.Layer.LayerID, group.Members, now,
                        track => group.InRange(targets[track.Id]));
            foreach (var group in active)
                group.Control.FireLocked(detected, group.Members, now,
                    track => group.AutomaticShot(targets[track.Id], track));
            foreach (var group in active)
                group.Control.Assign(ordered, group.Tile.Layer.LayerID, group.Members, now,
                    track => group.InRange(targets[track.Id]));
            Resolve(player);
        }
    }

    private void Collect(Faction player, bool general, bool escort, bool airDefense)
    {
        if (general) foreach (var map in Find.Maps)
            if (map.IsPlayerHome && map.Parent is { Destroyed: false } home && home.Faction != player && home.Tile.Valid)
                sites.Add(home);
        foreach (var obj in world.worldObjects.AllWorldObjects)
        {
            if (obj.Destroyed || !obj.Tile.Valid) continue;
            if (general && obj is MapParent site && site.Faction == player)
                sites.Add(site);
            if (obj is WorldObject_Missile missile && (general || missile.isAntiAir)) missiles.Add(missile);
            else if (airDefense && AirContacts.HostileFlight(obj, player))
            {
                var flight = new Track(obj.ID, obj.Tile.Layer.LayerID, true, false, false, 0f) { Aircraft = true };
                targets.Add(obj.ID, obj);
                detected.Add(obj.ID, flight);
                ordered.Add(flight);
            }
        }
        foreach (var missile in missiles)
        {
            if (missile.Faction == player) continue;
            var defending = DirectThreat(missile, player);
            bool seen = general && RadarUtility.IsMissileDetected(missile, out _);
            if (!seen && defending == null) continue;
            var track = new Track(missile.ID, missile.Tile.Layer.LayerID,
                missile.Faction?.HostileTo(player) == true, ThreatensSite(missile, player),
                false, missile.MissileComp?.progress ?? 0f);
            track.Defends = defending;
            track.SensorHidden = !seen;
            track.Nuclear = NuclearPayload.IsNuclear(missile.MissileComp?.warheadDef);
            if (escort && missile.isAntiAir)
                track.ThreatensAircraft = AirContacts.ThreatensPlayer(missile, player);
            targets.Add(track.Id, missile);
            detected.Add(track.Id, track);
            ordered.Add(track);
        }
    }

    internal static FireControl DirectThreat(WorldObject_Missile missile, Faction player)
    {
        if (missile.Faction == player || TrackedSatellite(missile) is not CombatGroup group ||
            group.Faction != player) return null;
        return group.Control;
    }

    private static WorldObject_Satellite TrackedSatellite(WorldObject_Missile missile) =>
        missile.isAntiAir && missile.targetMissile == null && missile.targetSatellite is { Destroyed: false } sat &&
        AirContacts.StillTracking(missile, sat) ? sat : null;

    internal static WorldObject ReservedTarget(WorldObject_Missile interceptor)
    {
        if (!interceptor.isAntiAir) return null;
        if (interceptor.targetMissile is { } target)
            return !target.Destroyed && AirContacts.StillTracking(interceptor, target) ? target : null;
        return AirContacts.CanEscort ? AirContacts.TrackedAircraft(interceptor) : null;
    }

    private bool ThreatensSite(WorldObject_Missile missile, Faction player)
    {
        if (missile.isAntiAir)
            return TrackedSatellite(missile) is { Spawned: true } sat && sat.Faction == player;

        var destination = missile.destinationTile;
        if (missile.targetMapParent != null && sites.Contains(missile.targetMapParent)) return true;
        if (!destination.Valid) return false;
        // Match IRBM's strategic footprint, restricted to player facilities.
        float radius = 0f;
        var payloads = missile.MissileComp?.warheadDef?.payloadComps;
        if (payloads != null)
            foreach (var payload in payloads)
                if (payload is WorldObjectCompProperties_StrategicPayload strategic)
                    radius = Mathf.Max(radius, strategic.tileRadius * 0.5f * destination.Layer.AverageTileSize);
        var endpoint = missile.targetMapParent is { Destroyed: false } parent ? parent.DrawPos :
            Find.WorldGrid.GetTileCenter(destination);
        foreach (var site in sites)
        {
            if (site.Tile.Layer != destination.Layer) continue;
            if (site.Tile == destination || (radius > 0f && (site.DrawPos - endpoint).sqrMagnitude <= radius * radius))
                return true;
        }
        return false;
    }

    private void Reserve(WorldObject target)
    {
        if (target != null && detected.TryGetValue(target.ID, out var track)) track.Committed++;
    }

    private void CountGroundAssignments(Faction player)
    {
        foreach (var missile in missiles)
            if (missile.Faction == player && missile.isAntiAir) Reserve(ReservedTarget(missile));
        foreach (var shot in shots)
            if (!shot.Destroyed && shot.Faction == player && world.worldObjects.Contains(shot)) Reserve(shot.Aim);
        foreach (var map in Find.Maps)
            foreach (var building in map.listerBuildings.allBuildingsColonist)
                if (building is Building_MissileSilo silo)
                {
                    foreach (var launch in silo.activeLaunches) Reserve(launch.targetMissile);
                    foreach (var cover in silo.siloCovers)
                        if (cover.targetOpen) Reserve(cover.intendedTarget);
                }
    }

    // Both members of a simultaneous salvo spend their charge. Destroy a target at most once.
    private void Resolve(Faction player)
    {
        int hit = 0, missed = 0;
        foreach (var track in ordered)
        {
            if (track.Lasers == 0) continue;
            var missile = targets[track.Id];
            if (missile.Destroyed || missile.Faction == player || !world.worldObjects.Contains(missile)) continue;
            if (track.Aircraft)
            {
                for (int i = 0; i < track.Lasers && !missile.Destroyed; i++)
                    if (FireControl.Hit(Rand.Value)) AirContacts.HitFlight(missile);
                continue;
            }
            bool success = false;
            for (int i = 0; i < track.Lasers; i++) success |= FireControl.Hit(Rand.Value);
            if (success)
            {
                missile.Destroy();
                hit++;
            }
            else missed++;
        }
        if (hit + missed > 0)
            Messages.Message("GD_ScanResult".Translate(hit, missed),
                missed > 0 ? MessageTypeDefOf.NeutralEvent : MessageTypeDefOf.PositiveEvent, false);
    }
}
