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
            // Legacy type forwarders are provided by the test project only.
            return file == null ? null : context.LoadFromAssemblyPath(Path.GetFullPath(file));
        };
        DefenseChecks.Run();
        Check(mods);
    }

    // Read the actual game methods. Do not patch the game or call its simulation.
    static void Check(string mods)
    {
        var assembly = Assembly.LoadFrom(Path.GetFullPath("1.7/Assemblies/GoldenDome.dll"));
        var defs = XDocument.Load("1.7/Defs/GoldenDome.xml").Root;
        ContentChecks.Run(mods, defs);
        var irbm = Assembly.Load("IRBM");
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
    }
}
