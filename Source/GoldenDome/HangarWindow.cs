using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace GoldenDome;

// Shared material list. Keep the quantity column stable even with long modded names.
internal static class SupplyPanel
{
    internal static void Line(Rect rect, string value)
    {
        Widgets.Label(rect, value.Truncate(rect.width - 3f));
        TooltipHandler.TipRegion(rect, value);
    }

    internal static void Draw(Rect area, Dictionary<ThingDef, int> bill,
        Dictionary<ThingDef, int> available, ref Vector2 scroll)
    {
        Widgets.DrawMenuSection(area);
        var inner = new Rect(0, 0, area.width - 36, bill.Count * 38f);
        Widgets.BeginScrollView(area.ContractedBy(8), ref scroll, inner);
        float y = 0;
        foreach (var (item, need) in bill)
        {
            int have = available.GetValueOrDefault(item);
            string amount = $"{have} / {need}";
            float width = Math.Min(inner.width * 0.6f, Text.CalcSize(amount).x + 6);
            Widgets.ThingIcon(new Rect(0, y + 3, 30, 30), item);
            Line(new Rect(37, y + 6, inner.width - width - 42, 26), item.LabelCap);
            var cell = new Rect(inner.width - width, y + 6, width, 26);
            string display = amount.Truncate(width);
            Widgets.Label(cell, have < need ? display.Colorize(ColorLibrary.RedReadable) : display);
            TooltipHandler.TipRegion(cell, amount);
            y += 38;
        }
        Widgets.EndScrollView();
    }
}

public sealed partial class AirCarrier
{
    private sealed class HangarWindow : Window
    {
        private readonly AirCarrier station;
        private readonly List<Def> models = CarrierBridge.Models().ToList();
        private readonly Dictionary<ThingDef, int> available = new();
        private List<Def> shown;
        private Def selected;
        private Map home;
        private Vector2 listScroll, costScroll;
        private string query = "";
        private int count;
        private Dictionary<ThingDef, int> bill = new();
        public override Vector2 InitialSize => new(970, 680);

        internal HangarWindow(AirCarrier station)
        {
            this.station = station;
            forcePause = doCloseX = absorbInputAroundWindow = closeOnClickedOutside = true;
            shown = models;
            Select(models.Find(m => m.defName == station.modelId) ?? models.FirstOrDefault());
            Supply(Find.Maps.FirstOrDefault(m => OrbitalSupply.Home(m) && Building_OrbitalTradeBeacon.AllPowered(m).Any())
                ?? Find.Maps.FirstOrDefault(OrbitalSupply.Home));
        }

        private void Supply(Map map)
        {
            home = map;
            available.Clear();
            foreach (var t in OrbitalSupply.Materials(map))
                available[t.def] = available.GetValueOrDefault(t.def) + t.stackCount;
        }

        private void Select(Def model)
        {
            selected = model;
            count = model == null ? 0 : CarrierBridge.Capacity(model) -
                (station.modelId == model.defName ? station.aboard : 0);
            bill = count <= 0 ? new() : CarrierBridge.Bill(model, count);
            costScroll = Vector2.zero;
        }

