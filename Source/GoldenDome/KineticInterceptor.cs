using IRBM;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace GoldenDome;

// A separate world object, never a warhead capable of striking a map.
public sealed class KineticInterceptor : WorldObject
{
    private WorldObject_Missile target;
    private WorldObject_Satellite satellite;
    private WorldObject aircraft;
    private bool automatic;
    internal WorldObject Aim => (WorldObject)target ?? satellite ?? aircraft;
    private Vector3 position, previousTarget;
    private int expiresAt;
    private Vector3 trailStart; // Visual only, rebuilt on the first tick after loading.

    public override Vector3 DrawPos => position;
    public override bool VisibleInBackground => true;
    internal WorldObject_Missile Target => target;
    public override string Label => $"{base.Label} #{ID:D2}";

    public override string GetInspectString()
    {
        string original = base.GetInspectString();
        if (Aim == null || Aim.Destroyed || !Aim.Spawned) return original;
        return (string.IsNullOrWhiteSpace(original) ? "" : original.TrimEnd() + "\n")
            + "GD_Pursuit".Translate(Aim.Label).ToString();
    }

    public override void Draw()
    {
        base.Draw();
        if (trailStart != Vector3.zero)
            GenDraw.DrawWorldLineBetween(trailStart, position, 1.4f);
    }

    internal static void Launch(WorldObject source, WorldObject aim, bool automatic = false)
    {
        var def = DefDatabase<WorldObjectDef>.GetNamed("GD_KineticInterceptor");
        var shot = (KineticInterceptor)WorldObjectMaker.MakeWorldObject(def);
        shot.Tile = source.Tile;
        shot.SetFaction(source.Faction);
        shot.target = aim as WorldObject_Missile;
        shot.satellite = aim as WorldObject_Satellite;
        if (AirContacts.IsFlight(aim)) shot.aircraft = aim;
        shot.automatic = automatic;
        shot.position = source.DrawPos;
        shot.previousTarget = aim.DrawPos;
        shot.expiresAt = Find.TickManager.TicksGame + 1200;
        Find.WorldObjects.Add(shot);
    }

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_References.Look(ref target, "gdTarget");
        Scribe_References.Look(ref satellite, "gdSatTarget");
        Scribe_References.Look(ref aircraft, "gdAirTarget");
        Scribe_Values.Look(ref automatic, "gdAutoShot", false);
        Scribe_Values.Look(ref position, "gdPosition");
        Scribe_Values.Look(ref previousTarget, "gdPreviousTarget");
        Scribe_Values.Look(ref expiresAt, "gdExpiresAt");
    }

    public override void PostAdd()
    {
        base.PostAdd();
        Find.World.GetComponent<InterceptorIndex>().Register(this);
    }

    public override void PostRemove()
    {
        Find.World?.GetComponent<InterceptorIndex>()?.Unregister(this);
        base.PostRemove();
    }

    protected override void Tick()
    {
        base.Tick();
        if (Destroyed || !Spawned) return;
        var target = Aim;
        if (target == null || target.Destroyed || !target.Spawned || !target.Tile.Valid ||
            !Tile.Valid || Tile.Layer != target.Tile.Layer || Faction != Faction.OfPlayer ||
            target.Faction == Faction || (aircraft != null && !AirContacts.HostileFlight(aircraft, Faction)) ||
            (!automatic && (target.Faction == null || !target.Faction.HostileTo(Faction))) ||
            Find.TickManager.TicksGame >= expiresAt)
        {
            Destroy();
            if (!automatic) Messages.Message("GD_LostContact".Translate(), MessageTypeDefOf.NeutralEvent, false);
            return;
        }

        var layer = Tile.Layer;
        Vector3 to = ((WorldObject)target).DrawPos;
        Vector3 start = position;
        position = layer.Origin + OrbitMath.Advance(start - layer.Origin, to - layer.Origin, layer.Radius);
        trailStart = start;
        bool hit = OrbitMath.Contact(start - previousTarget, position - to, layer.AverageTileSize * 0.5f);
        previousTarget = to;
        if (!hit) return;
        if (aircraft != null)
        {
            AirContacts.HitFlight(aircraft);
            Destroy();
            return;
        }
        string name = target.Label;
        bool absorbed = target is CombatGroup group && group.AbsorbHit();
        if (!absorbed) target.Destroy();
        Destroy();
        if (absorbed) return;
        Messages.Message("GD_KineticHit".Translate(name), MessageTypeDefOf.PositiveEvent);
    }
}
