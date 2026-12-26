using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using System.Xml.Linq;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.Loader;
using HarmonyLib;

class VerifyHits
{
    static void Main(string[] args)
    {
        var steam = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Steam", "steamapps");
        string game = args.Length > 0 ? args[0] : Path.Combine(steam, "common", "RimWorld");
        string mods = args.Length > 1 ? args[1] : Path.Combine(steam, "workshop", "content", "294100");
        string[] roots = {game, Path.Combine(mods,"3854506822","1.7","Assemblies"), Path.Combine(mods,"2009463077","1.7","Assemblies")};
        AssemblyLoadContext.Default.Resolving += (context, name) =>
        {
            string file = roots.Select(root => Path.Combine(root, name.Name + ".dll")).FirstOrDefault(File.Exists);
            // Forwarders are for compilation and this offline process only.
            return file == null ? null : context.LoadFromAssemblyPath(Path.GetFullPath(file));
        };
        if (args.Length > 2 && args[2] is "--air" or "--terra-only" or "--bomber-only")
        {
            var mod = Assembly.LoadFrom(Path.GetFullPath("1.7/Assemblies/GoldenDome.dll"));
            if (args[2] == "--air") CompatibilityChecks.Air(mods, mod);
            else CompatibilityChecks.SingleAir(mods, mod, args[2] == "--terra-only");
            return;
        }
        DefenseChecks.Run();
        Check(mods);
    }

    static void CheckGroundStrike(Assembly assembly)
    {
        var game = Assembly.Load("Assembly-CSharp");
        var beam = game.GetType("RimWorld.PowerBeam", true);
        if ((float)beam.GetField("Radius").GetRawConstantValue() != 15f)
            throw new Exception("Check power beam preview and localization for this game version");
        var group = assembly.GetType("GoldenDome.CombatGroup", true);
        var impact = group.GetMethod("ImpactCells", BindingFlags.Static | BindingFlags.NonPublic);
        var vector = game.GetType("Verse.IntVec3", true);
        var bounds = Activator.CreateInstance(game.GetType("Verse.CellRect", true), 0, 0, 100, 80);
        var x = vector.GetField("x");
        var z = vector.GetField("z");
        foreach (var (cx, cz) in new[] { (50, 40), (0, 0), (99, 79), (1, 40) })
        {
            var center = Activator.CreateInstance(vector, cx, 0, cz);
            var actual = (System.Collections.IEnumerable)impact.Invoke(null, new[] { center, bounds });
            var expected = (from i in Enumerable.Range(0, 100)
                            from j in Enumerable.Range(0, 80)
                            where (i - cx) * (i - cx) + (j - cz) * (j - cz) <= 32 * 32
                            select (i, j)).ToHashSet();
            foreach (var cell in actual)
                if (!expected.Remove(((int)x.GetValue(cell), (int)z.GetValue(cell))))
                    throw new Exception("Unexpected or duplicate strike cell");
            if (expected.Count != 0) throw new Exception("Missing strike cells");
        }
        Console.WriteLine("PASS vanilla beam radius, kinetic disk, corners and map edge");
    }

