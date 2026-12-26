using System;
using System.Reflection;
using IRBM;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace GoldenDome;

// Optional adapters. No dependency on a specific workshop assembly name.
internal static class AirContacts
{
    private const string LostLock = "IRBM_AA_LostLock.";
    internal static readonly Type Swarm = FindType("LDR_Air.WorldObject_AircraftSwarm");
    private static readonly Type Bomber = FindType("YQYIRBMpack.WorldObject_StrategicBomber");
    private static readonly Type Ordnance = FindType("LDR_Air.WorldObject_AirOrdnance");
    private static readonly FieldInfo Kind = Swarm?.GetField("kindDef"), Count = Swarm?.GetField("swarmCount");
    private static readonly FieldInfo Vehicle = Bomber?.GetField("airVehicleDef");
    private static readonly Type State = FindType(LostLock + "LostLockState");
    private static readonly FieldInfo Lost = State?.GetField("lost"), External = State?.GetField("externalTarget");
    private static readonly Func<WorldObject, object> LockState =
        Getter<Func<WorldObject, object>>(LostLock + "LostLockStates", "TryGet", State, typeof(WorldObject));
    private static readonly Func<WorldObject, bool> Decoy =
        Getter<Func<WorldObject, bool>>(LostLock + "DecoyOverhaul", "IsBoundToDecoy", typeof(bool), typeof(WorldObject));
    private static readonly Lookup SwarmTarget = Registry("LDR_Air_IRBM.SwarmAntiAirRegistry", typeof(WorldObject));
    private static readonly Lookup BomberTarget = Registry("YQYIRBMpack.BomberAntiAirRegistry", Bomber);
    private delegate bool Lookup(WorldObject_Missile missile, out WorldObject target);
    private delegate bool TypedLookup<T>(WorldObject_Missile missile, out T target) where T : WorldObject;

    internal static bool CanEscort => (Swarm != null && SwarmTarget != null) || (Bomber != null && BomberTarget != null);

    private static readonly MethodInfo Loss = Swarm?.GetMethod("TakeSwarmLoss", new[] { typeof(int) });
    private static readonly MethodInfo Gone = Swarm?.Assembly.GetType("LDR_Air.AirRaidDirectorUtility")
        ?.GetMethod("NotifySquadronGone", new[] { Swarm, typeof(string) });
    private static readonly PropertyInfo Ai = Swarm?.GetProperty("IsAi");
    private static readonly MethodInfo Report = Bomber?.Assembly.GetType("YQYIRBMpack.ReconMissionRegistry")
        ?.GetMethod("ReportShotDown", new[] { Bomber, typeof(Faction) });
    internal static bool CanAim => CanEngage || Bomber != null;
    internal static bool CanEngage => Loss?.ReturnType == typeof(bool) && Count?.FieldType == typeof(int);
    internal static int Size(WorldObject obj) => IsSwarm(obj) && Count?.GetValue(obj) is int size ? size : 0;
    internal static bool IsFlight(WorldObject obj) => CanEngage && Size(obj) > 0;
    internal static bool IsAircraft(WorldObject obj) => IsFlight(obj) || IsBomber(obj);
    internal static bool HostileFlight(WorldObject obj, Faction player) => IsFlight(obj) &&
        obj.Faction != null && obj.Faction != player && obj.Faction.HostileTo(player);

    internal static bool TakeLoss(WorldObject obj)
    {
        if (!IsFlight(obj)) return false;
        bool alive = (bool)Loss.Invoke(obj, new object[] { 1 });
        return !alive;
    }

    internal static void HitFlight(WorldObject obj, bool manual = false)
    {
        if (!IsAircraft(obj) || !obj.Spawned || obj.Destroyed || (!manual && !HostileFlight(obj, Faction.OfPlayer))) return;
        try
        {
            string name = obj.Label;
            if (IsBomber(obj))
            {
                try { Report?.Invoke(null, new object[] { obj, Faction.OfPlayer }); }
                finally { if (!obj.Destroyed && obj.Spawned) obj.Destroy(); }
                Messages.Message("GD_BomberDown".Translate(name), MessageTypeDefOf.NeutralEvent, false);
                return;
            }
            bool gone = TakeLoss(obj);
            if (gone)
            {
                try
                {
                    if (Ai?.GetValue(obj) is true)
                        Gone?.Invoke(null, new object[] { obj, "LDR_AIR_AA_SquadronGoneReason".Translate().ToString() });
                }
                finally { if (!obj.Destroyed && obj.Spawned) obj.Destroy(); }
            }
            Messages.Message("GD_AirHit".Translate(name, Size(obj)), manual ? MessageTypeDefOf.NeutralEvent : MessageTypeDefOf.PositiveEvent, false);
        }
        catch (Exception ex)
        {
            Log.WarningOnce("[GoldenDome] Aircraft loss handling failed: " + ex, 7130090);
        }
    }

    private static Type FindType(string name)
    {
        foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
        {
            if (assembly.IsDynamic) continue;
            try
            {
                var type = assembly.GetType(name, false);
                if (type != null) return type;
            }
            catch (Exception) { /* Unrelated optional assembly with missing dependencies. */ }
        }
        return null;
    }

    private static T Getter<T>(string typeName, string name, Type result, params Type[] args) where T : Delegate
    {
        if (result == null) return null;
        try
        {
            var method = FindType(typeName)?.GetMethod(name, BindingFlags.Static | BindingFlags.Public, null, args, null);
            return method?.ReturnType == result ? method.CreateDelegate<T>() : null;
        }
        catch (Exception ex)
        {
            Log.WarningOnce("[GoldenDome] Optional tracking hook unavailable: " + ex.Message, 7130080);
            return null;
        }
    }

