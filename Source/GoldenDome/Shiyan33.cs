using System;
using IRBM;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace GoldenDome;

public sealed partial class OrbitalSatellite
{
    private bool IsShiyan => def?.defName is "GD_Shiyan33_Object" or "GD_SyncShiyan33_Object";
    private int missileSpent, missileReadyAt, satelliteReadyAt;

    // Only an empty magazine has a deadline. Older saves have no spent count.
    internal int MissileRounds(int now)
    {
        missileSpent = Math.Clamp(missileSpent, 0, FireControl.PackSize);
        if (missileSpent == FireControl.PackSize && now >= missileReadyAt) missileSpent = 0;
        if (missileSpent < FireControl.PackSize) missileReadyAt = 0;
        return FireControl.PackSize - missileSpent;
    }

    internal int Remaining(bool satellite, int now)
    {
        if (satellite) return Math.Max(0, satelliteReadyAt - now);
        return MissileRounds(now) == 0 ? missileReadyAt - now : 0;
    }

    internal void RecordShot(bool satellite, int now)
    {
        if (Remaining(satellite, now) > 0) return;
        if (satellite) satelliteReadyAt = now + 3 * GenDate.TicksPerDay;
        else if (++missileSpent == FireControl.PackSize) missileReadyAt = now + FireControl.Reload;
    }

    private string WeaponState(bool satellite)
    {
        int now = Find.TickManager.TicksGame;
        int ticks = Remaining(satellite, now);
        if (!satellite)
        {
            string stock = "GD_ShiyanRounds".Translate(FireControl.PackSize - missileSpent, FireControl.PackSize);
            return ticks == 0 ? stock : stock + " · " + "GD_PackReload".Translate(ticks.ToStringTicksToPeriod());
        }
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
            defaultLabel = (!satellite && AirContacts.CanAim ? "GD_ManualAir" : key).Translate(),
            defaultDesc = (key + "Desc").Translate(Label) + (satellite ? "" : "\n" + WeaponState(false)),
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
                if (Available(satellite)) OrbitMath.DrawRing(this, OrbitMath.CapCos(satellite));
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
        satellite ? target is WorldObject_Satellite : target is WorldObject_Missile || AirContacts.IsAircraft(target);

    private string Reject(WorldObject target, bool satellite)
    {
        if (!Available(satellite)) return "GD_Unavailable";
        if (!Matches(target, satellite)) return satellite ? "GD_PickSatellite" : AirContacts.CanAim ? "GD_PickAir" : "GD_PickMissile";
        if (target.Destroyed || !target.Spawned) return "GD_LostContact";
        if (target == this) return "GD_SelfTarget";
        if (!Tile.Valid || !target.Tile.Valid || Tile.Layer != target.Tile.Layer) return "GD_OutOfRange";
        Vector3 origin = Tile.Layer.Origin;
        if (!OrbitMath.Covers(((WorldObject)this).DrawPos - origin, target.DrawPos - origin, satellite)) return "GD_OutOfRange";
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
            KineticInterceptor.Launch(this, target);
            RecordShot(false, now);
            Messages.Message("GD_Launched".Translate(Label, target.Label), this, MessageTypeDefOf.NeutralEvent);
            return true;
        }

        RecordShot(true, now);
        string name = target.Label;
        if (!OrbitMath.SatelliteHit(Rand.Value))
            Messages.Message("GD_SatMiss".Translate(Label, name), target, MessageTypeDefOf.NegativeEvent);
        else if (!DamagePatches.Damage(target))
        {
            target.Destroy();
            Messages.Message("GD_SatHit".Translate(Label, name), this, MessageTypeDefOf.PositiveEvent);
        }
        return true;
    }
}
