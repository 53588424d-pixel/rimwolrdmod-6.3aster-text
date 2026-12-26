using System;
using System.Collections.Generic;
using IRBM;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace GoldenDome;

public sealed partial class CombatGroup
{
    private OrbitalMagazine magazine = new();
    private LaunchSession launchSession;

    internal void UpdateMagazine(int now)
    {
        if (magazine.Advance(now))
            Messages.Message("GD_MissileReady".Translate(Label, magazine.Loaded), this, MessageTypeDefOf.PositiveEvent);
    }

    internal static void CheckOrbitalTargeting()
    {
        if (IRBM_TargetingUtility.activeLauncher is LaunchSession session)
            IRBM_TargetingUtility.CheckTargetingCanceled(session);
    }

    private void SelectMissile(LoadedMissile missile)
    {
        if (!Owned || !magazine.InTube(missile) || !Tile.Valid) return;
        launchSession?.CancelTargeting();
        launchSession = new LaunchSession(this, missile);
        launchSession.Begin();
    }

    // A transient adapter for IRBM's own strategic and tactical targeting. No hidden building.
    private sealed class LaunchSession : IIRBMLauncher
    {
        private readonly CombatGroup group;
        private readonly LoadedMissile missile;
        private readonly LaunchSequenceEntry entry;
        internal LaunchSession(CombatGroup group, LoadedMissile missile)
        {
            this.group = group;
            this.missile = missile;
            entry = new LaunchSequenceEntry { bodyDef = missile.bodyDef, warheadDef = missile.warheadDef, count = 1 };
        }

        public int Tile => group.Tile.tileId;
        public Map Map => null;
        public Vector3 DrawPos => group.DrawPos;
        public bool IsTargeting { get; set; }
        public int TargetingIndex { get; set; }
        public List<LaunchTarget> QueuedTargets { get; } = new();
        public List<RangeRingCache> CachedRangeRings { get; } = new();
        public int LastRangeRingIndex { get; set; } = -1;
        public Vector3 LastRangeRingSourcePos { get; set; }
        public LaunchSequenceEntry GetCurrentSequenceEntry() => entry;
        public int GetTotalMissileCount() => 1;
        public int GetSequenceIndexFromTargetingIndex(int index) => 0;

        internal void Begin()
        {
            IsTargeting = true;
            if (entry.IsStrategic) IRBM_TargetingUtility.StartStrategicTargeting(this);
            else IRBM_TargetingUtility.StartTacticalWorldTargeting(this);
        }

        public void CancelTargeting()
        {
            IsTargeting = false;
            if (IRBM_TargetingUtility.activeLauncher == this) IRBM_TargetingUtility.activeLauncher = null;
            if (group.launchSession == this) group.launchSession = null;
        }

        public void TargetNext() => FinishTargeting();

        public void FinishTargeting()
        {
            if (!IsTargeting) return;
            CancelTargeting();
            if (QueuedTargets.Count != 1) return;
            var target = QueuedTargets[0];
            if (!Valid(target))
            {
                Reject();
                return;
            }
            string location = entry.IsStrategic ? target.tile.tileId.ToString()
                : $"{target.targetMapParent.Label} ({target.cell.x}, {target.cell.z})";
            Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation(
                "GD_LaunchConfirm".Translate(group.Label, entry.Label, location), () => Launch(target), destructive: true));
        }

        private bool Valid(LaunchTarget target)
        {
            if (!group.Owned || !group.Tile.Valid || !group.magazine.InTube(missile) ||
                !target.IsValid || target.tile.Layer != group.Tile.Layer || !OrbitalSupply.GroundPayload(entry.warheadDef))
                return false;
            if (entry.IsStrategic)
                return IRBM_TargetingUtility.IsTargetInRange(this, new GlobalTargetInfo(target.tile), entry);
            var parent = target.targetMapParent;
            return parent != null && !parent.Destroyed && parent.HasMap && parent.Tile == target.tile &&
                LoadedMap(parent.Map) && target.cell.InBounds(parent.Map) &&
                IRBM_TargetingUtility.IsTargetInRange(this, new GlobalTargetInfo(target.cell, parent.Map), entry);
        }

        private static void Reject() =>
            Messages.Message("GD_LaunchInvalid".Translate(), MessageTypeDefOf.RejectInput);

        private void Launch(LaunchTarget target)
        {
            if (!Valid(target)) { Reject(); return; }
            WorldObject_Missile flight = null;
            try
            {
                flight = WorldObjectMaker.MakeWorldObject(entry.bodyDef.worldObjectDef) as WorldObject_Missile;
                if (flight?.MissileComp == null) { Reject(); return; }
                flight.Tile = group.Tile;
                flight.sourceTileID = Tile;
                flight.cachedStartVec = DrawPos;
                flight.destinationTile = target.tile;
                flight.targetCell = target.cell;
                flight.targetMapParent = target.targetMapParent;
                flight.targetPawn = target.targetPawn;
                flight.targetVec = target.targetVec;
                flight.SetFaction(group.Faction);
                flight.customLabel = $"{entry.bodyDef.label} ({entry.warheadDef.label})";
                flight.MissileComp.bodyDef = entry.bodyDef;
                flight.MissileComp.warheadDef = entry.warheadDef;
                Find.WorldObjects.Add(flight);
            }
            catch (Exception ex)
            {
                if (flight != null && flight.Spawned && !flight.Destroyed) flight.Destroy();
                Log.WarningOnce("[GoldenDome] Orbital launch failed. " + ex, 7130070);
                Reject();
                return;
            }
            group.magazine.Ready.Remove(missile);
            Find.World.GetComponent<InterceptorIndex>().RememberOrigin(flight);
            Messages.Message("GD_OrbitalMissileLaunched".Translate(group.Label, flight.customLabel), flight, MessageTypeDefOf.NeutralEvent);
        }
    }
}

// IRBM reconstructs an unsaved cachedStartVec from the silo tile. Preserve the actual orbital position.
public sealed partial class InterceptorIndex
{
    private List<OrbitalOrigin> origins = new();

    public override void WorldComponentUpdate()
    {
        base.WorldComponentUpdate();
        // Handle right-click while paused, without scanning any groups.
        CombatGroup.CheckOrbitalTargeting();
    }

    internal void RememberOrigin(WorldObject_Missile missile) =>
        origins.Add(new OrbitalOrigin { Missile = missile, Position = missile.cachedStartVec });

    private void PruneOrigins()
    {
        if (origins.Count != 0)
            origins.RemoveAll(o => o?.Missile == null || o.Missile.Destroyed || !o.Missile.Spawned);
    }

    public override void ExposeData()
    {
        base.ExposeData();
        if (Scribe.mode == LoadSaveMode.Saving) PruneOrigins();
        Scribe_Collections.Look(ref origins, "gdOrbitalOrigins", LookMode.Deep);
        origins ??= new();
    }

    private void RestoreOrigins()
    {
        PruneOrigins();
        foreach (var origin in origins)
        {
            origin.Missile.cachedStartVec = origin.Position;
            origin.Missile.cachedSphericalDistance = -1f;
        }
    }
}

internal sealed class OrbitalOrigin : IExposable
{
    public OrbitalOrigin() { }
    internal WorldObject_Missile Missile;
    internal Vector3 Position;
    public void ExposeData()
    {
        Scribe_References.Look(ref Missile, "missile");
        Scribe_Values.Look(ref Position, "position");
    }
}
