using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace GoldenDome;

// Single satellites use native damage and base serialization.
// Only GD_WarningSat_Object contributes detection.
public sealed partial class OrbitalSatellite : DomeSatellite
{
    public override string Label => $"{base.Label} #{ID:D2}";
    internal bool IsWarning => def?.defName == "GD_WarningSat_Object";
    internal override bool UsesSyncOrbit => def?.defName is "GD_SyncShiyan33_Object" or "GD_SyncProbe_Object";

    public override void ExposeData()
    {
        base.ExposeData();
        if (IsShiyan) SaveWeapons();
    }

    private void SaveWeapons()
    {
        Scribe_Values.Look(ref missileSpent, "gdShiyanSpent", 0);
        Scribe_Values.Look(ref missileReadyAt, "gdMissileReadyAt", 0);
        Scribe_Values.Look(ref satelliteReadyAt, "gdSatelliteReadyAt", 0);
        if (Scribe.mode == LoadSaveMode.PostLoadInit)
            MissileRounds(Find.TickManager.TicksGame);
    }

    public override void PostAdd()
    {
        base.PostAdd();
        if (IsWarning) Find.World?.GetComponent<WarningNetwork>()?.Register(this);
    }

    public override void PostRemove()
    {
        if (IsWarning) Find.World?.GetComponent<WarningNetwork>()?.Unregister(this);
        base.PostRemove();
    }

    private string MissionStatus()
    {
        string orbit = UsesSyncOrbit ? "\n" + SyncStatus() : "";
        if (IsShiyan && Faction == Faction.OfPlayer) return orbit + WeaponStatus();
        if (!IsWarning || Faction != Faction.OfPlayer) return orbit;
        bool online = WarningPatch.Ready && Find.World?.GetComponent<WarningNetwork>()?.Online(Faction) == true;
        return "\n" + (online ? "GD_GlobalOnline" : "GD_GlobalOffline").Translate().ToString();
    }

    public override string GetInspectString()
    {
        string original = base.GetInspectString();
        return (string.IsNullOrWhiteSpace(original) ? "" : original.TrimEnd() + "\n")
            + "GD_SingleStatus".Translate().ToString() + MissionStatus();
    }

    public override IEnumerable<Gizmo> GetGizmos()
    {
        if (Faction != Faction.OfPlayer || Destroyed) yield break;
        if (HasSyncOrbit) yield return TransferCommand();
        if (IsShiyan)
        {
            yield return WeaponCommand(false);
            yield return WeaponCommand(true);
        }
        if (IsWarning && WarningPatch.Ready && Find.World?.GetComponent<WarningNetwork>() is { } network
            && network.Online(Faction))
        {
            yield return new Command_Action
            {
                defaultLabel = "GD_Tracks".Translate(),
                defaultDesc = "GD_TracksDesc".Translate(),
                icon = ContentFinder<Texture2D>.Get(def.texture),
                action = network.ShowTargets
            };
            yield return network.PathToggle(ContentFinder<Texture2D>.Get(def.texture));
        }
        yield return new Command_Action
        {
            defaultLabel = "GD_View".Translate(),
            defaultDesc = "GD_SingleViewDesc".Translate(),
            icon = ContentFinder<Texture2D>.Get(def.texture),
            action = () => Find.WindowStack.Add(new Dialog_MessageBox(
                "GD_SingleDetails".Translate(Faction.Name, def.description + MissionStatus()), title: Label))
        };
        yield return new Command_Action
        {
            defaultLabel = "GD_SingleRetire".Translate(),
            defaultDesc = "GD_SingleRetireDesc".Translate(),
            icon = ContentFinder<Texture2D>.Get("UI/Designators/Deconstruct"),
            action = () => Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation(
                "GD_SingleConfirm".Translate(Label), () =>
                {
                    if (!Destroyed && Spawned && Faction == Faction.OfPlayer) Destroy();
                }, destructive: true))
        };
    }
}