        public override void DoWindowContents(Rect rect)
        {
            if (!station.Owned) { Close(); return; }
            float w = rect.width, h = rect.height, left = (w - 24) * 0.46f, x = left + 24, right = w - x;
            Widgets.DrawTextureFitted(new Rect(0, 0, 62, 62), ContentFinder<Texture2D>.Get(station.def.texture), 1f);
            Text.Font = GameFont.Medium;
            SupplyPanel.Line(new Rect(76, 0, w - 114, 36), station.Label);
            Text.Font = GameFont.Small;
            SupplyPanel.Line(new Rect(76, 37, w - 90, 28), station.GetInspectString().Replace("\n", "   ·   "));
            Widgets.DrawLineHorizontal(0, 76, w);
            Widgets.Label(new Rect(0, 95, 68, 26), "GD_Search".Translate());
            var term = Widgets.TextField(new Rect(68, 90, left - 132, 34), query);
            if (term != query)
            {
                query = term;
                shown = models.Where(m => $"{m.label} {m.defName} {CarrierBridge.Role(m)} {CarrierBridge.Family(m)}"
                    .Contains(query.Trim(), StringComparison.OrdinalIgnoreCase)).ToList();
                listScroll = Vector2.zero;
                if (!shown.Contains(selected)) Select(shown.FirstOrDefault());
            }
            Widgets.Label(new Rect(left - 57, 95, 57, 26), $"{shown.Count}/{models.Count}");
            var frame = new Rect(0, 137, left, h - 140);
            Widgets.DrawMenuSection(frame);
            var inner = new Rect(0, 0, left - 32, shown.Count * 65);
            Widgets.BeginScrollView(frame.ContractedBy(6), ref listScroll, inner);
            for (int i = 0; i < shown.Count; i++)
            {
                var model = shown[i];
                var row = new Rect(0, i * 65, inner.width, 62);
                if (selected == model) Widgets.DrawHighlightSelected(row);
                Widgets.DrawHighlightIfMouseover(row);
                SupplyPanel.Line(new Rect(12, row.y + 5, row.width - 24, 26), $"{model.LabelCap}   ×{CarrierBridge.Capacity(model)}");
                SupplyPanel.Line(new Rect(12, row.y + 31, row.width - 24, 26),
                    $"{CarrierBridge.Family(model)}   ·   {CarrierBridge.Role(model)}");
                if (Widgets.ButtonInvisible(row)) Select(model);
            }
            Widgets.EndScrollView();
            if (selected == null)
                Widgets.Label(new Rect(x, 92, right, 48), "GD_NoMatch".Translate());
            else DrawModel(x, right, h);
            var action = new Rect(x, h - 43, (right - 10) / 2, 40);
            if (station.Away)
            {
                if (Widgets.ButtonText(action, "GD_FocusWing".Translate())) { Close(); station.Focus(); }
                action.x += action.width + 10;
                if (station.battleGroup == null && Widgets.ButtonText(action, "GD_RecallWing".Translate()))
                { Close(); CarrierBridge.Recall(station.wing); }
            }
            else if (station.aboard > 0 && station.building == 0)
            {
                if (Widgets.ButtonText(action, "GD_ScrapWing".Translate()))
                    Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation("GD_ScrapConfirm".Translate(station.aboard),
                        () =>
                        {
                            if (!station.Owned || station.Away || station.building != 0) return;
                            station.aboard = 0;
                            station.modelId = null;
                            Select(selected);
                        }, destructive: true));
                action.x += action.width + 10;
                if (station.Moving || !station.HasSyncOrbit) Widgets.Label(action, "GD_NeedAnchor".Translate());
                else if (Widgets.ButtonText(action, "GD_LaunchWing".Translate())) { Close(); station.Launch(); }
            }
        }

        private void DrawModel(float x, float w, float h)
        {
            Text.Font = GameFont.Medium;
            SupplyPanel.Line(new Rect(x, 90, w, 36), selected.LabelCap);
            Text.Font = GameFont.Small;
            SupplyPanel.Line(new Rect(x, 134, w, 27), $"{CarrierBridge.Role(selected)}   ·   {CarrierBridge.Ability(selected)}");
            if (count > 0)
                SupplyPanel.Line(new Rect(x, 166, w, 27),
                    "GD_WingPlan".Translate(count, CarrierBridge.Ticks(selected).ToStringTicksToPeriod()));
            if (home != null && Widgets.ButtonText(new Rect(x, 207, w, 35),
                "GD_SupplyBase".Translate(home.Parent.Label).ToString().Truncate(w - 20)))
                Find.WindowStack.Add(new FloatMenu(Find.Maps.Where(OrbitalSupply.Home)
                    .Select(m => new FloatMenuOption(m.Parent.Label, () => Supply(m))).ToList()));
            if (home == null) Widgets.Label(new Rect(x, 207, w, 35), "GD_NoHome".Translate());
            Widgets.Label(new Rect(x, 258, w, 28), "GD_MaterialTotals".Translate());
            SupplyPanel.Draw(new Rect(x, 291, w, h - 404), bill, available, ref costScroll);
            var button = new Rect(x, h - 97, w, 39);
            string reason = station.Away || station.building != 0 ? "GD_HangarBusy" :
                station.aboard > 0 && station.modelId != selected.defName ? "GD_SameWing" :
                count <= 0 ? "GD_WingFull" :
                bill.Count == 0 || home == null || bill.Any(p => available.GetValueOrDefault(p.Key) < p.Value) ? "GD_Shortage" : null;
            if (reason != null) Widgets.Label(button, reason.Translate());
            else if (Widgets.ButtonText(button, "GD_BuildWing".Translate()))
            {
                string summary = $"{home.Parent.Label} · {selected.LabelCap} ×{count}\n" +
                    string.Join(", ", bill.Select(p => $"{p.Key.LabelCap} ×{p.Value}"));
                Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation(
                    "GD_ConfirmWing".Translate(summary, CarrierBridge.Ticks(selected).ToStringTicksToPeriod()),
                    () => { station.Build(home, selected, count); Close(); }));
            }
        }
    }
}
