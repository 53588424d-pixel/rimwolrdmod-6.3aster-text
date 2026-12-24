using System.Collections.Generic;
using IRBM;
using RimWorld;
using UnityEngine;
using Verse;

namespace GoldenDome;

// Both test satellites use native single-object damage, orbit and serialization.
// No custom detection, targeting or per-tick activity in this version.
public sealed class OrbitalSatellite : WorldObject_Satellite
{
    public override string Label => $"{base.Label} #{ID:D2}";

    public override string GetInspectString()
    {
        string original = base.GetInspectString();
        return (string.IsNullOrWhiteSpace(original) ? "" : original.TrimEnd() + "\n")
            + "GD_SingleStatus".Translate().ToString();
    }

    public override IEnumerable<Gizmo> GetGizmos()
    {
        if (Faction != Faction.OfPlayer || Destroyed) yield break;
        yield return new Command_Action
        {
            defaultLabel = "GD_View".Translate(),
            defaultDesc = "GD_SingleViewDesc".Translate(),
            icon = ContentFinder<Texture2D>.Get(def.texture),
            action = () => Find.WindowStack.Add(new Dialog_MessageBox(
                "GD_SingleDetails".Translate(Faction.Name, def.description), title: Label))
        };
        yield return new Command_Action
        {
            defaultLabel = "GD_SingleRetire".Translate(),
            defaultDesc = "GD_SingleRetireDesc".Translate(),
            icon = ContentFinder<Texture2D>.Get("UI/Designators/Deconstruct"),
            action = () => Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation(
                "GD_SingleConfirm".Translate(Label), () =>
                {
                    if (!Destroyed && Spawned && Faction == Faction.OfPlayer) Destroy();
                }, destructive: true))
        };
    }
}
