using System;
using System.Collections.Generic;
using System.Linq;
using IRBM;
using RimWorld;
using UnityEngine;
using Verse;

namespace GoldenDome;

public sealed partial class CombatGroup
{
    private string MagazineStatus()
    {
        var m = magazine;
        string status = "GD_MagazineStatus".Translate(m.Ready.Count, OrbitalMagazine.Capacity);
        if (m.Pending > 0)
            status += "   " + "GD_AssemblyDue".Translate(m.Pending,
                Math.Max(0, m.Due - Find.TickManager.TicksGame).ToStringTicksToPeriod());
        return status;
    }

    private Command_Action MagazineCommand(bool launch) => new()
    {
        groupable = false,
        defaultLabel = (launch ? "GD_OrbitalLaunch" : "GD_OrbitalAssemble").Translate(),
        defaultDesc = MagazineStatus() + "\n" + (launch ? "GD_OrbitalLaunchDesc" : "GD_OrbitalAssembleDesc").Translate(),
        icon = ContentFinder<Texture2D>.Get(launch ? "UI/Icons/GD_InterceptMissile" : def.texture),
        action = () =>
        {
            if (Owned) Find.WindowStack.Add(new ConsoleWindow(this, launch));
        }
    };

    private sealed class ConsoleWindow : Window
    {
        private readonly CombatGroup group;
        private readonly OrbitalMagazine stock;
        private readonly List<MissileBodyDef> bodies;
        private readonly List<MissileWarheadDef> heads;
        private List<MissileWarheadDef> options;
        private MissileBodyDef body;
        private MissileWarheadDef head;
        private Map home;
        private int count = 1;
        private bool inventory;
        private Vector2 bodyScroll, headScroll, costScroll, stockScroll;
        private Dictionary<ThingDef, int> bill = new();
        private readonly Dictionary<ThingDef, int> available = new();
        private bool enough;

        public override Vector2 InitialSize => new(900f, 660f);

        internal ConsoleWindow(CombatGroup group, bool inventory)
        {
            this.group = group;
            this.inventory = inventory;
            stock = group.magazine;
            forcePause = true;
            doCloseX = true;
            closeOnClickedOutside = true;
            absorbInputAroundWindow = true;
            home = Find.Maps.FirstOrDefault(m => OrbitalSupply.Home(m) && Building_OrbitalTradeBeacon.AllPowered(m).Any())
                ?? Find.Maps.FirstOrDefault(OrbitalSupply.Home);
            heads = DefDatabase<MissileWarheadDef>.AllDefsListForReading
                .Where(h => OrbitalSupply.GroundPayload(h) && OrbitalSupply.Researched(h.researchPrerequisites))
                .OrderBy(h => new LaunchSequenceEntry { warheadDef = h }.IsStrategic).ToList();
            bodies = DefDatabase<MissileBodyDef>.AllDefsListForReading
                .Where(b => OrbitalSupply.BodySupported(b) && heads.Any(h => OrbitalSupply.Compatible(b, h))).ToList();
            SelectBody(bodies.FirstOrDefault());
        }

        private void SelectBody(MissileBodyDef selected)
        {
            body = selected;
            options = heads.Where(h => OrbitalSupply.Compatible(body, h)).ToList();
            headScroll = Vector2.zero;
            head = options.FirstOrDefault();
            RefreshBill();
        }

        private void RefreshBill()
        {
            bill = OrbitalSupply.Bill(body, head, count);
            available.Clear();
            if (bill.Count > 0 && !inventory)
                foreach (var t in OrbitalSupply.Materials(home))
                    if (bill.ContainsKey(t.def)) available[t.def] = available.GetValueOrDefault(t.def) + t.stackCount;
            enough = bill.Count > 0 && bill.All(p => available.GetValueOrDefault(p.Key) >= p.Value);
            costScroll = Vector2.zero;
        }

