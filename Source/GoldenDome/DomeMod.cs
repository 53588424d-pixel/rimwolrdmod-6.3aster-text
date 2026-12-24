using UnityEngine;
using Verse;

namespace GoldenDome;

public sealed class DomeSettings : ModSettings
{
    public bool balanced;
    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_Values.Look(ref balanced, "gdBalanced", false);
    }
}

public sealed class DomeMod : Mod
{
    private static DomeSettings settings;
    internal static bool Balanced => settings?.balanced == true;

    public DomeMod(ModContentPack pack) : base(pack) => settings = GetSettings<DomeSettings>();
    public override string SettingsCategory() => "GD_SettingsTitle".Translate();

    public override void DoSettingsWindowContents(Rect inRect)
    {
        var list = new Listing_Standard();
        list.Begin(inRect);
        list.Label("GD_RulesIntro".Translate());
        list.GapLine();
        if (list.RadioButton("GD_Justice".Translate(), !settings.balanced)) settings.balanced = false;
        list.Label("GD_JusticeInfo".Translate());
        list.Gap();
        if (list.RadioButton("GD_Balanced".Translate(), settings.balanced)) settings.balanced = true;
        list.Label("GD_BalancedInfo".Translate());
        list.GapLine();
        list.Label("GD_RulesShared".Translate());
        list.End();
    }
}
