using System.Collections.Generic;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace GoldenDome;

public sealed partial class CombatGroup
{
    private const int ImpactDamage = 300, BeamTicks = 600;
    private const string BeamTargeter = "OrbitalTargeterPowerBeam";

    private static string StrikeLabel(GroundWeapon mode) =>
        (mode == GroundWeapon.Kinetic ? "GD_GroundKinetic" : "GD_GroundBeam").Translate().ToString();

    private static float StrikeRadius(GroundWeapon mode) =>
        mode == GroundWeapon.Kinetic ? FireControl.KineticRadius : PowerBeam.Radius;

    private string StrikeStatus()
    {
        int delay = Control.StrikeDelay(Find.TickManager.TicksGame);
        return "GD_GroundStatus".Translate(StrikeLabel(Control.StrikeMode), delay == 0
            ? "GD_Ready".Translate().ToString()
            : "GD_Reloading".Translate(delay.ToStringTicksToPeriod()).ToString());
    }

    private Command_Action StrikeModeCommand()
    {
        bool kinetic = Control.StrikeMode == GroundWeapon.Kinetic;
        var targeter = DefDatabase<ThingDef>.GetNamedSilentFail(kinetic ? "OrbitalTargeterBombardment" : BeamTargeter);
        return new Command_Action
        {
            groupable = false,
            defaultLabel = "GD_GroundMode".Translate(StrikeLabel(Control.StrikeMode)),
            defaultDesc = "GD_GroundSwitch".Translate(ImpactDamage, BeamTicks),
            icon = targeter?.uiIcon ?? ContentFinder<Texture2D>.Get(def.texture),
            action = () =>
            {
                if (Owned) Control.StrikeMode = kinetic ? GroundWeapon.OrbitalLaser : GroundWeapon.Kinetic;
            }
        };
    }

    private Command_Action GroundStrikeCommand()
    {
        var command = new Command_Action
        {
            groupable = false,
            defaultLabel = "GD_GroundStrike".Translate(),
            defaultDesc = "GD_GroundDesc".Translate(Label, StrikeLabel(Control.StrikeMode), StrikeRadius(Control.StrikeMode)),
            icon = ContentFinder<Texture2D>.Get(def.texture),
            action = ChooseStrikeMap
        };
        int delay = Control.StrikeDelay(Find.TickManager.TicksGame);
        if (delay > 0) command.Disable("GD_Reloading".Translate(delay.ToStringTicksToPeriod()));
        return command;
    }

    private static bool LoadedMap(Map map) => map != null && Find.Maps.Contains(map) &&
        !map.IsPocketMap && map.Parent != null && map.Parent.Map == map;

    private static string MapLabel(Map map) =>
        "GD_GroundMap".Translate(map.Parent.Label, map.Tile.tileId, map.uniqueID);

    private void ChooseStrikeMap()
    {
        var mode = Control.StrikeMode;
        if (!Owned || !Control.CanStrike(mode, Find.TickManager.TicksGame)) return;
        var options = new List<FloatMenuOption>();
        foreach (var map in Find.Maps)
        {
            if (!LoadedMap(map)) continue;
            options.Add(new FloatMenuOption(MapLabel(map), () => AimStrike(map, mode)));
        }
        if (options.Count == 0)
        {
            Messages.Message("GD_GroundNoMap".Translate(), MessageTypeDefOf.RejectInput);
            return;
        }
        Find.WindowStack.Add(new FloatMenu(options, "GD_GroundChoose".Translate(StrikeLabel(mode))));
    }

    private bool StrikeAvailable(Map map, GroundWeapon mode) =>
        Owned && Control.CanStrike(mode, Find.TickManager.TicksGame) && LoadedMap(map);

    private void AimStrike(Map map, GroundWeapon mode)
    {
        if (!StrikeAvailable(map, mode))
        {
            RejectStrike();
            return;
        }
        CameraJumper.TryJump(new GlobalTargetInfo(map.Center, map));
        float radius = StrikeRadius(mode);
        string hint = "GD_GroundAim".Translate(StrikeLabel(mode), radius);
        var color = mode == GroundWeapon.Kinetic ? new Color(1f, 0.38f, 0.12f) : Color.cyan;
        bool InsideMap(IntVec3 cell) => cell.InBounds(map);
        bool Valid(LocalTargetInfo info) => info.IsValid && Find.CurrentMap == map &&
            StrikeAvailable(map, mode) && info.Cell.InBounds(map);

        Find.Targeter.BeginTargeting(TargetingParameters.ForCell(),
            action: info =>
            {
                var cell = info.Cell;
                string question = "GD_GroundConfirm".Translate(StrikeLabel(mode), MapLabel(map),
                    $"({cell.x}, {cell.z})", radius);
                Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation(question,
                    () => ExecuteStrike(map, cell, mode), destructive: true));
            },
            highlightAction: info =>
            {
                if (!Valid(info)) return;
                GenDraw.DrawTargetHighlight(info);
                GenDraw.DrawRadiusRing(info.Cell, radius, color, InsideMap);
            },
            targetValidator: Valid,
            onGuiAction: info =>
            {
                if (Valid(info)) Widgets.MouseAttachedLabel(hint);
            });
    }

    private static void RejectStrike() =>
        Messages.Message("GD_GroundInvalid".Translate(), MessageTypeDefOf.RejectInput);

    private void ExecuteStrike(Map map, IntVec3 center, GroundWeapon mode)
    {
        // Map selection, aiming and confirmation can be separated by simulation ticks.
        if (!StrikeAvailable(map, mode) || Find.CurrentMap != map || !center.InBounds(map) ||
            !Control.TryStrike(mode, Find.TickManager.TicksGame))
        {
            RejectStrike();
            return;
        }

        // Direct map effects, with no missile or projectile for interception to acquire.
        if (mode == GroundWeapon.OrbitalLaser)
        {
            var beam = (PowerBeam)GenSpawn.Spawn(ThingDefOf.PowerBeam, center, map);
            beam.duration = BeamTicks;
            beam.weaponDef = DefDatabase<ThingDef>.GetNamedSilentFail(BeamTargeter);
            beam.StartStrike();
            return;
        }

        GenExplosion.DoExplosion(center, map, FireControl.KineticRadius, DamageDefOf.Bomb,
            instigator: null, damAmount: ImpactDamage, damageFalloff: true,
            overrideCells: ImpactCells(center, CellRect.WholeMap(map)));
    }

    // An overhead impact uses the entire visible disk even behind walls.
    private static List<IntVec3> ImpactCells(IntVec3 center, CellRect bounds)
    {
        var cells = new List<IntVec3>(GenRadial.NumCellsInRadius(FireControl.KineticRadius));
        foreach (var cell in GenRadial.RadialCellsAround(center, FireControl.KineticRadius, true))
            if (bounds.Contains(cell)) cells.Add(cell);
        return cells;
    }
}
