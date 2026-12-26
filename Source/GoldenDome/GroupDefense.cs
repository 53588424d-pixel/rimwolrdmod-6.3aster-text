using System;
using System.Collections.Generic;
using System.Text;
using IRBM;
using RimWorld;
using UnityEngine;
using Verse;

namespace GoldenDome;

public sealed partial class CombatGroup
{
    internal readonly FireControl Control = new();
    private int ammoVersion = 1;
    internal int Members => remaining;

    public override void PostAdd()
    {
        base.PostAdd();
        Find.World?.GetComponent<InterceptorIndex>()?.RegisterGroup(this);
    }

    public override void PostRemove()
    {
        launchSession?.CancelTargeting();
        Control.Cancel();
        Find.World?.GetComponent<InterceptorIndex>()?.RemoveGroup(this);
        base.PostRemove();
    }

    private void SaveDefense()
    {
        Scribe_Values.Look(ref Control.Escort, "gdEscort", false);
        Scribe_Values.Look(ref Control.EngageAircraft, "gdEngageAircraft", false);
        Scribe_Values.Look(ref Control.Mode, "gdFireMode", FireMode.Standby);
        Scribe_Values.Look(ref Control.Scope, "gdDefenseScope", DefenseScope.Sites);
        Scribe_Values.Look(ref Control.Weapon, "gdWeapon", DomeWeapon.Laser);
        Scribe_Values.Look(ref Control.ManualAt, "gdManualAt", 0);
        Scribe_Values.Look(ref Control.StrikeMode, "gdStrikeMode", GroundWeapon.Kinetic);
        Scribe_Values.Look(ref Control.StrikeReadyAt, "gdStrikeReadyAt", 0);
        Scribe_Values.Look(ref ammoVersion, "gdAmmoVersion", 0);
        for (int i = 0; i < Control.Slots.Length; i++)
        {
            var slot = Control.Slots[i];
            Scribe_Values.Look(ref slot.Target, "gdLock" + i, -1);
            Scribe_Values.Look(ref slot.Until, "gdUntil" + i, 0);
            Scribe_Values.Look(ref slot.FireAt, "gdFireAt" + i, 0);
            Scribe_Values.Look(ref slot.Rounds, "gdRounds" + i, FireControl.PackSize);
            Scribe_Values.Look(ref slot.ReloadAt, "gdReloadAt" + i, 0);
        }
        if (Scribe.mode == LoadSaveMode.PostLoadInit)
        {
            Control.Restore(ammoVersion, remaining, Find.TickManager.TicksGame);
            ammoVersion = 1;
        }
    }

    private string ModeLabel => ("GD_Mode" + Control.Mode).Translate().ToString();
    private string ScopeLabel => ("GD_Scope" + Control.Scope).Translate().ToString();

    private string DefenseStatus()
    {
        int now = Find.TickManager.TicksGame;
        Control.Sync(DomeMod.Balanced, now);
        int ready = 0, locked = 0;
        for (int i = 0; i < remaining; i++)
        {
            var slot = Control.Slots[i];
            if (slot.Target >= 0) locked++;
            else if (slot.Until <= now && Control.HasRound(slot)) ready++;
        }
        return "\n" + "GD_DefenseStatus".Translate(ModeLabel, ScopeLabel).ToString() +
            "\n" + "GD_ChannelStatus".Translate(ready, locked, remaining - ready - locked).ToString() +
            "\n" + "GD_Stock".Translate(WeaponLabel, Control.Stock(remaining, now),
                remaining * (Control.Balanced ? FireControl.PackSize : 1)).ToString() + "\n" + SensorLabel();
    }

    private static string SensorLabel()
    {
        if (WarningPatch.Ready && Find.World?.GetComponent<WarningNetwork>()?.Online(Faction.OfPlayer) == true)
            return "GD_SensorOrbit".Translate().ToString();
        return (RadarUtility.GetActiveRadars().Count > 0 ? "GD_SensorGround" : "GD_SensorNone").Translate().ToString();
    }

    private string ChannelDetails()
    {
        var lines = new StringBuilder("\n").Append((Control.Balanced ? "GD_Balanced" : "GD_Justice").Translate().ToString());
        int now = Find.TickManager.TicksGame;
        for (int i = 0; i < remaining; i++)
        {
            var slot = Control.Slots[i];
            string state = slot.Target >= 0 ? "GD_Locked".Translate(slot.Target).ToString() :
                slot.Until > now ? "GD_WaitTicks".Translate(slot.Until - now).ToString() :
                !Control.HasRound(slot) ? "GD_PackEmpty".Translate().ToString() : "GD_Ready".Translate().ToString();
            lines.Append("\n").Append(i + 1).Append("  ·  ").Append(state);
            if (Control.Balanced)
            {
                lines.Append("   |   ").Append("GD_Pack".Translate(slot.Rounds).ToString());
                if (slot.ReloadAt > now)
                    lines.Append(" · ").Append("GD_PackReload".Translate((slot.ReloadAt - now).ToStringTicksToPeriod()).ToString());
            }
        }
        return lines.ToString();
    }

    private Command_Toggle EngageAircraftCommand() => new()
    {
        groupable = false,
        defaultLabel = "GD_AirDefense".Translate(),
        defaultDesc = "GD_AirDefenseDesc".Translate(),
        icon = ContentFinder<Texture2D>.Get("UI/Icons/GD_InterceptMissile"),
        isActive = () => Control.EngageAircraft,
        toggleAction = () => { if (Owned) Control.EngageAircraft = !Control.EngageAircraft; }
    };

    private Command_Toggle EscortCommand() => new()
    {
        groupable = false,
        defaultLabel = "GD_Escort".Translate(),
        defaultDesc = "GD_EscortDesc".Translate(),
        icon = ContentFinder<Texture2D>.Get("UI/Icons/GD_WarningSat"),
        isActive = () => Control.Escort,
        toggleAction = () =>
        {
            if (Owned) Control.Escort = !Control.Escort;
        }
    };

    private Command_Action DefenseCommand(bool mode)
    {
        return new Command_Action
        {
            groupable = false,
            defaultLabel = mode ? "GD_ModeButton".Translate(ModeLabel) : "GD_ScopeButton".Translate(ScopeLabel),
            defaultDesc = (mode ? "GD_ModeDesc" : "GD_ScopeDesc").Translate(Label),
            icon = ContentFinder<Texture2D>.Get(mode ? def.texture : "UI/Icons/GD_WarningSat"),
            action = () => OpenDefenseMenu(mode)
        };
    }

    private void OpenDefenseMenu(bool mode)
    {
        var options = new List<FloatMenuOption>();
        if (mode)
        {
            foreach (var value in Enum.GetValues<FireMode>())
                options.Add(new FloatMenuOption(("GD_Mode" + value + "Option").Translate(),
                    () => Configure(value, Control.Scope)));
        }
        else
        {
            foreach (var value in Enum.GetValues<DefenseScope>())
                options.Add(new FloatMenuOption(("GD_Scope" + value + "Option").Translate(),
                    () => Configure(Control.Mode, value)));
        }
        Find.WindowStack.Add(new FloatMenu(options, Label));
    }

    private void Configure(FireMode mode, DefenseScope scope)
    {
        if (Destroyed || !Spawned || Faction != Faction.OfPlayer ||
            (mode == Control.Mode && scope == Control.Scope)) return;
        Control.Cancel();
        Control.Mode = mode;
        Control.Scope = scope;
    }
}
