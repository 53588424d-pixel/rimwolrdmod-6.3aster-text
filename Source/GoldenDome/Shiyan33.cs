using System;
using IRBM;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace GoldenDome;

public sealed partial class OrbitalSatellite
{
    private bool IsShiyan => def?.defName == "GD_Shiyan33_Object";
    private int missileReadyAt, satelliteReadyAt;

    public override void ExposeData()
    {
        base.ExposeData();
        if (!IsShiyan) return;
        Scribe_Values.Look(ref missileReadyAt, "gdMissileReadyAt", 0);
        Scribe_Values.Look(ref satelliteReadyAt, "gdSatelliteReadyAt", 0);
    }

    internal int Remaining(bool satellite, int now) =>
        Math.Max(0, (satellite ? satelliteReadyAt : missileReadyAt) - now);

    internal void BeginCooldown(bool satellite, int now)
    {
        if (satellite) satelliteReadyAt = now + 3 * GenDate.TicksPerDay;
        else missileReadyAt = now + 12 * GenDate.TicksPerHour;
    }

    private string WeaponState(bool satellite)
    {
        int ticks = Remaining(satellite, Find.TickManager.TicksGame);
        return ticks == 0 ? "GD_Ready".Translate().ToString() :
            "GD_Reloading".Translate(ticks.ToStringTicksToPeriod()).ToString();
    }

    private string WeaponStatus() =>
        "\n" + "GD_WeaponStatus".Translate(WeaponState(false), WeaponState(true)).ToString();

    private Command_Action WeaponCommand(bool satellite)
    {
        string key = satellite ? "GD_InterceptSatellite" : "GD_InterceptMissile";
        var command = new Command_Action
        {
            groupable = false,
            defaultLabel = key.Translate(),
            defaultDesc = (key + "Desc").Translate(Label),
            icon = ContentFinder<Texture2D>.Get("UI/Icons/" + key),
            action = () => BeginSelection(satellite)
        };
        if (Remaining(satellite, Find.TickManager.TicksGame) > 0) command.Disable(WeaponState(satellite));
        return command;
    }

    private bool Available(bool satellite) => IsShiyan && !Destroyed && Spawned
        && Faction == Faction.OfPlayer && Remaining(satellite, Find.TickManager.TicksGame) == 0;

    private void BeginSelection(bool satellite)
    {
        if (!Available(satellite)) return;
        Find.WorldTargeter.BeginTargeting(
            info => Fire(info.WorldObject, satellite), canTargetTiles: false,
            onUpdate: () =>
            {
                if (Available(satellite)) DrawCoverage(satellite);
                else Find.WorldTargeter.StopTargeting();
            },
            extraLabelGetter: info =>
            {
                var obj = info.WorldObject;
                string error = Reject(obj, satellite);
                return error != null ? error.Translate() : "GD_InRange".Translate(obj.Label);
            }, showCancelButton: true);
    }

    internal static bool Matches(WorldObject target, bool satellite) =>
        satellite ? target is WorldObject_Satellite : target is WorldObject_Missile;

    private string Reject(WorldObject target, bool satellite)
    {
        if (!Available(satellite)) return "GD_Unavailable";
        if (!Matches(target, satellite)) return satellite ? "GD_PickSatellite" : "GD_PickMissile";
        if (target.Destroyed || !target.Spawned) return "GD_LostContact";
        if (target.Faction == null || !target.Faction.HostileTo(Faction)) return "GD_NotHostile";
        if (!Tile.Valid || !target.Tile.Valid || Tile.Layer != target.Tile.Layer) return "GD_OutOfRange";
        Vector3 origin = Tile.Layer.Origin;
        if (!OrbitMath.Covers(((WorldObject)this).DrawPos - origin, target.DrawPos - origin, satellite)) return "GD_OutOfRange";
        if (!satellite && Find.World.GetComponent<InterceptorIndex>().Count((WorldObject_Missile)target) > 0)
            return "GD_AlreadyEngaged";
        return null;
    }

    private bool Fire(WorldObject target, bool satellite)
    {
        string error = Reject(target, satellite);
        if (error != null)
        {
            Messages.Message(error.Translate(), MessageTypeDefOf.RejectInput, false);
            return !Available(satellite);
        }
        int now = Find.TickManager.TicksGame;
        if (!satellite)
        {
            KineticInterceptor.Launch(this, (WorldObject_Missile)target);
            BeginCooldown(false, now);
            Messages.Message("GD_Launched".Translate(Label, target.Label), this, MessageTypeDefOf.NeutralEvent);
            return true;
        }

        BeginCooldown(true, now);
        string name = target.Label;
        if (!OrbitMath.SatelliteHit(Rand.Value))
            Messages.Message("GD_SatMiss".Translate(Label, name), target, MessageTypeDefOf.NegativeEvent);
        else if (target is not CombatGroup group || !group.AbsorbHit())
        {
            target.Destroy();
            Messages.Message("GD_SatHit".Translate(Label, name), this, MessageTypeDefOf.PositiveEvent);
        }
        return true;
    }

    // Small circle on the sphere. The signed cosine must stay negative for the 60% cap.
    private void DrawCoverage(bool satellite)
    {
        if (!Tile.Valid) return;
        var layer = Tile.Layer;
        Vector3 n = (((WorldObject)this).DrawPos - layer.Origin).normalized;
        if (n == Vector3.zero) return;
        Vector3 x = Vector3.Cross(n, Mathf.Abs(n.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
        Vector3 y = Vector3.Cross(n, x);
        float c = OrbitMath.CapCos(satellite);
        float r = layer.Radius * 1.001f;
        Vector3 center = layer.Origin + n * (r * c);
        float radius = r * Mathf.Sqrt(1f - c * c);
        const int edges = 128;
        Vector3 previous = center + x * radius;
        for (int i = 1; i <= edges; i++)
        {
            float a = i * (2f * Mathf.PI / edges);
            Vector3 next = center + (x * Mathf.Cos(a) + y * Mathf.Sin(a)) * radius;
            GenDraw.DrawWorldLineBetween(previous, next, 1.6f);
            previous = next;
        }
    }
}
