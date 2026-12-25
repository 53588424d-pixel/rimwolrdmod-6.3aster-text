using System;
using System.Collections.Generic;
using HarmonyLib;
using IRBM;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace GoldenDome;

[StaticConstructorOnStartup]
internal static class WarningPatch
{
    internal static bool Ready { get; private set; }

    static WarningPatch()
    {
        try
        {
            var target = AccessTools.DeclaredMethod(typeof(RadarUtility), "IsMissileDetected",
                new[] { typeof(WorldObject_Missile), typeof(int).MakeByRefType() });
            if (target?.ReturnType != typeof(bool))
                throw new MissingMethodException("IRBM radar signature changed");
            new Harmony("goldendome.irbm.patch").Patch(target,
                postfix: new HarmonyMethod(typeof(WarningNetwork), nameof(WarningNetwork.Detect)));
            Ready = true;
            Log.Message("[GoldenDome] Global early warning installed.");
        }
        catch (Exception error)
        {
            Log.WarningOnce("[GoldenDome] Early warning disabled. " + error, 7130062);
        }
    }
}

public sealed class WarningNetwork : WorldComponent
{
    // Transient, scoped to one world. Check ownership at query time in case it changes.
    private readonly List<OrbitalSatellite> sources = new();

    public WarningNetwork(World world) : base(world) { }

    public override void FinalizeInit(bool fromLoad)
    {
        base.FinalizeInit(fromLoad);
        sources.Clear();
        foreach (var obj in world.worldObjects.AllWorldObjects)
            if (obj is OrbitalSatellite sat) Register(sat);
    }

    internal void Register(OrbitalSatellite sat)
    {
        if (sat.IsWarning && !sources.Contains(sat)) sources.Add(sat);
    }

    internal void Unregister(OrbitalSatellite sat) => sources.Remove(sat);

    internal bool Online(Faction player)
    {
        if (player == null) return false;
        foreach (var sat in sources)
            if (!sat.Destroyed && sat.Faction == player && world.worldObjects.Contains(sat)) return true;
        return false;
    }

    public static void Detect(WorldObject_Missile __0, ref int __1, ref bool __result)
    {
        if (__0 == null || (__result && __1 >= 2)) return;
        var world = Find.World;
        if (world?.factionManager == null || world.worldObjects == null) return;
        world.GetComponent<WarningNetwork>()?.Apply(__0, Faction.OfPlayer, ref __1, ref __result);
    }

    internal void Apply(WorldObject_Missile missile, Faction player, ref int level, ref bool detected)
    {
        if (missile.Destroyed || missile.Faction == player || !Online(player)
            || !world.worldObjects.Contains(missile)) return;
        level = Math.Max(level, 2);
        detected = true;
    }

    // Snapshot only on demand. Never serialize or periodically poll a second target list.
    internal IEnumerable<WorldObject> Targets()
    {
        foreach (var obj in world.worldObjects.AllWorldObjects)
            if (!obj.Destroyed && (obj is WorldObject_Missile or WorldObject_Satellite or KineticInterceptor || AirContacts.Visible(obj)))
                yield return obj;
    }

    internal void ShowTargets()
    {
        if (!WarningPatch.Ready || !Online(Faction.OfPlayer)) return;
        var missiles = new List<FloatMenuOption>();
        var satellites = new List<FloatMenuOption>();
        var aircraft = new List<FloatMenuOption>();
        foreach (var obj in Targets())
        {
            if (AirContacts.Visible(obj))
            {
                string side = obj.Faction == Faction.OfPlayer ? "GD_AirFriendly" :
                    obj.Faction?.HostileTo(Faction.OfPlayer) == true ? "GD_AirHostile" : "GD_AirNeutral";
                string air = $"{side.Translate()} · {AirContacts.Describe(obj)} #{obj.ID}";
                if (obj.Faction != null) air += " · " + obj.Faction.Name;
                aircraft.Add(new FloatMenuOption(air, () => Locate(obj)));
                continue;
            }
            var name = obj is WorldObject_Missile m ? $"{m.FullDisplayName} #{m.ID}" : obj.Label;
            if (obj.Faction != null) name += " · " + obj.Faction.Name;
            bool missile = obj is WorldObject_Missile or KineticInterceptor;
            var label = (missile ? "GD_TrackMissile" : "GD_TrackSatellite").Translate(name);
            (missile ? missiles : satellites).Add(new FloatMenuOption(label, () => Locate(obj)));
        }
        string title = "GD_TrackCount".Translate(missiles.Count, satellites.Count);
        if (aircraft.Count > 0)
        {
            title += " · " + "GD_AirCount".Translate(aircraft.Count);
            aircraft.Sort((a, b) => string.Compare(a.Label, b.Label, StringComparison.CurrentCulture));
            missiles.AddRange(aircraft);
        }
        missiles.AddRange(satellites);
        Find.WindowStack.Add(new FloatMenu(missiles, title));
    }

    private void Locate(WorldObject obj)
    {
        if (world != Find.World || !Online(Faction.OfPlayer) || obj.Destroyed || !world.worldObjects.Contains(obj))
        {
            Messages.Message("GD_TrackLost".Translate(), MessageTypeDefOf.RejectInput);
            return;
        }
        // CameraJumper.TryJump uses Tile, which can still be the launch site.
        CameraJumper.TryShowWorld();
        CameraJumper.TrySelect(new GlobalTargetInfo(obj));
        Find.WorldCameraDriver.JumpTo(obj.DrawPos);
    }
}