    // Read the actual game methods. Do not patch the game or call its simulation.
    static void Check(string mods)
    {
        var assembly = Assembly.LoadFrom(Path.GetFullPath("1.7/Assemblies/GoldenDome.dll"));
        var defs = ContentChecks.LoadSatelliteDefs();
        ContentChecks.Run(mods, defs);
        CheckGroundStrike(assembly);
        var irbm = Assembly.Load("IRBM");
        MagazineChecks.Run(assembly, irbm);
        RepairChecks.Run(assembly, irbm, defs);
        CompatibilityChecks.Catalog(mods, assembly, irbm);
        foreach (var warheadXml in defs.Elements("IRBM.MissileWarheadDef"))
        {
            var target = warheadXml.Descendants("satelliteWorldObjectDef").Single().Value;
            var worldDef = defs.Elements("WorldObjectDef").Single(x => x.Element("defName").Value == target);
            var satType = assembly.GetType(worldDef.Element("worldObjectClass").Value, true);
            if (!satType.IsSubclassOf(irbm.GetType("IRBM.WorldObject_Satellite", true)))
                throw new Exception("World object not a satellite");
            Type warheadType = irbm.GetType(warheadXml.Name.LocalName, true);
            var warhead = RuntimeHelpers.GetUninitializedObject(warheadType);
            var payloadField = warheadType.GetField("payloadComps");
            var payloads = (System.Collections.IList)Activator.CreateInstance(payloadField.FieldType);
            var payload = warheadXml.Element("payloadComps").Elements().Single();
            payloads.Add(Activator.CreateInstance(irbm.GetType(payload.Attribute("Class").Value, true)));
            payloadField.SetValue(warhead, payloads);
            Type entryType = irbm.GetType("IRBM.LaunchSequenceEntry", true);
            var entry = RuntimeHelpers.GetUninitializedObject(entryType);
            entryType.GetField("warheadDef").SetValue(entry, warhead);
            if (!(bool)entryType.GetProperty("IsSatellite").GetValue(entry))
                throw new Exception("IRBM did not recognize satellite payload");
            Console.WriteLine($"PASS {target} satellite type and IRBM.LaunchSequenceEntry.IsSatellite");
        }
        var type = assembly.GetType("GoldenDome.HitBranch", true);
        var targets = (IEnumerable<MethodInfo>)type.GetMethod("Targets", BindingFlags.Static|BindingFlags.NonPublic).Invoke(null, null);
        var insert = type.GetMethod("Insert");
        var harmony = new Harmony("goldendome.offline.verification");
        var missileType = irbm.GetType("IRBM.WorldObject_Missile", true);
        var detect = AccessTools.DeclaredMethod(irbm.GetType("IRBM.RadarUtility", true),
            "IsMissileDetected", new[] { missileType, typeof(int).MakeByRefType() });
        var count = AccessTools.DeclaredMethod(irbm.GetType("IRBM.Building_MissileSilo", true),
            "CountActiveInterceptorsFor", new[] { missileType });
        var network = assembly.GetType("GoldenDome.WarningNetwork", true);
        harmony.Patch(detect, postfix: new HarmonyMethod(network, "Detect"));
        harmony.Patch(AccessTools.DeclaredMethod(irbm.GetType("IRBM.WorldObject_Missile", true), "PostAdd", Type.EmptyTypes),
            postfix: new HarmonyMethod(network, "TrackLaunch"));
        WarningChecks.Run(assembly, irbm);
        var index = assembly.GetType("GoldenDome.InterceptorIndex", true);
        harmony.Patch(count, postfix: new HarmonyMethod(index, "AddCount"));
        ShiyanChecks.Run(assembly, mods);
        Console.WriteLine("PASS detection and interceptor count postfix bindings");
        int total = 0;
        foreach(var method in targets)
        {
            var input = PatchProcessor.GetOriginalInstructions(method, out var generator);
            var output = ((IEnumerable<CodeInstruction>)insert.Invoke(null, new object[] { input, generator, method })).ToList();
            int call = output.FindIndex(x => x.operand is MethodInfo m && m.Name == "Absorb");
            if (output.Count != input.Count + 3 || call < 1 || output[call+1].opcode != OpCodes.Brtrue)
                throw new Exception("Missing guard");
            int tail = output.FindIndex(x => x.labels.Contains((Label)output[call+1].operand));
            if (tail <= call || output[tail-1].operand is not MethodInfo d || d.Name != "Destroy")
                throw new Exception("Missing destroy boundary");
            var rest = output.Skip(tail).ToArray();
            if (!rest.Any(x => x.operand is FieldInfo f && f.Name == "currentTarget" ||
                              x.operand is MethodInfo m && m.Name == "Destroy"))
                throw new Exception("Missing original cleanup");
            Console.WriteLine($"PASS {method.DeclaringType.Name}.{method.Name} | {call} -> {tail}");
            try
            {
                insert.Invoke(null, new object[] { input.Where(x => x.opcode != OpCodes.Ldstr), generator, method });
                throw new Exception("Unsafe patch applied to drifted method");
            }
            catch (TargetInvocationException ex) when (ex.InnerException is InvalidOperationException) { }
            // Install in this isolated CLI process to verify runtime code generation.
            harmony.Patch(method, transpiler: new HarmonyMethod(insert));
            if (!Harmony.GetPatchInfo(method).Owners.Contains(harmony.Id))
                throw new Exception("Harmony registration failed");
            Console.WriteLine("PASS offline Harmony installation");
            total++;
        }
        if (total != 3) throw new Exception("Expected three methods");
        SyncOrbitChecks.Run(assembly, irbm);
        SaveChecks.Run(assembly);
    }
}