        public override void DoWindowContents(Rect rect)
        {
            if (!group.Owned) { Close(); return; }
            float w = rect.width, h = rect.height;
            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(0, 0, w - 40, 36), group.Label);
            Text.Font = GameFont.Small;
            if (Widgets.ButtonText(new Rect(0, 43, 150, 34), "GD_OrbitalAssemble".Translate()) && inventory)
            {
                inventory = false;
                RefreshBill();
            }
            if (Widgets.ButtonText(new Rect(156, 43, 150, 34), "GD_OrbitalLaunch".Translate())) inventory = true;
            Widgets.Label(new Rect(322, 49, w - 322, 36), group.MagazineStatus());
            Widgets.DrawLineHorizontal(0, 86, w);
            if (inventory) DrawInventory(w, h);
            else DrawAssembly(w, h);
        }

        private void DrawInventory(float w, float h)
        {
            Widgets.Label(new Rect(0, 100, w, 55), "GD_OrbitalLaunchDesc".Translate());
            if (stock.Ready.Count == 0)
                Widgets.Label(new Rect(0, 165, w, 54), "GD_NoStock".Translate());
            var outer = new Rect(0, 156, w, h - 160);
            var inner = new Rect(0, 0, w - 20, stock.Ready.Count * 70);
            Widgets.BeginScrollView(outer, ref stockScroll, inner);
            LoadedMissile chosen = null;
            int i = 0;
            foreach (var item in stock.Ready)
            {
                float y = i++ * 70;
                var b = item.bodyDef;
                var a = item.warheadDef;
                Widgets.DrawMenuSection(new Rect(0, y, inner.width, 66));
                DrawIcon(b.Graphic, 10, y + 7);
                DrawIcon(a.Icon, 72, y + 7);
                Widgets.Label(new Rect(139, y + 7, inner.width - 310, 26), $"{b.LabelCap}  ·  {a.LabelCap}");
                Widgets.Label(new Rect(139, y + 34, inner.width - 310, 26), Range(b) + "   " + Kind(a));
                if (Widgets.ButtonText(new Rect(inner.width - 150, y + 14, 138, 38), "GD_AimMissile".Translate())) chosen = item;
            }
            Widgets.EndScrollView();
            if (chosen == null) return;
            Close();
            group.SelectMissile(chosen);
        }

        private static void DrawIcon(Graphic graphic, float x, float y)
        {
            var tex = graphic?.MatSingle?.mainTexture;
            if (tex != null) Widgets.DrawTextureFitted(new Rect(x, y, 52, 52), tex, 1f);
        }

        private static string Kind(MissileWarheadDef h) =>
            (new LaunchSequenceEntry { warheadDef = h }.IsStrategic ? "GD_Strategic" : "GD_Tactical").Translate();
        private static string Range(MissileBodyDef b) => "GD_MissileRange".Translate(b.minRange, b.maxRange);

