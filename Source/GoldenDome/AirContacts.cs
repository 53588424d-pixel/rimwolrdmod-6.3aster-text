using System;
using System.Reflection;
using IRBM;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace GoldenDome;

// Read-only optional adapters. No dependency on a specific workshop assembly name.
internal static class AirContacts
{
    private const string LostLock = "IRBM_AA_LostLock.";
    private static readonly Type Swarm = FindType("LDR_Air.WorldObject_AircraftSwarm");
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

    private static WorldObject CurrentAircraft(WorldObject_Missile missile)
    {
        if (Decoy?.Invoke(missile) == true) return null;
        var state = LockState?.Invoke(missile);
        if (state != null && Lost?.GetValue(state) is true) return null;
        var target = state == null ? null : External?.GetValue(state) as WorldObject;
        if (target == null && !(SwarmTarget != null && SwarmTarget(missile, out target)) &&
            !(BomberTarget != null && BomberTarget(missile, out target))) return null;
        return IsSwarm(target) || IsBomber(target) ? target : null;
    }

    internal static bool ThreatensPlayer(WorldObject_Missile missile, Faction player)
    {
        if (!CanEscort || !missile.isAntiAir || missile.Faction == player ||
            missile.targetMissile != null || missile.targetSatellite != null) return false;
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
