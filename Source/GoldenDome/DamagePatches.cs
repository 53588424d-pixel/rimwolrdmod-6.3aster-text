using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using IRBM;
using RimWorld.Planet;
using Verse;

namespace GoldenDome;

[StaticConstructorOnStartup]
internal static class DamagePatches
{
    internal static bool Ready { get; private set; }

    static DamagePatches()
    {
        try
        {
            var harmony = new Harmony("goldendome.irbm.patch");
            var patch = new HarmonyMethod(typeof(HitBranch), nameof(HitBranch.Insert));
            foreach (var method in HitBranch.Targets())
            {
                if (method == null) throw new MissingMethodException("IRBM hit method missing");
                harmony.Patch(method, transpiler: patch);
            }
            Ready = true;
            Log.Message("[GoldenDome] 0.0.20 | 3/3 hit paths installed.");
        }
        catch (Exception error)
        {
            // Any installed hooks pass through when the set is incomplete.
            Log.WarningOnce("[GoldenDome] Group protection disabled. IRBM destruction rules apply. " + error, 7130061);
        }
    }

    public static bool Absorb(object target) => Ready && Damage(target);
    internal static bool Damage(object target) => target switch
    {
        CombatGroup group => group.AbsorbHit(),
        AirCarrier station => station.AbsorbHit(),
        _ => false
    };
}

internal static class HitBranch
{
    internal static IEnumerable<MethodInfo> Targets()
    {
        yield return AccessTools.DeclaredMethod(typeof(WorldObjectComp_Missile), "TickAntiAirMissile", Type.EmptyTypes);
        foreach (var type in new[] { typeof(Building_CIWS), typeof(Building_CIWS_Planetary) })
            yield return AccessTools.DeclaredMethod(type, "InterceptionSuccess", new[] { typeof(ILoadReferenceable) });
    }

    // Guard just the original success block. Prefixes from IRBM17 and CIWS Unlock
    // still decide whether the method runs. Leave cleanup of the shot/lock intact.
    public static IEnumerable<CodeInstruction> Insert(IEnumerable<CodeInstruction> instructions,
        ILGenerator generator, MethodBase original)
    {
        var code = instructions.ToList();
        bool missile = original.DeclaringType == typeof(WorldObjectComp_Missile);
        var cast = original.DeclaringType == typeof(Building_CIWS_Planetary)
            ? typeof(WorldObject) : typeof(WorldObject_Satellite);
        string key = missile ? "IRBM.LetterLabelSatelliteDestroyed" : "IRBM.MessageSatelliteDestroyedByCIWS";
        int notice = code.FindIndex(x => x.opcode == OpCodes.Ldstr && Equals(x.operand, key));
        if (notice < 0 || notice != code.FindLastIndex(x => Equals(x.operand, key)))
            throw new InvalidOperationException($"Unrecognized notification in {original}");
        int start = code.FindLastIndex(notice, x => x.opcode == OpCodes.Isinst && Equals(x.operand, cast)) - 1;
        var destroy = AccessTools.DeclaredMethod(typeof(WorldObject), nameof(WorldObject.Destroy), Type.EmptyTypes);
        int end = code.FindIndex(notice, x => x.opcode == OpCodes.Callvirt && Equals(x.operand, destroy));
        if (start < 0 || end <= notice || end + 1 >= code.Count ||
            (missile ? !code[start].IsLdloc() : code[start].opcode != OpCodes.Ldarg_1) ||
            (missile && (code[start].opcode != code[end-1].opcode || !Equals(code[start].operand, code[end-1].operand))) ||
            code.GetRange(start, end - start + 1).Any(x => x.blocks.Count != 0))
            throw new InvalidOperationException($"Unrecognized hit branch in {original}");

        var after = generator.DefineLabel();
        code[end + 1].labels.Add(after);
        var load = new CodeInstruction(code[start].opcode, code[start].operand);
        load.labels.AddRange(code[start].labels);
        code[start].labels.Clear();
        code.InsertRange(start, new[] {
            load,
            new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(DamagePatches), nameof(DamagePatches.Absorb))),
            new CodeInstruction(OpCodes.Brtrue, after)
        });
        return code;
    }
}
