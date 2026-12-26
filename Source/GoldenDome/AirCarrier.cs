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

    private sealed class HangarSlot : IExposable
    {
        public HangarSlot() { }
        internal string Model;
        internal int Aboard, Building, Due;
        public void ExposeData()
        {
            Scribe_Values.Look(ref Model, "model");
            Scribe_Values.Look(ref Aboard, "aboard");
            Scribe_Values.Look(ref Building, "building");
            Scribe_Values.Look(ref Due, "due");
        }
    }

    private List<HangarSlot> hangar = new();
    private int nextCompletion = int.MaxValue;
    // Only the deployed wing owns this ID. Browsing or assembling another model must never redirect a return.
    private string modelId;
    private HangarSlot Slot(string id)
    {
        foreach (var slot in hangar)
            if (slot.Model == id) return slot;
        return null;
    }

    private HangarSlot EnsureSlot(string id)
    {
        var slot = Slot(id);
        if (slot == null) hangar.Add(slot = new HangarSlot { Model = id });
        return slot;
    }

    private bool Deployed(Def model) => model.defName == modelId && Away;
    private int Missing(Def model)
    {
        var slot = Slot(model.defName);
        if (Deployed(model) || slot is { Building: > 0 }) return 0;
        return Math.Max(0, CarrierBridge.Capacity(model) - (slot?.Aboard ?? 0));
    }

    private void SaveHangar()
    {
        Scribe_Values.Look(ref modelId, "gdAirModel");
        Scribe_Collections.Look(ref hangar, "gdHangar", LookMode.Deep);
        if (Scribe.mode != LoadSaveMode.LoadingVars) return;
        if (hangar == null)
        {
            hangar = new();
            int aboard = 0, building = 0, due = 0;
            Scribe_Values.Look(ref aboard, "gdAboard");
            Scribe_Values.Look(ref building, "gdAirBuilding");
            Scribe_Values.Look(ref due, "gdAirDue");
            if (!string.IsNullOrEmpty(modelId) && (aboard > 0 || building > 0))
                hangar.Add(new HangarSlot { Model = modelId, Aboard = aboard, Building = building, Due = due });
        }
        hangar.RemoveAll(slot => string.IsNullOrEmpty(slot?.Model));
        nextCompletion = int.MaxValue;
        foreach (var slot in hangar)
            if (slot.Building > 0) nextCompletion = Math.Min(nextCompletion, slot.Due);
    }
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
        SaveHangar();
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
        if (nextCompletion == int.MaxValue || Destroyed || Find.TickManager.TicksGame < nextCompletion) return;
        CompleteOrders(Find.TickManager.TicksGame);
    }

    private void CompleteOrders(int now)
    {
        nextCompletion = int.MaxValue;
        foreach (var slot in hangar)
        {
            if (slot.Building <= 0) continue;
            if (now < slot.Due) { nextCompletion = Math.Min(nextCompletion, slot.Due); continue; }
            slot.Aboard += slot.Building;
            slot.Building = slot.Due = 0;
            if (Owned) Messages.Message("GD_AirBuilt".Translate(Label,
                CarrierBridge.Model(slot.Model)?.label ?? slot.Model, slot.Aboard), this, MessageTypeDefOf.PositiveEvent, false);
        }
    }

    public override string GetInspectString()
    {
        string state = !CarrierBridge.Ready ? "GD_NoAirMod".Translate().ToString() : HangarSummary();
        return "GD_Hull".Translate(hull) + " · " + SyncStatus() + "\n" + state;
    }

    private string HangarSummary()
    {
        int types = 0, total = 0, orders = 0;
        foreach (var slot in hangar)
        {
            if (slot.Aboard > 0) { types++; total += slot.Aboard; }
            if (slot.Building > 0) orders++;
        }
        string summary = types + orders == 0 ? "GD_HangarEmpty".Translate().ToString()
            : "GD_Aboard".Translate(types, total, orders).ToString();
        if (!Away) return summary;
        var model = CarrierBridge.Model(modelId);
        return summary + "\n" + (battleGroup != null
            ? "GD_InBattle".Translate(model?.label ?? modelId, CarrierBridge.Survivors(battleGroup))
            : "GD_Away".Translate(model?.label ?? wing.Label, AirContacts.Size(wing)));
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
            else if (hangar.Any(slot => slot.Aboard > 0 && slot.Building == 0))
                yield return Button("GD_LaunchWing", ChooseLaunch, Moving || !HasSyncOrbit ? "GD_NeedAnchor" : null);
        }
        yield return StatusCommand();
        yield return Button("GD_RetireStation", () => Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation(
            "GD_ConfirmStation".Translate(Label), () => { if (Owned && !Away) Destroy(); }, destructive: true)),
            TransferBlock);
    }

    private void Build(Map map, Def model, int count)
    {
        if (!Owned || count <= 0 || !CarrierBridge.Models().Contains(model) || count != Missing(model)) return;
        if (!OrbitalSupply.Pay(map, CarrierBridge.Bill(model, count), () =>
            StartOrder(model, count, Find.TickManager.TicksGame)))
            Messages.Message("GD_AirInsufficient".Translate(), MessageTypeDefOf.RejectInput, false);
    }

    private bool StartOrder(Def model, int count, int now)
    {
        if (count <= 0 || count != Missing(model)) return false;
        var slot = EnsureSlot(model.defName);
        slot.Due = now + Math.Max(1, CarrierBridge.Ticks(model));
        slot.Building = count;
        nextCompletion = Math.Min(nextCompletion, slot.Due);
        return true;
    }

    private void ChooseLaunch()
    {
        var models = CarrierBridge.Models().Where(m => Slot(m.defName) is { Aboard: > 0, Building: 0 }).ToList();
        if (models.Count == 1) Launch(models[0]);
        else if (models.Count > 1)
            Find.WindowStack.Add(new FloatMenu(models.Select(m => new FloatMenuOption(
                $"{m.LabelCap} ×{Slot(m.defName).Aboard}", () => Launch(m))).ToList()));
    }

    private void Launch(Def model)
    {
        if (!Owned || Away || Moving || !HasSyncOrbit ||
            Slot(model.defName) is not { Aboard: > 0, Building: 0 } slot) return;
        try
        {
            var flight = CarrierBridge.Create(model, slot.Aboard, this);
            if (flight == null) throw new InvalidOperationException("Missing LDR aircraft definition or component");
            battleGroup = null;
            modelId = slot.Model;
            wing = flight;
            try { Find.WorldObjects.Add(flight); }
            finally
            {
                if (flight.Spawned) slot.Aboard = 0;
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
        if (!Owns(flight) || !flight.Spawned || battleGroup != null || string.IsNullOrEmpty(modelId)) return -1;
        int survivors = AirContacts.Size(flight);
        Find.WorldObjects.Remove(flight);
        wing = null;
        EnsureSlot(modelId).Aboard = survivors;
        modelId = null;
        return survivors;
    }
}
