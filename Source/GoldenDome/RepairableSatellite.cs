using System;
using System.Collections.Generic;
using System.Linq;
using IRBM;
using RimWorld;
using UnityEngine;
using Verse;

namespace GoldenDome;

public abstract class RepairableSatellite : DomeSatellite
{
    internal abstract string PayloadId { get; }
    internal abstract int Integrity { get; }
    internal abstract int IntegrityLimit { get; }
    internal abstract string StatusReport();
    protected abstract void RestoreIntegrity(int level);

    private bool Accessible => Spawned && !Destroyed && Faction == Faction.OfPlayer && Integrity > 0;

    protected Command_Action StatusCommand() => new()
    {
        groupable = false,
        defaultLabel = "GD_View".Translate(),
        defaultDesc = "GD_ViewDesc".Translate(),
        icon = ContentFinder<Texture2D>.Get(def.texture),
        action = () => { if (Accessible) Find.WindowStack.Add(new StatusWindow(this)); }
    };

    internal static Dictionary<ThingDef, int> RepairBill(MissileWarheadDef payload, int points, int maximum)
    {
        var bill = new Dictionary<ThingDef, int>();
        if (points < 1 || points >= maximum || payload?.costList == null) return bill;
        foreach (var entry in payload.costList)
        {
            if (entry?.thingDef == null || entry.count <= 0) return new();
            var item = entry.thingDef;
            if (item.defName is "AIPersonaCore" or "OrbitalTargeterPowerBeam") continue;
            // Round once per material after the 20% surcharge, also for modded prices.
            decimal cost = Math.Round(entry.count * 1.2m * points / maximum, MidpointRounding.AwayFromZero);
            if (cost > int.MaxValue - bill.GetValueOrDefault(item)) return new();
            bill[item] = bill.GetValueOrDefault(item) + Math.Max(1, (int)cost);
        }
        return bill;
    }

    internal bool TryRestore(int before, int points)
    {
        if (before != Integrity || before < 1 || points < 1 || points > IntegrityLimit - before) return false;
        RestoreIntegrity(before + points);
        return true;
    }

    private sealed class StatusWindow : Window
    {
        private readonly RepairableSatellite platform;
        private readonly MissileWarheadDef payload;
        private readonly Dictionary<ThingDef, int> available = new();
        private Dictionary<ThingDef, int> bill;
        private Map home;
        private int points, before;
        private string report;
        private Vector2 statusScroll, materialScroll;
        public override Vector2 InitialSize => new(914, 612);

        internal StatusWindow(RepairableSatellite platform)
        {
            this.platform = platform;
            forcePause = doCloseX = absorbInputAroundWindow = closeOnClickedOutside = true;
            payload = DefDatabase<MissileWarheadDef>.GetNamedSilentFail(platform.PayloadId);
            home = Find.Maps.FirstOrDefault(m => OrbitalSupply.Home(m) && Building_OrbitalTradeBeacon.AllPowered(m).Any())
                ?? Find.Maps.FirstOrDefault(OrbitalSupply.Home);
            Refresh();
        }

        private void Refresh(int requested = 1)
        {
            before = platform.Integrity;
            report = platform.StatusReport();
            SelectPoints(Math.Min(requested, platform.IntegrityLimit - before));
            available.Clear();
            if (points == 0) return;
            foreach (var t in OrbitalSupply.Materials(home))
                available[t.def] = available.GetValueOrDefault(t.def) + t.stackCount;
        }

        private void SelectPoints(int value)
        {
            points = value;
            bill = RepairBill(payload, points, platform.IntegrityLimit);
            materialScroll = Vector2.zero;
        }

        private static string BaseLabel(Map map) =>
            "GD_GroundMap".Translate(map.Parent.Label, map.Tile.tileId, map.uniqueID);

