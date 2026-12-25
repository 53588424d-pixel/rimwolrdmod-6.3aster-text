using System;
using System.Collections.Generic;
using HarmonyLib;
using IRBM;
using RimWorld;
using RimWorld.Planet;
using Verse;
using UnityEngine;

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
            try
            {
                new Harmony("goldendome.irbm.patch").Patch(AccessTools.DeclaredMethod(typeof(WorldObject_Missile), "PostAdd", Type.EmptyTypes),
                    postfix: new HarmonyMethod(typeof(WarningNetwork), nameof(WarningNetwork.TrackLaunch)));
            }
            catch (Exception error) { Log.WarningOnce("[GoldenDome] Flight overlay hook unavailable: " + error, 7130095); }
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
    private readonly List<WorldObject_Missile> paths = new();
    private Material pathMaterial;
    private bool showPaths = true;

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_Values.Look(ref showPaths, "gdShowPaths", true);
    }

    internal Command_Toggle PathToggle(Texture2D icon) => new()
    {
        defaultLabel = "GD_Paths".Translate(),
        defaultDesc = "GD_PathsDesc".Translate(),
        icon = icon, groupable = false,
        isActive = () => showPaths,
        toggleAction = () => showPaths = !showPaths
    };

    internal static bool Ballistic(WorldObject_Missile m) => m != null && !m.isAntiAir && !m.Destroyed;

    public static void TrackLaunch(WorldObject_Missile __instance)
    {
        if (Ballistic(__instance)) Find.World?.GetComponent<WarningNetwork>()?.Track(__instance);
    }

    private void Track(WorldObject_Missile missile)
    {
        if (!paths.Contains(missile)) paths.Add(missile);
    }

    public override void WorldComponentTick()
    {
        base.WorldComponentTick();
        if (paths.Count > 0 && Find.TickManager.TicksGame % 600 == 0)
            paths.RemoveAll(m => !Ballistic(m) || !m.Spawned);
    }

    // Independent of IRBM's strategic-only mesh overlay. Index on launch/load.
    public override void WorldComponentUpdate()
    {
        base.WorldComponentUpdate();
        if (!showPaths || paths.Count == 0 || !WorldRendererUtility.WorldSelected || !Online(Faction.OfPlayer)) return;
        foreach (var missile in paths)
        {
            if (!Ballistic(missile) || !missile.Spawned || !missile.initialTile.Valid ||
                !missile.destinationTile.Valid || missile.initialTile.Layer != missile.destinationTile.Layer ||
                missile.MissileComp == null) continue;
            float p = missile.MissileComp.progress;
            if (!(p >= 0f && p < 1f)) continue;
            try
            {
                pathMaterial ??= MaterialPool.MatFrom(GenDraw.LineTexPath, ShaderDatabase.WorldOverlayTransparent,
                    new Color(0.3f, 0.94f, 1f, 0.88f), 3588);
                Vector3 last = missile.DrawPos;
                int steps = Mathf.Clamp(Mathf.CeilToInt(32 * (1 - p)), 2, 32);
                for (int j = 1; j <= steps; j++)
                {
                    var point = missile.GetPositionAt(Mathf.Lerp(p, 1f, (float)j / steps));
                    if ((point - last).sqrMagnitude > 0.000001f)
                        GenDraw.DrawWorldLineBetween(last, point, pathMaterial, 1.25f);
                    last = point;
                }
            }
            catch (Exception error)
            {
                Log.WarningOnce("[GoldenDome] Cannot draw predicted flight: " + error, 7130094);
            }
        }
    }

    public WarningNetwork(World world) : base(world) { }

    public override void FinalizeInit(bool fromLoad)
    {
        base.FinalizeInit(fromLoad);
        sources.Clear();
        paths.Clear();
        foreach (var obj in world.worldObjects.AllWorldObjects)
            if (obj is OrbitalSatellite sat) Register(sat);
            else if (obj is WorldObject_Missile missile && Ballistic(missile)) Track(missile);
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
