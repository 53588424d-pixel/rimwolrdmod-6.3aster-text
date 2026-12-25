using IRBM;

namespace GoldenDome;

internal static class NuclearPayload
{
    // IRBM's Strategic category also covers weather, supply and other payloads.
    // Use resolved warhead IDs, independent of localization and launch vehicle.
    internal static bool IsNuclear(MissileWarheadDef head) => head is { drill: false } && head.defName is
        "IRBM_Warhead_Tactical_MiniNuke" or
        "IRBM_Warhead_Strategic_Standard" or "IRBM_Warhead_Strategic_Clean" or "IRBM_Warhead_Strategic_Surgical" or
        "IRBM_Warhead_Strategic_Standard_MIRV" or "IRBM_Warhead_Strategic_Standard_28MIRV" or
        "IRBM_Warhead_Strategic_Clean_MIRV" or "IRBM_Warhead_Strategic_Surgical_MIRV" or
        "YQY_Warhead_NuclearAntiAir" or "IRBM_Warhead_nuclearAA" or "LDR_infrosound_nuclear_warhead" or
        "LDR_5000T_Warhead" or "LDR_5000T_MIRV_Warhead" or "LDR_300WT_Warhead" or "LDR_300WT_MIRV_Warhead";
}