    private static Lookup Registry(string name, Type targetType)
    {
        if (targetType == null || FindType(name) == null) return null;
        try
        {
            return (Lookup)typeof(AirContacts).GetMethod(nameof(Bind), BindingFlags.Static | BindingFlags.NonPublic)
                .MakeGenericMethod(targetType).Invoke(null, new object[] { name });
        }
        catch (Exception ex)
        {
            Log.WarningOnce("[GoldenDome] Optional escort registry unavailable: " + ex.Message, 7130081);
            return null;
        }
    }

    private static Lookup Bind<T>(string name) where T : WorldObject
    {
        var get = Getter<TypedLookup<T>>(name, "TryGetTarget", typeof(bool),
            typeof(WorldObject_Missile), typeof(T).MakeByRefType());
        if (get == null) return null;
        return (WorldObject_Missile missile, out WorldObject target) =>
        {
            bool found = get(missile, out var value);
            target = value;
            return found;
        };
    }

    private static bool IsSwarm(WorldObject obj) => Swarm?.IsInstanceOfType(obj) == true;
    private static bool IsBomber(WorldObject obj) => Bomber?.IsInstanceOfType(obj) == true;
    internal static bool Visible(WorldObject obj) => IsSwarm(obj) || IsBomber(obj) ||
        Ordnance?.IsInstanceOfType(obj) == true;

    internal static string Describe(WorldObject obj)
    {
        try
        {
            if (IsSwarm(obj))
            {
                var model = (Kind?.GetValue(obj) as Def)?.label ?? obj.Label;
                return "GD_Swarm".Translate(model, Count?.GetValue(obj)?.ToString() ?? "?");
            }
            if (IsBomber(obj)) return "GD_Bomber".Translate((Vehicle?.GetValue(obj) as Def)?.label ?? obj.Label);
            return "GD_AirOrdnance".Translate(obj.Label);
        }
        catch (Exception ex)
        {
            Log.WarningOnce("[GoldenDome] Air contact details unavailable: " + ex.Message, 7130082);
            return obj.Label;
        }
    }

    private static readonly MethodInfo BindSwarm = FindType("LDR_Air_IRBM.SwarmAntiAirRegistry")
        ?.GetMethod("Bind", new[] { typeof(WorldObject_Missile), typeof(WorldObject) });
    private static readonly MethodInfo BindBomber = Bomber == null ? null : FindType("YQYIRBMpack.BomberAntiAirRegistry")
        ?.GetMethod("Bind", new[] { typeof(WorldObject_Missile), Bomber });

    internal static bool CanGuide(WorldObject target) =>
        (IsFlight(target) && BindSwarm != null && SwarmTarget != null) ||
        (IsBomber(target) && BindBomber != null && BomberTarget != null);

    internal static bool Guide(WorldObject_Missile missile, WorldObject target)
    {
        if (!CanGuide(target)) return false;
        try
        {
            (IsBomber(target) ? BindBomber : BindSwarm).Invoke(null, new object[] { missile, target });
            // A decoy can take over inside the registry's Bind postfix. The round has launched.
            return Decoy?.Invoke(missile) == true || CurrentAircraft(missile) == target;
        }
        catch (Exception ex)
        {
            Log.WarningOnce("[GoldenDome] Aircraft guidance unavailable: " + ex.Message, 7130097);
            return false;
        }
    }

    internal static WorldObject TrackedAircraft(WorldObject_Missile missile)
    {
        if (!missile.isAntiAir) return null;
        try
        {
            var target = CurrentAircraft(missile);
            return target is { Destroyed: false, Spawned: true } ? target : null;
        }
        catch (Exception ex)
        {
            Log.WarningOnce("[GoldenDome] Cannot resolve aircraft guidance: " + ex.Message, 7130098);
            return null;
        }
    }

    internal static bool StillTracking(WorldObject_Missile missile, WorldObject expected)
    {
        try
        {
            return ActiveTarget(missile, expected) == expected;
        }
        catch (Exception ex)
        {
            Log.WarningOnce("[GoldenDome] Cannot read optional lock status: " + ex.Message, 7130096);
            return true;
        }
    }

    // Overhaul can leave both native fields intact. Bombers may only be in the registry.
    private static WorldObject ActiveTarget(WorldObject_Missile missile, WorldObject fallback)
    {
        if (Decoy?.Invoke(missile) == true) return null;
        var state = LockState?.Invoke(missile);
        if (state != null && Lost?.GetValue(state) is true) return null;
        var target = state == null ? null : External?.GetValue(state) as WorldObject;
        if (target == null && !(SwarmTarget != null && SwarmTarget(missile, out target)) &&
            !(BomberTarget != null && BomberTarget(missile, out target))) return fallback;
        return target;
    }

    private static WorldObject CurrentAircraft(WorldObject_Missile missile)
    {
        var target = ActiveTarget(missile, null);
        return IsSwarm(target) || IsBomber(target) ? target : null;
    }

    internal static bool ThreatensPlayer(WorldObject_Missile missile, Faction player)
    {
        if (!CanEscort || !missile.isAntiAir || missile.Faction == player) return false;
        try
        {
            var target = CurrentAircraft(missile);
            return target != null && !target.Destroyed && target.Spawned &&
                target.Faction == player && target.Tile.Valid && target.Tile.Layer == missile.Tile.Layer;
        }
        catch (Exception ex)
        {
            Log.WarningOnce("[GoldenDome] Cannot verify escort target: " + ex.Message, 7130083);
            return false;
        }
    }
}
