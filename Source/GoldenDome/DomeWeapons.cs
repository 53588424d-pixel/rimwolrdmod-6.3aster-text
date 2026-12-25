using System.Collections.Generic;
using IRBM;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace GoldenDome;

public sealed partial class CombatGroup
{
    private string WeaponLabel => (Control.Weapon == DomeWeapon.Kinetic ? "GD_Kinetic" : "GD_Laser").Translate().ToString();

    internal bool InRange(WorldObject obj)
    {
        if (!Tile.Valid || !obj.Tile.Valid || Tile.Layer != obj.Tile.Layer) return false;
        Vector3 origin = Tile.Layer.Origin;
        return OrbitMath.Within(((WorldObject)this).DrawPos - origin, obj.DrawPos - origin, OrbitMath.DomeCos);
    }

    private Command_Action WeaponSwitch() => new()
    {
        groupable = false,
        defaultLabel = "GD_WeaponButton".Translate(WeaponLabel),
        defaultDesc = "GD_SwitchInfo".Translate(Label),
        icon = ContentFinder<Texture2D>.Get("UI/Icons/GD_Shiyan33"),
        action = () =>
        {
            if (!Owned) return;
            Control.Cancel();
            Control.Weapon = Control.Weapon == DomeWeapon.Kinetic ? DomeWeapon.Laser : DomeWeapon.Kinetic;
        }
    };

    private bool Owned => !Destroyed && Spawned && Faction == Faction.OfPlayer;
    private bool CanOrder(bool satellite) => Owned && (satellite || Control.Mode == FireMode.Standby);

    private int Delay()
    {
        int now = Find.TickManager.TicksGame;
        Control.Sync(DomeMod.Balanced, now);
        return Control.ManualDelay(remaining, now);
    }

    private Command_Action ManualCommand(bool satellite)
    {
        string key = satellite ? "GD_InterceptSatellite" : "GD_InterceptMissile";
        var cmd = new Command_Action
        {
            groupable = false,
            defaultLabel = (!satellite && AirContacts.CanEngage ? "GD_ManualAir" : key).Translate(),
            defaultDesc = (satellite ? "GD_ManualSat" : AirContacts.CanEngage ? "GD_ManualAirDesc" : "GD_ManualMissile").Translate(Label, WeaponLabel),
            icon = ContentFinder<Texture2D>.Get("UI/Icons/" + key),
            action = () => SelectTarget(satellite)
        };
        int ticks = Delay();
        if (ticks > 0) cmd.Disable("GD_WaitTicks".Translate(ticks));
        return cmd;
    }

    private void SelectTarget(bool satellite)
    {
        if (!CanOrder(satellite) || Delay() > 0) return;
        Find.WorldTargeter.BeginTargeting(info => Order(info.WorldObject, satellite), canTargetTiles: false,
            onUpdate: () =>
            {
                if (CanOrder(satellite)) OrbitMath.DrawRing(this, OrbitMath.DomeCos);
                else Find.WorldTargeter.StopTargeting();
            },
            extraLabelGetter: info =>
            {
                var obj = info.WorldObject;
                string issue = InvalidTarget(obj, satellite);
                return issue != null ? issue.Translate() : "GD_InRange".Translate(obj.Label);
            }, showCancelButton: true);
    }

    private string InvalidTarget(WorldObject obj, bool satellite)
    {
        if (!CanOrder(satellite) || Delay() > 0) return "GD_DomeBusy";
        if (!OrbitalSatellite.Matches(obj, satellite) && (satellite || !AirContacts.IsFlight(obj)))
            return satellite ? "GD_PickSatellite" : AirContacts.CanEngage ? "GD_PickAir" : "GD_PickMissile";
        if (!obj.Spawned || obj.Destroyed) return "GD_LostContact";
        if (obj.Faction == null || !obj.Faction.HostileTo(Faction)) return "GD_NotHostile";
        if (!InRange(obj)) return "GD_OutOfRange";
        if (obj is WorldObject_Missile missile && Find.World.GetComponent<InterceptorIndex>().Count(missile) > 0)
            return "GD_AlreadyEngaged";
        return null;
    }

    private bool Order(WorldObject obj, bool satellite)
    {
        var issue = InvalidTarget(obj, satellite);
        if (issue != null)
        {
            Messages.Message(issue.Translate(), MessageTypeDefOf.RejectInput, false);
            return !CanOrder(satellite);
        }
        if (!Control.Manual(satellite, remaining, Find.TickManager.TicksGame)) return false;
        string name = obj.Label;
        if (Control.Weapon == DomeWeapon.Kinetic)
        {
            KineticInterceptor.Launch(this, obj);
            Messages.Message("GD_Launched".Translate(Label, name), this, MessageTypeDefOf.NeutralEvent);
            return true;
        }
        Flash(obj);
        bool hit = satellite ? OrbitMath.SatelliteHit(Rand.Value) : FireControl.Hit(Rand.Value);
        if (hit && AirContacts.IsFlight(obj))
        {
            AirContacts.HitFlight(obj);
            return true;
        }
        if (hit && obj is CombatGroup group && group.AbsorbHit()) return true;
        if (hit) obj.Destroy();
        Messages.Message((hit ? "GD_LaserHit" : "GD_LaserMiss").Translate(Label, name), this,
            hit ? MessageTypeDefOf.PositiveEvent : MessageTypeDefOf.NeutralEvent);
        return true;
    }

    internal void AutomaticShot(WorldObject missile, Track track)
    {
        if (Control.Weapon == DomeWeapon.Kinetic)
            KineticInterceptor.Launch(this, missile, automatic: true);
        else
        {
            Flash(missile);
            track.Lasers++;
        }
    }

    // Transient world-map effect, separate from the single damage roll.
    private readonly List<(Vector3 start, Vector3 end, int until)> beams = new();
    private static Material glow;
    private void Flash(WorldObject target)
    {
        int now = Find.TickManager.TicksGame;
        for (int i = beams.Count - 1; i >= 0; --i)
            if (beams[i].until <= now) beams.RemoveAt(i);
        beams.Add((((WorldObject)this).DrawPos, target.DrawPos, now + 16));
    }

    public override void Draw()
    {
        base.Draw();
        if (beams.Count == 0 || !Tile.Valid) return;
        int now = Find.TickManager.TicksGame;
        var origin = Tile.Layer.Origin;
        for (int i = beams.Count - 1; i >= 0; i--)
        {
            var beam = beams[i];
            if (beam.until <= now) { beams.RemoveAt(i); continue; }
            glow ??= MaterialPool.MatFrom(GenDraw.LineTexPath, ShaderDatabase.WorldOverlayTransparent,
                new Color(1f, 0.18f, 0.08f, 0.75f), 3589);
            // Follow the globe so a distant target's trace is visible above the surface.
            Vector3 previous = beam.start;
            int steps = Mathf.Clamp(Mathf.CeilToInt(Vector3.Angle(beam.start - origin, beam.end - origin) / 4f), 1, 40);
            for (int j = 1; j <= steps; j++)
            {
                Vector3 point = origin + Vector3.Slerp(beam.start - origin, beam.end - origin, (float)j / steps);
                GenDraw.DrawWorldLineBetween(previous, point, glow, 2f);
                GenDraw.DrawWorldLineBetween(previous, point, 0.55f);
                previous = point;
            }
        }
    }
}
