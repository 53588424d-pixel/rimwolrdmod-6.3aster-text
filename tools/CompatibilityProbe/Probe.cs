using System.Collections.Generic;
using Verse;

namespace GoldenDome.CompatibilityProbe;

// A single base for two separately launched roles. Never install this assembly.
internal abstract class SatelliteProbe : IRBM.WorldObject_Satellite
{
    public override IEnumerable<Gizmo> GetGizmos() => base.GetGizmos();
    public override string GetInspectString() => base.GetInspectString();
    public override void ExposeData() => base.ExposeData();
}

internal sealed class WarningProbe : SatelliteProbe { }
internal sealed class GroupProbe : SatelliteProbe { }
internal sealed class StationProbe : IRBM.Building_AntiMissileRadar { }
