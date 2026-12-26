using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Xml;
using System.Xml.Linq;
using HarmonyLib;

internal static class ContentChecks
{
    static readonly string[] Core = { "IRBM_DF_61", "IRBM_LGM_25C", "IRBM_DF_5", "IRBM_LGM_118" };
    static readonly string[] Extra = { "IRBM_Dnepr", "IRBM_YQY_Starship", "IRBM_R_36M2", "IRBM_RS_28" };
    const string Prep = "GD_OrbitalInterceptionPrep", Sync = "GD_SynchronousOrbit", Dome = "GD_RimDomeProject";
    static void Require(bool ok, string label)
    {
        if (!ok) throw new InvalidDataException(label);
    }

    public static XElement LoadSatelliteDefs()
    {
        var xml = new XmlDocument();
        xml.Load("LoadFolders.xml");
        var type = Assembly.Load("Assembly-CSharp").GetType("Verse.ModLoadFolders", true);
        var parser = Activator.CreateInstance(type);
        type.GetMethod("LoadDataFromXmlCustom").Invoke(parser, new object[] { xml.DocumentElement });
        var list = (System.Collections.IEnumerable)type.GetMethod("FoldersForVersion").Invoke(parser, new object[] { "1.7" });
        var folders = list.Cast<object>().ToDictionary(f => (string)AccessTools.Field(f.GetType(), "folderName").GetValue(f),
            f => (System.Collections.Generic.List<string>)AccessTools.Field(f.GetType(), "requiredAnyOfPackageIds").GetValue(f));
        Require(folders.Count == 2 && folders["1.7"] == null &&
            folders["Terra"].SequenceEqual(new[] { "nekotee.irbmldr2" }), "Terra conditional folder");
        var defs = XDocument.Load("1.7/Defs/GoldenDome.xml").Root;
        Require(defs.Elements().Count() == 10 && !defs.ToString().Contains("AirCarrier") &&
            !Directory.GetFiles("1.7/Languages/ChineseSimplified/DefInjected", "*.xml", SearchOption.AllDirectories)
                .Any(p => File.ReadAllText(p).Contains("AirCarrier")), "no carrier defs or injections in core");
        var optional = XDocument.Load("Terra/Defs/AirCarrier.xml").Root;
        Require(optional.Elements().Count() == 2 && optional.Elements().All(d =>
            ((string)d.Element("defName")).Contains("AirCarrier")), "carrier-only optional definitions");
        defs.Add(optional.Elements());
        Console.WriteLine("PASS RimWorld LoadFolders parser, optional Terra carrier and core isolation");
        return defs;
    }

    public static void Run(string mods, XElement defs)
    {
        string root = Path.Combine(mods, "3854506822/1.7/Defs");
        string extra = Path.Combine(mods, "3722200231/Defs");
        var research = XDocument.Load("1.7/Defs/RimDomeResearch.xml").Root;
        var upstream = XDocument.Load(Path.Combine(root, "ResearchProjectDefs/ResearchProjects_IRBM.xml")).Root;
        var projects = upstream.Elements("ResearchProjectDef").ToList();
        if (File.Exists(Path.Combine(extra,"ResearchProjects_IRBM.xml")))
            projects.AddRange(XDocument.Load(Path.Combine(extra,"ResearchProjects_IRBM.xml")).Root.Elements("ResearchProjectDef"));
        var parent = projects.Single(d => (string)d.Element("defName") == "IRBM_OrbitalStrike");
        foreach (var id in new[] { Prep, Sync, Dome })
        {
            var d = research.Elements("ResearchProjectDef").Single(x => (string)x.Element("defName") == id);
            Require(d.Element("prerequisites").Elements("li").Single().Value == parent.Element("defName").Value,
                "Broken research chain: " + id);
            foreach (var k in new[] { "tab", "requiredResearchBuilding", "requiredResearchFacilities" })
                Require(d.Element(k).Value == parent.Element(k).Value, "Research field: " + k);
            Require(!projects.Any(p => new[] { "tab", "researchViewX", "researchViewY" }.All(k =>
                (string)d.Element(k) == (string)p.Element(k))), "Occupied research position: " + id);
            projects.Add(d);
            parent = d;
        }
        foreach (var def in defs.Elements().Concat(research.Elements()))
        {
            string folder = def.Element("defName").Value.Contains("AirCarrier") ? "Terra" : "1.7";
            var lang = Directory.GetFiles(folder + "/Languages/ChineseSimplified/DefInjected/" + def.Name, "*.xml")
                .SelectMany(path => XDocument.Load(path).Root.Elements()).ToDictionary(x => x.Name.LocalName, x => x.Value);
            var id = def.Element("defName").Value;
            string expected = id switch {
                Prep => "轨道拦截技术准备", Sync => "高轨同步轨道卫星系统", Dome => "边缘穹顶计划",
                _ when id.Contains("SyncShiyan33") => "试验-33号（高轨同步型）",
                _ when id.Contains("Shiyan33") => "试验-33号",
                _ when id.Contains("WarningSat") => "预警卫星",
                _ when id.Contains("SyncProbe") => "高轨同步验证星",
                _ when id.Contains("AirCarrier") => "空天航母空间站",
                _ => "穹顶卫星打击群"
            };
            Require(lang[id + ".label"] == expected && lang[id + ".description"].Length > 0, id);
            foreach (var icon in def.Elements().Where(e => e.Name.LocalName is "texture" or "expandingIconTexture" or "uiIconPath"))
                Require(File.Exists("1.7/Textures/" + icon.Value + ".png"), "Missing icon " + id);
        }
        var payloads = defs.Elements("IRBM.MissileWarheadDef").ToArray();
        Require(payloads.Length == 6 && defs.Elements("WorldObjectDef").Count() == 6, "Four core, carrier and legacy probe");
        var station = payloads.Single(d => (string)d.Element("defName") == "GD_Warhead_AirCarrier");
        var prerequisites = station.Element("researchPrerequisites").Elements("li").ToList();
        Require(prerequisites.Select(x => x.Value).SequenceEqual(new[] { Dome, "LDR_AIR_CarrierDoctrine" }) &&
            station.Descendants("satelliteWorldObjectDef").Single().Value == "GD_AirCarrier_Object",
            "Carrier requires Terra and both projects");
        foreach (var id in new[] { "CombatGroup", "Shiyan33", "WarningSat", "SyncShiyan33", "SyncProbe" })
        {
            var d = payloads.Single(x => (string)x.Element("defName") == "GD_Warhead_" + id);
            var obj = defs.Elements("WorldObjectDef").Single(x => (string)x.Element("defName") == "GD_" + id + "_Object");
            var prereq = id switch { "CombatGroup" => Dome, "SyncShiyan33" => Sync, "SyncProbe" => null, _ => Prep };
            Require(d.Element("category").Value == "Satellite" &&
                d.Descendants("satelliteWorldObjectDef").Single().Value == "GD_" + id + "_Object" &&
                (string)d.Element("researchPrerequisites").Elements("li").SingleOrDefault() == prereq &&
                obj.Element("drawAltitudeOffset").Value == (prereq == Prep ? "45" : "0") &&
                obj.Element("worldObjectClass").Value == (id == "CombatGroup" ? "GoldenDome.CombatGroup" : "GoldenDome.OrbitalSatellite"),
                "Invalid payload " + id);
        }
        Console.WriteLine("PASS Orbital Strike -> preparations -> synchronous Shiyan-33 -> synchronous Dome, legacy probe hidden");
        var baseFile = Path.Combine(root, "MissileDefs/MissileBody.xml");
        var extraFile = Path.Combine(extra, "MissileBody.xml");
        string[] ids = payloads.Where(d => d.Element("researchPrerequisites").HasElements)
            .Select(d => d.Element("defName").Value).ToArray();
        VerifyCarriers(baseFile, null, ids, false);
        VerifyCarriers(baseFile, null, ids, true);
        if (File.Exists(extraFile))
        {
            VerifyCarriers(baseFile, extraFile, ids, false);
            VerifyCarriers(baseFile, extraFile, ids, true);
        }
        else Console.WriteLine("SKIP optional 3722200231 absent");
    }

