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

    private string StrikeBlock()
    {
        int now = Find.TickManager.TicksGame;
        int delay = Control.StrikeDelay(now);
        if (delay > 0) return "GD_Reloading".Translate(delay.ToStringTicksToPeriod());
        Control.Sync(DomeMod.Balanced, now);
        if (Control.Stock(remaining, now) == 0) return "GD_GroundEmpty".Translate();
        return null;
    }

    private string StrikeStatus() =>
        "GD_GroundStatus".Translate(StrikeLabel(Control.StrikeMode), StrikeBlock() ?? "GD_Ready".Translate().ToString());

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
        string reason = StrikeBlock();
        if (reason != null) command.Disable(reason);
        return command;
    }

    private static bool LoadedMap(Map map) => map != null && Find.Maps.Contains(map) &&
        !map.IsPocketMap && map.Parent != null && map.Parent.Map == map;

    private static TaggedString MapLabel(Map map) =>
        "GD_GroundMap".Translate(map.Parent.Label, map.Tile.tileId, map.uniqueID);

    private static Map StrikeMap(GlobalTargetInfo target)
    {
        if (!target.IsValid) return null;
        var parent = target.WorldObject as MapParent;
        if (parent == null && target.Tile.Valid) parent = Find.WorldObjects.MapParentAt(target.Tile);
        return parent != null && parent.HasMap && LoadedMap(parent.Map) ? parent.Map : null;
    }

    private void ChooseStrikeMap()
    {
        var mode = Control.StrikeMode;
        if (!Owned || StrikeBlock() != null) return;
        Find.WorldTargeter.BeginTargeting(target =>
        {
            if (!Owned || Control.StrikeMode != mode)
            {
                RejectStrike();
                return true;
            }
            var map = StrikeMap(target);
            if (map == null)
            {
                Messages.Message("GD_GroundNoMap".Translate(), MessageTypeDefOf.RejectInput, false);
                return false;
            }
            AimStrike(map, mode);
            return true;
        }, canTargetTiles: true, extraLabelGetter: target =>
        {
            var map = StrikeMap(target);
            return map == null ? "GD_GroundChoose".Translate(StrikeLabel(mode))
                : MapLabel(map);
        }, showCancelButton: true);
    }

    private bool StrikeAvailable(Map map, GroundWeapon mode) =>
        Owned && Control.StrikeMode == mode && LoadedMap(map) && Find.CurrentMap == map;

    private void AimStrike(Map map, GroundWeapon mode)
    {
        CameraJumper.TryJump(new GlobalTargetInfo(map.Center, map));
        float radius = StrikeRadius(mode);
        string hint = "GD_GroundAim".Translate(StrikeLabel(mode), radius);
        var color = mode == GroundWeapon.Kinetic ? new Color(1f, 0.38f, 0.12f) : Color.cyan;
        bool InsideMap(IntVec3 cell) => cell.InBounds(map);
        bool Valid(LocalTargetInfo info) => info.IsValid &&
            StrikeAvailable(map, mode) && info.Cell.InBounds(map);

        Find.Targeter.BeginTargeting(TargetingParameters.ForCell(),
            action: info =>
            {
                var cell = info.Cell;
                string question = "GD_GroundConfirm".Translate(StrikeLabel(mode), MapLabel(map).ToString(),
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
        if (!StrikeAvailable(map, mode) || !center.InBounds(map))
        {
            RejectStrike();
            return;
        }
        // Automatic defense may have used the last round while the player was aiming.
        string reason = StrikeBlock();
        if (reason != null)
        {
            Messages.Message(reason, MessageTypeDefOf.RejectInput);
            return;
        }
        if (!Control.TryStrike(mode, remaining, Find.TickManager.TicksGame))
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
