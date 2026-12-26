using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace GoldenDome;

public sealed partial class AirCarrier : RepairableSatellite
{
    internal override bool UsesSyncOrbit => true;
    public override string Label => $"{base.Label} #{ID:D2}";
    private const int HullCapacity = 3;
    private int hull = HullCapacity;
    internal override string PayloadId => "GD_Warhead_AirCarrier";
    internal override int Integrity => hull;
    internal override int IntegrityLimit => HullCapacity;
    internal override string StatusReport() => GetInspectString();
    protected override void RestoreIntegrity(int level) => hull = level;

    internal bool AbsorbHit()
    {
        if (Destroyed || hull <= 0) return true;
        if (GroupIntegrity.ApplyHit(ref hull) == HitResult.Depleted) return false;
        Messages.Message(Label + " · " + "GD_Hull".Translate(hull), this, MessageTypeDefOf.NegativeEvent);
        return true;
    }

    private string modelId;
    private int aboard, building, due;
    private WorldObject wing;
    private object battleGroup;
    private int battleIndex = -1;
    private bool Away => wing is { Destroyed: false, Spawned: true };
    private bool Owned => !Destroyed && Spawned && Faction == Faction.OfPlayer;
    protected override string TransferBlock => Away ? "GD_RecallFirst" : null;
    internal bool Owns(WorldObject flight) => !Destroyed && flight != null && wing == flight && flight.Faction == Faction;

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_Values.Look(ref hull, "gdHull", HullCapacity);
        if (Scribe.mode == LoadSaveMode.PostLoadInit) hull = Math.Clamp(hull, 1, HullCapacity);
        if (Scribe.mode == LoadSaveMode.Saving)
        {
            if (!Away) { wing = null; battleGroup = null; }
            battleIndex = -1;
            if (battleGroup != null && CarrierBridge.Side(wing, Faction) is { } side)
            {
                int living = 0;
                foreach (var group in side)
                {
                    if (CarrierBridge.Survivors(group) <= 0) continue;
                    if (group == battleGroup) { battleIndex = living; break; }
                    living++;
                }
            }
        }
        Scribe_Values.Look(ref modelId, "gdAirModel");
        Scribe_Values.Look(ref aboard, "gdAboard", 0);
        Scribe_Values.Look(ref building, "gdAirBuilding", 0);
        Scribe_Values.Look(ref due, "gdAirDue", 0);
        Scribe_References.Look(ref wing, "gdWing");
        Scribe_Values.Look(ref battleIndex, "gdBattleGroup", -1);
        if (Scribe.mode == LoadSaveMode.PostLoadInit && wing != null && !AirContacts.IsFlight(wing))
        {
            var side = CarrierBridge.Side(wing, Faction);
            if (side != null && battleIndex >= 0 && battleIndex < side.Count) battleGroup = side[battleIndex];
            else wing = null;
        }
    }

    internal void EnterBattle(WorldObject battle)
    {
        var side = CarrierBridge.Side(battle, Faction);
        if (side == null || side.Count == 0) return;
        battleGroup = side[side.Count - 1];
        wing = battle;
    }

    internal bool Rebind(WorldObject battle, object group, WorldObject flight)
    {
        if (wing != battle || battleGroup == null || battleGroup != group || flight.Faction != Faction) return false;
        wing = flight;
        battleGroup = null;
        return true;
    }

    protected override void Tick()
    {
        base.Tick();
        if (building <= 0 || Destroyed || Find.TickManager.TicksGame < due) return;
        aboard += building;
        building = due = 0;
        if (Owned) Messages.Message("GD_AirBuilt".Translate(Label, aboard), this, MessageTypeDefOf.PositiveEvent, false);
    }

    public override string GetInspectString()
    {
        var model = CarrierBridge.Model(modelId);
        string state = !CarrierBridge.Ready ? "GD_NoAirMod".Translate().ToString()
            : Away && battleGroup != null ? "GD_InBattle".Translate(model?.label ?? modelId, CarrierBridge.Survivors(battleGroup)).ToString()
            : Away ? "GD_Away".Translate(model?.label ?? wing.Label, AirContacts.Size(wing)).ToString()
            : building > 0 ? "GD_AirBuilding".Translate(model?.label ?? modelId, building,
                Math.Max(0, due - Find.TickManager.TicksGame).ToStringTicksToPeriod()).ToString()
            : aboard > 0 ? "GD_Aboard".Translate(model?.label ?? modelId, aboard).ToString()
            : "GD_HangarEmpty".Translate().ToString();
        return "GD_Hull".Translate(hull) + " · " + SyncStatus() + "\n" + state;
    }

    private Command_Action Button(string key, Action action, string block = null)
    {
        var button = new Command_Action
        {
            groupable = false, defaultLabel = key.Translate(), defaultDesc = (key + "Desc").Translate(),
            icon = ContentFinder<Texture2D>.Get(def.texture), action = action
        };
        if (block != null) button.Disable(block.Translate());
        return button;
    }

    public override IEnumerable<Gizmo> GetGizmos()
    {
        if (!Owned) yield break;
        if (HasSyncOrbit) yield return TransferCommand();
        if (CarrierBridge.Ready)
        {
            yield return Button("GD_Hangar", () => { if (Owned) Find.WindowStack.Add(new HangarWindow(this)); });
            if (Away)
            {
                yield return Button("GD_FocusWing", Focus);
                if (battleGroup == null)
                    yield return Button("GD_RecallWing", () => { if (Owned && Away && battleGroup == null) CarrierBridge.Recall(wing); });
            }
            else if (building == 0)
            {
                if (aboard > 0)
                    yield return Button("GD_LaunchWing", Launch, Moving || !HasSyncOrbit ? "GD_NeedAnchor" : null);
            }
        }
        yield return StatusCommand();
        yield return Button("GD_RetireStation", () => Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation(
            "GD_ConfirmStation".Translate(Label), () => { if (Owned && !Away) Destroy(); }, destructive: true)),
            TransferBlock);
    }

    private void Build(Map map, Def model, int count)
    {
        if (!Owned || Away || building != 0 || !CarrierBridge.Models().Contains(model) || aboard > 0 && modelId != model.defName ||
            count <= 0 || count + aboard != CarrierBridge.Capacity(model)) return;
        if (!OrbitalSupply.Pay(map, CarrierBridge.Bill(model, count), () =>
        {
            modelId = model.defName;
            building = count;
            due = Find.TickManager.TicksGame + Math.Max(1, CarrierBridge.Ticks(model));
            return true;
        })) Messages.Message("GD_AirInsufficient".Translate(), MessageTypeDefOf.RejectInput, false);
    }

    private void Launch()
    {
        if (!Owned || Away || building > 0 || aboard <= 0 || Moving || !HasSyncOrbit) return;
        var model = CarrierBridge.Model(modelId);
        try
        {
            var flight = model == null ? null : CarrierBridge.Create(model, aboard, this);
            if (flight == null) throw new InvalidOperationException("Missing LDR aircraft definition or component");
            battleGroup = null;
            wing = flight;
            try { Find.WorldObjects.Add(flight); }
            finally
            {
                if (flight.Spawned) aboard = 0;
                else wing = null;
            }
        }
        catch (Exception ex)
        {
            Log.WarningOnce("[GoldenDome] Carrier launch failed: " + ex, 7130092);
            Messages.Message("GD_NoAirMod".Translate(), MessageTypeDefOf.RejectInput, false);
            return;
        }
        Focus();
    }

    private void Focus()
    {
        if (!Owned || !Away) return;
        CameraJumper.TryShowWorld();
        CameraJumper.TrySelect(new GlobalTargetInfo(wing));
        Find.WorldCameraDriver.JumpTo(wing.DrawPos);
    }

    internal int Recover(WorldObject flight)
    {
        if (!Owns(flight) || !flight.Spawned || battleGroup != null) return -1;
        int survivors = AirContacts.Size(flight);
        Find.WorldObjects.Remove(flight);
        wing = null;
        aboard = survivors;
        return survivors;
    }
}