    // Invoke RimWorld's own append operation on in-memory XML copies.
    static void VerifyCarriers(string baseFile, string extraFile, string[] payloads, bool terra)
    {
        var xml = new XmlDocument();
        xml.Load(baseFile);
        var allowed = Core.ToHashSet();
        if (extraFile != null)
        {
            var addOn = new XmlDocument();
            addOn.Load(extraFile);
            foreach (XmlNode child in addOn.SelectNodes("/Defs/IRBM.MissileBodyDef"))
                xml.DocumentElement.AppendChild(xml.ImportNode(child, true));
            allowed.UnionWith(Extra);
        }
        var patch = new XmlDocument();
        patch.Load("1.7/Patches/DF61.xml");
        Require(!patch.InnerXml.Contains("GD_Warhead_AirCarrier"), "no carrier registration in core");
        if (terra)
        {
            var optional = new XmlDocument();
            optional.Load("Terra/Patches/AirCarrier.xml");
            foreach (XmlElement op in optional.SelectNodes("/Patch/Operation"))
                patch.DocumentElement.AppendChild(patch.ImportNode(op, true));
        }
        var game = Assembly.Load("Assembly-CSharp");
        var add = game.GetType("Verse.PatchOperationAdd", true);
        var container = game.GetType("Verse.XmlContainer", true);
        var apply = AccessTools.DeclaredMethod(add, "ApplyWorker");
        foreach (XmlElement op in patch.SelectNodes("/Patch/Operation"))
        {
            Require(op.GetAttribute("Class") == "PatchOperationAdd", "Expected append");
            var operation = Activator.CreateInstance(add);
            var value = Activator.CreateInstance(container);
            container.GetField("node").SetValue(value, op["value"]);
            AccessTools.Field(add,"value").SetValue(operation,value);
            AccessTools.Field(add,"xpath").SetValue(operation,op["xpath"].InnerText);
            Require((bool)apply.Invoke(operation, new object[]{xml}), "No matching carriers");
            Require(xml.SelectNodes(op["xpath"].InnerText).Count == 0, "Duplicate patch risk");
        }
        foreach (XmlElement def in xml.SelectNodes("/Defs/IRBM.MissileBodyDef[defName]"))
        {
            string name = def["defName"].InnerText;
            Require(def.SelectSingleNode("compatibleWarheads/li[.='GD_Warhead_SyncProbe']") == null, "Legacy probe on " + name);
            bool supported = allowed.Remove(name);
            foreach (var id in payloads)
                Require(def.SelectNodes($"compatibleWarheads/li[.='{id}']").Count ==
                    (supported && (terra || id != "GD_Warhead_AirCarrier") ? 1 : 0), name + " / " + id);
        }
        Require(allowed.Count == 0, "Missing carriers: " + string.Join(", ", allowed));
        Console.WriteLine($"PASS game XML append: {(extraFile == null ? 4 : 8)} vehicles x {(terra ? 5 : 4)} payloads, no unrelated matches");
    }
}
