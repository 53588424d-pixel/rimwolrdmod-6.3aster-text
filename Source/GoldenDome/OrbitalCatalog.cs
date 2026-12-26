using System;
using System.Collections.Generic;
using IRBM;
using System.Linq;
using Verse;

namespace GoldenDome;

internal enum MissileFilter { All, AntiAir, Tactical, Strategic, Nuclear, Hades, Special }

internal static class OrbitalCatalog
{
    internal static readonly string[] SatellitePayloads =
    {
        "GD_Warhead_Shiyan33", "GD_Warhead_WarningSat", "GD_Warhead_SyncShiyan33", "GD_Warhead_CombatGroup",
        "GD_Warhead_AirCarrier"
    };

    internal static bool Matches(MissileFilter filter, MissileBodyDef body, MissileWarheadDef head) => filter switch
    {
        MissileFilter.All => true,
        MissileFilter.AntiAir => OrbitalSupply.AirPayload(head),
        MissileFilter.Strategic => head.payloadComps.Any(p => p is WorldObjectCompProperties_StrategicPayload),
        MissileFilter.Tactical => head.payloadComps.Any(p => p is WorldObjectCompProperties_TacticalPayload),
        MissileFilter.Nuclear => NuclearPayload.IsNuclear(head),
        MissileFilter.Hades => body.defName == "IRBM_HADES" || head.defName == "IRBM_Warhead_HADES",
        MissileFilter.Special => body.defName is "LDR_purse_laser_body" or "LDR_PZL60A_smartshell" ||
            head.defName is "LDR_purse_laser" or "LDR_kinetic_single",
        _ => false
    };

    internal static string SearchKey(string value) =>
        new string(value.Where(char.IsLetterOrDigit).ToArray()).ToUpperInvariant();

    internal static bool Search(string bodyKey, string headKey, string[] words) =>
        words.All(word => bodyKey.Contains(word) || headKey.Contains(word));

    internal static readonly string[] Carriers =
    {
        "IRBM_R7_Semyorka", "IRBM_DF_41", "IRBM_DF41A", "IRBM_DF41AG", "IRBM_DF51",
        "IRBM_DF51A", "IRBM_DF61A", "LDR_MinutemanIII", "LDR_TridentII", "LDR_Skiller_player"
    };

    internal static bool Extend(MissileBodyDef body, List<MissileWarheadDef> payloads)
    {
        if (body == null || !Array.Exists(Carriers, id => id == body.defName) ||
            body.compatibleWarheads == null || body.compatibleWarheads.Count == 0) return false;
        // The resolved list may originate from a template shared with other carriers.
        var list = new List<MissileWarheadDef>(body.compatibleWarheads);
        foreach (var payload in payloads)
            if (payload != null && !list.Exists(h => h?.defName == payload.defName)) list.Add(payload);
        if (list.Count == body.compatibleWarheads.Count) return false;
        body.compatibleWarheads = list;
        return true;
    }
}

[StaticConstructorOnStartup]
internal static class TerraCarriers
{
    static TerraCarriers()
    {
        if (!ModsConfig.IsActive("nekotee.irbmldr2")) return;
        var payloads = new List<MissileWarheadDef>();
        foreach (var id in OrbitalCatalog.SatellitePayloads)
            payloads.Add(DefDatabase<MissileWarheadDef>.GetNamedSilentFail(id));
        foreach (var id in OrbitalCatalog.Carriers)
        {
            var body = DefDatabase<MissileBodyDef>.GetNamedSilentFail(id);
            if (string.Equals(body?.modContentPack?.PackageIdPlayerFacing, "nekotee.irbmldr2", StringComparison.OrdinalIgnoreCase))
                OrbitalCatalog.Extend(body, payloads);
        }
    }
}