        public override void DoWindowContents(Rect rect)
        {
            if (!platform.Accessible) { Close(); return; }
            if (before != platform.Integrity) Refresh();
            float w = rect.width, h = rect.height, left = (w - 32) * 0.52f, x = left + 32, width = w - x;
            Widgets.DrawTextureFitted(new Rect(0, 0, 54, 54), ContentFinder<Texture2D>.Get(platform.def.texture), 1f);
            Text.Font = GameFont.Medium;
            SupplyPanel.Line(new Rect(68, 9, w - 110, 38), platform.Label);
            Text.Font = GameFont.Small;
            Widgets.DrawLineHorizontal(0, 67, w);

            int limit = platform.IntegrityLimit;
            float segment = (left + 5) / limit;
            for (int i = 0; i < limit; ++i)
                Widgets.DrawBoxSolid(new Rect(i * segment, 88, segment - 5, 15),
                    i < before ? new Color(0.32f, 0.78f, 0.74f) : new Color(0.38f, 0.27f, 0.25f));
            var text = new Rect(0, 0, left - 22, Text.CalcHeight(report, left - 22) + 10);
            Widgets.BeginScrollView(new Rect(0, 122, left, h - 128), ref statusScroll, text);
            Widgets.Label(text, report);
            Widgets.EndScrollView();

            Widgets.Label(new Rect(x, 84, width, 30), "GD_RepairHeader".Translate(before, limit));
            if (before >= limit)
            {
                Widgets.Label(new Rect(x, 130, width, 68), "GD_RepairFull".Translate());
                Widgets.ButtonText(new Rect(x, h - 46, width, 41), "GD_Repair".Translate(), active: false);
                return;
            }
            int missing = limit - before;
            if (Widgets.ButtonText(new Rect(x, 122, 39, 34), "−") && points > 1) SelectPoints(points - 1);
            SupplyPanel.Line(new Rect(x + 51, 128, width - 203, 26), "GD_RepairPoints".Translate(points, before + points, limit));
            if (Widgets.ButtonText(new Rect(w - 146, 122, 39, 34), "+") && points < missing) SelectPoints(points + 1);
            if (Widgets.ButtonText(new Rect(w - 99, 122, 99, 34), "GD_RepairMax".Translate())) SelectPoints(missing);

            if (home == null)
                Widgets.Label(new Rect(x, 171, width, 46), "GD_NoHome".Translate());
            else if (Widgets.ButtonText(new Rect(x, 170, width, 35),
                "GD_SupplyBase".Translate(BaseLabel(home)).ToString().Truncate(width - 20)))
            {
                Find.WindowStack.Add(new FloatMenu(Find.Maps.Where(OrbitalSupply.Home)
                    .Select(m => new FloatMenuOption(BaseLabel(m), () =>
                    {
                        home = m;
                        Refresh(points);
                    })).ToList()));
            }
            SupplyPanel.Line(new Rect(x, 219, width, 28), "GD_MaterialTotals".Translate());
            SupplyPanel.Draw(new Rect(x, 251, width, h - 384), bill, available, ref materialScroll);
            Widgets.Label(new Rect(x, h - 123, width, 71), "GD_RepairHint".Translate());
            bool enough = bill.Count > 0 && bill.All(pair => available.GetValueOrDefault(pair.Key) >= pair.Value);
            var button = new Rect(x, h - 46, width, 41);
            if (!enough)
            {
                Widgets.ButtonText(button, (bill.Count == 0 ? "GD_RepairUnavailable" : "GD_Shortage").Translate(), active: false);
                return;
            }
            if (Widgets.ButtonText(button, "GD_Repair".Translate())) Confirm(home, before, points, bill);
        }

        private void Confirm(Map supply, int expected, int amount, Dictionary<ThingDef, int> cost)
        {
            string items = string.Join(", ", cost.Select(p => $"{p.Key.LabelCap} ×{p.Value}"));
            string question = "GD_RepairConfirm".Translate(platform.Label, expected, expected + amount, BaseLabel(supply), items);
            Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation(question, () =>
            {
                if (platform.Accessible && platform.Integrity == expected &&
                    OrbitalSupply.Pay(supply, cost, () => platform.Accessible && platform.TryRestore(expected, amount)))
                {
                    Messages.Message("GD_Repaired".Translate(platform.Label, platform.Integrity, platform.IntegrityLimit),
                        platform, MessageTypeDefOf.PositiveEvent, false);
                    Refresh();
                }
                else
                {
                    Messages.Message("GD_RepairFailed".Translate(), MessageTypeDefOf.RejectInput, false);
                    if (platform.Accessible) Refresh();
                }
            }));
        }
    }
}