        private void DrawAssembly(float w, float h)
        {
            if (!stock.CanOrder(1))
            {
                string status = stock.Pending > 0
                    ? "GD_AssemblyBusy".Translate(stock.Order.bodyDef.LabelCap, stock.Order.warheadDef.LabelCap, stock.Pending)
                    : "GD_AssemblyFull".Translate();
                Widgets.Label(new Rect(0, 110, w, 96), status);
                return;
            }
            if (home == null || body == null)
            {
                Widgets.Label(new Rect(0, 110, w, 96), (home == null ? "GD_NoHome" : "GD_NoRecipe").Translate());
                return;
            }
            float half = (w - 16) / 2f;
            if (Widgets.ButtonText(new Rect(0, 97, half, 34), "GD_SupplyBase".Translate(MapLabel(home).ToString())))
            {
                var choices = new List<FloatMenuOption>();
                foreach (var map in Find.Maps.Where(OrbitalSupply.Home))
                    choices.Add(new FloatMenuOption(MapLabel(map), () => { home = map; RefreshBill(); }));
                Find.WindowStack.Add(new FloatMenu(choices));
            }
            Widgets.Label(new Rect(half + 16, 102, half, 42), "GD_BeaconHint".Translate());
            Widgets.Label(new Rect(0, 142, half, 26), "GD_Body".Translate());
            Widgets.Label(new Rect(half + 16, 142, half, 26), "GD_Warhead".Translate());
            float listHeight = h - 365;
            DrawChoices(new Rect(0, 170, half, listHeight), bodies, body, ref bodyScroll,
                b => b.Graphic, Range, SelectBody);
            DrawChoices(new Rect(half + 16, 170, half, listHeight), options, head, ref headScroll,
                a => a.Icon, Kind, a => { head = a; RefreshBill(); });

            float y = h - 185;
            Widgets.Label(new Rect(0, y, half, 25), "GD_MaterialTotals".Translate());
            var inner = new Rect(0, 0, w - 20, ((bill.Count + 2) / 3) * 28);
            Widgets.BeginScrollView(new Rect(0, y + 28, w, 78), ref costScroll, inner);
            int i = 0;
            foreach (var pair in bill)
            {
                int have = available.GetValueOrDefault(pair.Key);
                var cell = new Rect(i % 3 * inner.width / 3, i / 3 * 28, inner.width / 3 - 4, 26);
                string line = $"{pair.Key.LabelCap}  {have} / {pair.Value}";
                Widgets.Label(cell, have < pair.Value ? line.Colorize(ColorLibrary.RedReadable) : line);
                TooltipHandler.TipRegion(cell, line);
                i++;
            }
            Widgets.EndScrollView();
            Widgets.Label(new Rect(0, h - 74, w, 28), "GD_AssemblyTime".Translate(count));
            if (Widgets.ButtonText(new Rect(0, h - 40, 42, 38), "−") && count > 1) { count--; RefreshBill(); }
            Widgets.Label(new Rect(54, h - 31, 76, 24), $"{count} / {stock.Free}");
            if (Widgets.ButtonText(new Rect(133, h - 40, 42, 38), "+") && count < stock.Free) { count++; RefreshBill(); }
            var orderButton = new Rect(w - 242, h - 40, 242, 38);
            if (!enough)
            {
                Widgets.Label(orderButton, "GD_Shortage".Translate().ToString().Colorize(ColorLibrary.RedReadable));
                return;
            }
            if (Widgets.ButtonText(orderButton, "GD_Order".Translate()))
            {
                string question = "GD_AssemblyConfirm".Translate(body.LabelCap, head.LabelCap, count, MapLabel(home).ToString());
                Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation(question, ConfirmOrder));
            }
        }

        private static void DrawChoices<T>(Rect area, List<T> items, T selected, ref Vector2 scroll,
            Func<T, Graphic> icon, Func<T, string> detail, Action<T> select) where T : Def
        {
            Widgets.DrawMenuSection(area);
            var inner = new Rect(0, 0, area.width - 26, items.Count * 64);
            Widgets.BeginScrollView(area.ContractedBy(3), ref scroll, inner);
            for (int i = 0; i < items.Count; i++)
            {
                var item = items[i];
                var row = new Rect(0, 64 * i, inner.width, 62);
                if (item == selected) Widgets.DrawHighlightSelected(row);
                Widgets.DrawHighlightIfMouseover(row);
                DrawIcon(icon(item), 5, row.y + 5);
                Widgets.Label(new Rect(66, row.y + 5, row.width - 100, 26), item.LabelCap);
                Widgets.Label(new Rect(66, row.y + 31, row.width - 100, 26), detail(item));
                Widgets.InfoCardButton(row.width - 28, row.y + 18, item);
                TooltipHandler.TipRegion(row, item.description ?? item.label);
                if (Widgets.ButtonInvisible(row)) select(item);
            }
            Widgets.EndScrollView();
        }

        private void ConfirmOrder()
        {
            if (group.Owned && OrbitalSupply.Assemble(stock, home, body, head, count, Find.TickManager.TicksGame))
            {
                Messages.Message("GD_OrderAccepted".Translate(group.Label, count), group, MessageTypeDefOf.PositiveEvent);
                Close();
                return;
            }
            RefreshBill();
            Messages.Message("GD_OrderFailed".Translate(), MessageTypeDefOf.RejectInput);
        }
    }
}
