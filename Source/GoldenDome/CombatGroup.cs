using System;
using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace GoldenDome;

public sealed partial class CombatGroup : RepairableSatellite
{
    internal override bool UsesSyncOrbit => true;
    private int remaining = GroupIntegrity.Capacity;

    public override string Label => $"{base.Label} #{ID:D2}";

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_Values.Look(ref remaining, "gdRemainingMembers", GroupIntegrity.Capacity, true);
        SaveDefense();
        Scribe_Deep.Look(ref magazine, "gdOrbitalMagazine");
        magazine ??= new OrbitalMagazine();
        if (Scribe.mode == LoadSaveMode.PostLoadInit)
        {
            remaining = Math.Clamp(remaining, 1, GroupIntegrity.Capacity);
            magazine.Resize(remaining, null);
        }
    }

    internal override string PayloadId => "GD_Warhead_CombatGroup";
    internal override int Integrity => remaining;
    internal override int IntegrityLimit => GroupIntegrity.Capacity;
    internal override string StatusReport() => Status() + "\n" + StrikeStatus() + "\n" + MagazineStatus()
        + ChannelDetails() + "\n\n" + "GD_Details".Translate(Faction.Name);

    protected override void RestoreIntegrity(int level)
    {
        // Existing slots retain their ammunition, reload deadlines and firing delays.
        magazine.Resize(level, null);
        remaining = level;
    }

    private string Status()
    {
        string state = remaining <= 3 ? "GD_Damaged" : remaining < GroupIntegrity.Capacity ? "GD_Reduced" : "GD_Full";
        string status = "GD_Status".Translate(state.Translate().ToString(), remaining, GroupIntegrity.Capacity,
            (int)Math.Round(100.0 * remaining / GroupIntegrity.Capacity));
        status += "\n" + SyncStatus();
        if (!DamagePatches.Ready) status += "\n" + "GD_Incompatible".Translate();
        return Faction == Faction.OfPlayer ? status + DefenseStatus() : status;
    }

    public override string GetInspectString()
    {
        string original = base.GetInspectString();
        return (string.IsNullOrWhiteSpace(original) ? "" : original.TrimEnd() + "\n") + Status();
    }

    public override IEnumerable<Gizmo> GetGizmos()
    {
        // Base satellite gizmos include an unconfirmed self-destruct action.
        if (Faction != Faction.OfPlayer || Destroyed) yield break;
        yield return DefenseCommand(true);
        yield return DefenseCommand(false);
        if (AirContacts.CanEscort) yield return EscortCommand();
        if (AirContacts.CanEngage) yield return EngageAircraftCommand();
        yield return WeaponSwitch();
        if (Control.Mode == FireMode.Standby) yield return ManualCommand(false);
        yield return ManualCommand(true);
        yield return GroundStrikeCommand();
        yield return StrikeModeCommand();
        yield return MagazineCommand(false);
        yield return MagazineCommand(true);
        if (HasSyncOrbit) yield return TransferCommand();
        yield return StatusCommand();
        yield return new Command_Action
        {
            defaultLabel = "GD_Retire".Translate(),
            defaultDesc = "GD_RetireDesc".Translate(),
            icon = ContentFinder<Texture2D>.Get("UI/Designators/Deconstruct"),
            action = () => Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation(
                "GD_Confirm".Translate(Label, remaining), () =>
                {
                    if (!Destroyed && Spawned && Faction == Faction.OfPlayer) Destroy();
                }, destructive: true))
        };
        if (Prefs.DevMode && DamagePatches.Ready)
            yield return new Command_Action
            {
                defaultLabel = "GD_TestHit".Translate(),
                defaultDesc = "GD_TestHint".Translate(),
                icon = ContentFinder<Texture2D>.Get("UI/Icons/GD_CombatGroup"),
                action = () =>
                {
                    if (Destroyed || !Spawned || !Prefs.DevMode) return;
                    if (!AbsorbHit())
                    {
                        Messages.Message("GD_TestLost".Translate(Label), MessageTypeDefOf.NegativeEvent);
                        Destroy();
                    }
                }
            };
    }

    // True skips the upstream loss notice and target destruction only.
    internal bool AbsorbHit()
    {
        if (Destroyed || remaining <= 0) return true;
        var result = GroupIntegrity.ApplyHit(ref remaining);
        Control.Trim(remaining);
        if (result == HitResult.Depleted) return false;
        var lost = magazine.Resize(remaining, count => Rand.Range(0, count));
        if (lost != null && Faction == Faction.OfPlayer)
            Messages.Message("GD_TubeLost".Translate(Label, lost.bodyDef.LabelCap, lost.warheadDef.LabelCap),
                this, MessageTypeDefOf.NegativeEvent);
        Messages.Message("GD_Hit".Translate(Label, remaining, GroupIntegrity.Capacity),
            this, Faction == Faction.OfPlayer ? MessageTypeDefOf.NegativeEvent : MessageTypeDefOf.NeutralEvent);
        return true;
    }
}
