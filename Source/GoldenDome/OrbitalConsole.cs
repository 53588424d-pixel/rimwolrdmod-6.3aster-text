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
        string status = "GD_MagazineStatus".Translate(m.Loaded, m.Tubes);
        if (m.Ready.Count > m.Loaded) status += " · " + "GD_Reserve".Translate(m.Ready.Count - m.Loaded);
        if (m.Pending > 0 && m.Ready.Count >= m.Tubes) return status + " · " + "GD_TubeWait".Translate(m.Pending);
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
        private readonly List<MissileBodyDef> bodies = new();
        private readonly Dictionary<MissileBodyDef, List<MissileWarheadDef>> pairs = new();
        private readonly Dictionary<MissileBodyDef, List<MissileWarheadDef>> visible = new();
        private readonly Dictionary<Def, string> names = new();
        private readonly List<ModContentPack> sources = new();
        private ModContentPack source;
        private string query = "";
        private MissileFilter category;
        private bool sortRange;
        private static readonly string[] Filters =
        {
            "GD_AllKinds", "GD_FilterAA", "GD_FilterTactical", "GD_FilterStrategic",
            "GD_FilterNuclear", "GD_FilterHades", "GD_FilterSpecial"
        };
        private bool stocked;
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

        public override Vector2 InitialSize => new(1180f, 754f);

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
            var heads = DefDatabase<MissileWarheadDef>.AllDefsListForReading
                .Where(h => (OrbitalSupply.AirPayload(h) || OrbitalSupply.GroundPayload(h))
                    && OrbitalSupply.Researched(h.researchPrerequisites))
                .OrderBy(Kind).ThenBy(h => h.label, StringComparer.CurrentCultureIgnoreCase).ToList();
            foreach (var candidate in DefDatabase<MissileBodyDef>.AllDefsListForReading.Where(OrbitalSupply.BodySupported))
            {
                var compatible = heads.Where(h => OrbitalSupply.Compatible(candidate, h)).ToList();
                if (compatible.Count == 0) continue;
                pairs[candidate] = compatible;
                Index(candidate);
                foreach (var h in compatible) Index(h);
            }
            if (!inventory) RefreshStock();
        }

        private void Index(Def def)
        {
            if (names.ContainsKey(def)) return;
            string tags = def is MissileWarheadDef h ? Kind(h) : "";
            if (def.defName is "IRBM_HADES" or "IRBM_Warhead_HADES") tags += " 冥王 HADES";
            names.Add(def, OrbitalCatalog.SearchKey($"{def.label} {def.defName} {tags} {def.modContentPack?.Name}"));
            if (def.modContentPack != null && !sources.Contains(def.modContentPack)) sources.Add(def.modContentPack);
        }

        private void RefreshStock()
        {
            available.Clear();
            foreach (var t in OrbitalSupply.Materials(home))
                available[t.def] = available.GetValueOrDefault(t.def) + t.stackCount;
            Refilter();
        }

        private bool CanPay(Dictionary<ThingDef, int> cost) =>
            cost.Count > 0 && cost.All(p => available.GetValueOrDefault(p.Key) >= p.Value);

        private void Refilter()
        {
            visible.Clear();
            bodies.Clear();
            var terms = query.Split((char[])null, StringSplitOptions.RemoveEmptyEntries)
                .Select(OrbitalCatalog.SearchKey).ToArray();
            foreach (var (candidate, compatible) in pairs)
            {
                foreach (var h in compatible)
                {
                    if (source != null && candidate.modContentPack != source && h.modContentPack != source) continue;
                    if (!OrbitalCatalog.Matches(category, candidate, h) ||
                        !OrbitalCatalog.Search(names[candidate], names[h], terms)) continue;
                    if (stocked && !CanPay(OrbitalSupply.Bill(candidate, h, count))) continue;
                    if (!visible.TryGetValue(candidate, out var list))
                    {
                        bodies.Add(candidate);
                        visible[candidate] = list = new();
                    }
                    list.Add(h);
                }
            }
            bodies.Sort((a, b) =>
            {
                int byRange = sortRange ? b.maxRange.CompareTo(a.maxRange) : 0;
                return byRange != 0 ? byRange : StringComparer.CurrentCultureIgnoreCase.Compare(a.label, b.label);
            });
            bodyScroll = Vector2.zero;
            SelectBody(body != null && visible.ContainsKey(body) ? body : bodies.FirstOrDefault());
        }

        private void SelectBody(MissileBodyDef selected)
        {
            body = selected;
            options = body == null ? new() : visible[body];
            headScroll = Vector2.zero;
            if (head == null || !options.Contains(head)) head = options.FirstOrDefault();
            RefreshBill();
        }

        private void RefreshBill()
        {
            bill = OrbitalSupply.Bill(body, head, count);
            enough = CanPay(bill);
            costScroll = Vector2.zero;
        }

        private void DrawFilters(float w)
        {
            float unit = (w - 40) / 5;
            var search = new Rect(0, 106, unit + 36, 32);
            string text = Widgets.TextField(search, query);
            if (text != query) { query = text; Refilter(); }
            if (query.Length == 0 && !Mouse.IsOver(search))
                Widgets.Label(new Rect(10, 110, search.width - 15, 26), "GD_SearchHint".Translate().ToString().Colorize(Color.gray));
            TooltipHandler.TipRegion(search, "GD_SourceHelp".Translate());
            string sourceName = source == null ? "GD_AllSources".Translate().ToString() : source.Name;
            var region = new Rect(unit + 46, 106, unit - 20, 32);
            TooltipHandler.TipRegion(region, sourceName + "\n" + "GD_SourceHelp".Translate());
            if (Widgets.ButtonText(region, sourceName.Truncate(region.width - 18)))
            {
                var choices = new List<FloatMenuOption>
                {
                    new("GD_AllSources".Translate(), () => { source = null; Refilter(); })
                };
                foreach (var mod in sources)
                    choices.Add(new FloatMenuOption(mod.Name, () => { source = mod; Refilter(); }));
                Find.WindowStack.Add(new FloatMenu(choices));
            }
            if (Widgets.ButtonText(new Rect(2 * unit + 36, 106, unit - 12, 32), Filters[(int)category].Translate()))
            {
                var choices = new List<FloatMenuOption>();
                foreach (var filter in Enum.GetValues<MissileFilter>())
                {
                    int total = pairs.Count(p => p.Value.Any(h => OrbitalCatalog.Matches(filter, p.Key, h)));
                    choices.Add(new FloatMenuOption($"{Filters[(int)filter].Translate()}  ·  {total}",
                        () => { category = filter; Refilter(); }));
                }
                Find.WindowStack.Add(new FloatMenu(choices));
            }
            if (Widgets.ButtonText(new Rect(3 * unit + 34, 106, unit * .67f, 32),
                (sortRange ? "GD_SortRange" : "GD_SortName").Translate()))
            {
                sortRange = !sortRange;
                Refilter();
            }
            bool before = stocked;
            Widgets.CheckboxLabeled(new Rect(3.67f * unit + 44, 109, 1.33f * unit - 76, 26),
                "GD_Affordable".Translate(), ref stocked);
            if (before != stocked) Refilter();
            if (Widgets.ButtonText(new Rect(w - 62, 106, 62, 32), "GD_ClearFilters".Translate()))
            {
                query = "";
                source = null;
                category = MissileFilter.All;
                sortRange = stocked = false;
                Refilter();
            }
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
                RefreshStock();
            }
            if (Widgets.ButtonText(new Rect(156, 43, 150, 34), "GD_OrbitalLaunch".Translate())) inventory = true;
            SupplyPanel.Line(new Rect(332, 49, w - 340, 32), group.MagazineStatus());
            Widgets.DrawBoxSolid(new Rect(inventory ? 156 : 0, 81, 150, 3), new Color(0.38f, 0.82f, 0.91f));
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
            var inner = new Rect(0, 0, w - 20, stock.Loaded * 70);
            Widgets.BeginScrollView(outer, ref stockScroll, inner);
            LoadedMissile chosen = null;
            int i = 0;
            foreach (var item in stock.Ready.Take(stock.Tubes))
            {
                float y = i++ * 70;
                var b = item.bodyDef;
                var a = item.warheadDef;
                Widgets.DrawMenuSection(new Rect(0, y, inner.width, 66));
                DrawIcon(b.Graphic, 10, y + 7);
                DrawIcon(a.Icon, 72, y + 7);
                SupplyPanel.Line(new Rect(139, y + 7, inner.width - 310, 26), $"{b.LabelCap}  ·  {a.LabelCap}");
                SupplyPanel.Line(new Rect(139, y + 34, inner.width - 310, 26), Range(b) + "   " + Kind(a));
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

        private static string Kind(MissileWarheadDef h)
        {
            string key = OrbitalSupply.AirPayload(h) ? "GD_KindAA" :
                h.payloadComps.Any(p => p is WorldObjectCompProperties_StrategicPayload) ? "GD_Strategic" : "GD_Tactical";
            return NuclearPayload.IsNuclear(h) ? "GD_FilterNuclear".Translate() + " · " + key.Translate() : key.Translate();
        }
        private static string Range(MissileBodyDef b) => "GD_MissileRange".Translate(b.minRange, b.maxRange);

        private void DrawAssembly(float w, float h)
        {
            if (!stock.CanOrder(1))
            {
                string status = stock.Pending > 0 && stock.Ready.Count >= stock.Tubes ? "GD_TubeWait".Translate(stock.Pending).ToString() : stock.Pending > 0
                    ? "GD_AssemblyBusy".Translate(stock.Order.bodyDef.LabelCap, stock.Order.warheadDef.LabelCap, stock.Pending)
                    : "GD_AssemblyFull".Translate();
                Widgets.Label(new Rect(0, 110, w, 96), status);
                return;
            }
            if (count < 1 || count > stock.Free)
            {
                count = Math.Clamp(count, 1, stock.Free);
                Refilter();
            }
            if (home == null || pairs.Count == 0)
            {
                Widgets.Label(new Rect(0, 110, w, 96), (home == null ? "GD_NoHome" : "GD_NoRecipe").Translate());
                return;
            }
            DrawFilters(w);
            float right = Mathf.Clamp(w * 0.31f, 270, 374);
            float x = w - right, col = (x - 36) / 2;
            Widgets.Label(new Rect(0, 160, col, 30), "GD_Body".Translate() + $"   {bodies.Count}");
            Widgets.Label(new Rect(col + 18, 160, col, 30), "GD_Warhead".Translate() + $"   {options.Count}");
            if (body == null)
                Widgets.Label(new Rect(0, 202, x - 18, 62), "GD_NoMatch".Translate());
            else
            {
                DrawChoices(new Rect(0, 194, col, h - 198), bodies, body, ref bodyScroll,
                    b => b.Graphic, Range, SelectBody);
                DrawChoices(new Rect(col + 18, 194, col, h - 198), options, head, ref headScroll,
                    a => a.Icon, Kind, a => { head = a; RefreshBill(); });
            }

            SupplyPanel.Line(new Rect(x, 160, right, 28), "GD_MaterialTotals".Translate());
            var baseButton = new Rect(x, 194, right, 36);
            string supply = "GD_SupplyBase".Translate(MapLabel(home).ToString());
            TooltipHandler.TipRegion(baseButton, supply + "\n" + "GD_BeaconHint".Translate());
            if (Widgets.ButtonText(baseButton, supply.Truncate(right - 24)))
            {
                var choices = new List<FloatMenuOption>();
                foreach (var map in Find.Maps.Where(OrbitalSupply.Home))
                    choices.Add(new FloatMenuOption(MapLabel(map), () => { home = map; RefreshStock(); }));
                Find.WindowStack.Add(new FloatMenu(choices));
            }
            SupplyPanel.Draw(new Rect(x, 242, right, h - 409), bill, available, ref costScroll);
            if (Widgets.ButtonText(new Rect(x, h - 154, 46, 36), "−") && count > 1) { count--; Refilter(); }
            Widgets.Label(new Rect(x + 62, h - 147, right - 122, 26), "GD_Batch".Translate(count, stock.Free));
            if (Widgets.ButtonText(new Rect(w - 46, h - 154, 46, 36), "+") && count < stock.Free) { count++; Refilter(); }
            Widgets.Label(new Rect(x, h - 107, right, 55), "GD_AssemblyTime".Translate(count));
            if (body == null) return;
            var orderButton = new Rect(x, h - 46, right, 42);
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
            int first = Math.Max(0, (int)(scroll.y / 64));
            int end = Math.Min(items.Count, (int)((scroll.y + area.height) / 64) + 1);
            for (int i = first; i < end; i++)
            {
                var item = items[i];
                var row = new Rect(0, 64 * i, inner.width, 62);
                if (item == selected) Widgets.DrawHighlightSelected(row);
                Widgets.DrawHighlightIfMouseover(row);
                DrawIcon(icon(item), 5, row.y + 5);
                Widgets.Label(new Rect(66, row.y + 5, row.width - 100, 26), item.LabelCap.ToString().Truncate(row.width - 102));
                Widgets.Label(new Rect(66, row.y + 31, row.width - 100, 26), detail(item).Truncate(row.width - 102));
                Widgets.InfoCardButton(row.width - 28, row.y + 18, item);
                TooltipHandler.TipRegion(row, $"{item.label} · {item.modContentPack?.Name} · {item.defName}\n{item.description}");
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
            RefreshStock();
            Messages.Message("GD_OrderFailed".Translate(), MessageTypeDefOf.RejectInput);
        }
    }
}
