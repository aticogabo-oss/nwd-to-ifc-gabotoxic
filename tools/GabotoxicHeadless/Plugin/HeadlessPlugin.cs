using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Autodesk.Navisworks.Api;
using Autodesk.Navisworks.Api.Plugins;
using Gabotoxic.NwdToIfc.Collect;
using Gabotoxic.NwdToIfc.Data;
using Gabotoxic.NwdToIfc.Geometry;
using Gabotoxic.NwdToIfc.Ifc;

namespace Gabotoxic.NwdToIfc.Headless
{
    [Plugin("GabotoxicHeadless", "GBTX")]
    [AddInPlugin(AddInLocation.None)]
    public class HeadlessPlugin : AddInPlugin
    {
        public override int Execute(params string[] parameters)
        {
            string mode = parameters.Length > 0 ? parameters[0] : "inspect";
            string outPath = parameters.Length > 1 ? parameters[1] : "";

            try
            {
                if (mode.Equals("inspect", StringComparison.OrdinalIgnoreCase))
                    RunInspect(outPath);
                else if (mode.Equals("export", StringComparison.OrdinalIgnoreCase))
                    RunExport(outPath, parameters.Skip(2).ToArray());
            }
            catch (Exception ex)
            {
                File.WriteAllText(outPath + ".error.txt", ex.ToString(), Encoding.UTF8);
            }
            return 0;
        }

        private static void RunInspect(string outPath)
        {
            var doc = Autodesk.Navisworks.Api.Application.ActiveDocument;
            var sb = new StringBuilder();
            sb.AppendLine("=== NWD INSPECTOR — NWD to IFC Gabotoxic ===");
            sb.AppendLine($"File: {doc.FileName}");
            sb.AppendLine($"Units: {doc.Units}");
            sb.AppendLine($"Models count: {doc.Models.Count}");
            foreach (Model m in doc.Models)
                sb.AppendLine($"  Model: FileName='{m.FileName}' | SourceFileName='{m.SourceFileName}' | Units={m.Units}");

            var leaves = ItemCollector.CollectSample(doc, 1500);
            sb.AppendLine($"\nSample leaves collected: {leaves.Count}");

            // Inspect categories across leaf + up to 5 ancestors
            var catCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            var catProps = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
            var classNames = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            var samplePaths = new List<string>();

            int idx = 0;
            foreach (var leaf in leaves)
            {
                var pathParts = new List<string>();
                ModelItem? cur = leaf;
                for (int d = 0; d < 6 && cur != null; d++)
                {
                    string cn = $"{cur.ClassName}|{cur.ClassDisplayName}";
                    classNames[cn] = classNames.TryGetValue(cn, out int cc) ? cc + 1 : 1;
                    if (idx < 25)
                        pathParts.Add($"[d={d} comp={cur.IsComposite} geo={cur.HasGeometry} cn='{cur.ClassName}' cdn='{cur.ClassDisplayName}' dn='{cur.DisplayName}']");

                    foreach (var cat in cur.PropertyCategories)
                    {
                        string key = $"{cat.DisplayName} ({cat.Name})";
                        catCounts[key] = catCounts.TryGetValue(key, out int k) ? k + 1 : 1;
                        if (!catProps.TryGetValue(key, out var pdict))
                            catProps[key] = pdict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                        if (pdict.Count < 25)
                        {
                            foreach (var p in cat.Properties)
                            {
                                string pk = $"{p.DisplayName} [{p.Name}]";
                                if (!pdict.ContainsKey(pk))
                                {
                                    string val = PropertyHarvester.ValueToString(p.Value);
                                    if (!string.IsNullOrWhiteSpace(val))
                                        pdict[pk] = val.Length > 80 ? val.Substring(0, 80) + "..." : val;
                                }
                            }
                        }
                    }
                    if (cur.HasModel) break;
                    cur = cur.Parent;
                }
                if (idx < 25) samplePaths.Add(string.Join(" -> ", pathParts));
                idx++;
            }

            sb.AppendLine("\n=== TOP NODE CLASS NAMES (leaf + up to 5 ancestors) ===");
            foreach (var kv in classNames.OrderByDescending(x => x.Value).Take(40))
                sb.AppendLine($"  {kv.Value,6}x  {kv.Key}");

            sb.AppendLine("\n=== TOP PROPERTY CATEGORIES & SAMPLE PROPERTIES ===");
            foreach (var kv in catCounts.OrderByDescending(x => x.Value).Take(40))
            {
                sb.AppendLine($"\n  [{kv.Value}x] {kv.Key}");
                if (catProps.TryGetValue(kv.Key, out var pd))
                {
                    foreach (var pkv in pd.Take(18))
                        sb.AppendLine($"      - {pkv.Key} = {pkv.Value}");
                }
            }

            sb.AppendLine("\n=== SAMPLE TREE PATHS (first 25 leaves, leaf -> root) ===");
            foreach (var sp in samplePaths) sb.AppendLine("  " + sp);

            var sets = ItemCollector.GetSelectionSets(doc);
            sb.AppendLine($"\n=== SELECTION / SEARCH SETS ({sets.Count}) ===");
            foreach (var s in sets.Take(40)) sb.AppendLine($"  - {s.DisplayName} (search={s.HasSearch})");

            File.WriteAllText(outPath, sb.ToString(), Encoding.UTF8);
        }

        private static void RunExport(string outPath, string[] extra)
        {
            var doc = Autodesk.Navisworks.Api.Application.ActiveDocument;
            int maxItems = extra.Length > 0 ? int.Parse(extra[0], CultureInfo.InvariantCulture) : 0;
            ExportIssues.Reset(); ExportTiming.Reset(); PropertyHarvester.ResetCache(); RuleClassifier.Reset();
            PropertyHarvester.Source = PropSource.ParentObject;

            var (unitScale, unitName) = ModelSurvey.UnitsToMetre(doc.Units);
            var coords = new CoordOptions();
            var names = new SpatialNames { LevelElevations = ModelSurvey.LevelElevations(doc, unitScale) };
            var items = maxItems > 0
                ? ItemCollector.CollectSample(doc, maxItems)
                : ItemCollector.GetVisibleLeafItemsWithGeometry(doc, null, true);

            // En pruebas rápidas con muestra, evitar un único objeto topográfico de >2M triángulos
            if (maxItems > 0)
            {
                items = items.Where(it =>
                {
                    try
                    {
                        var g = it.PropertyCategories.FindCategoryByName("LcOpGeometryProperty");
                        var pr = g?.Properties.FindPropertyByName("LcOpGeometryPropertyPrimitives");
                        if (pr != null && pr.Value.IsInt32 && pr.Value.ToInt32() > 200000) return false;
                    }
                    catch { }
                    return true;
                }).ToList();
            }

            var sm = ItemCollector.MinCornerValid ? ItemCollector.LastMinCorner : ItemCollector.ScopeMinCorner(items);
            var geomMin = (sm.x * unitScale, sm.y * unitScale, sm.z * unitScale);

            var opts = new ExtractOptions
            {
                Props = true,
                Materials = true,
                WeldTol = 1e-4,
                AutoClassify = true,
                ClassifyUnitScale = unitScale,
            };

            var summary = new ExportSummary();
            var sw = Stopwatch.StartNew();
            var stream = InstancedExtractor.ExtractStream(items, unitScale, opts);
            ExportPipeline.Run(stream, s =>
                IfcExporter.ExportInstanced(outPath, IfcSchema.Ifc4, s, "Gabotoxic", unitScale, coords, true, 4, geomMin, names, 0, summary, false, 16));
            sw.Stop();
            var issues = IfcValidator.Validate(outPath);

            var sb = new StringBuilder();
            sb.AppendLine($"items       : {items.Count}");
            sb.AppendLine($"units       : {unitName}");
            sb.AppendLine($"elements    : {summary.ElementCount}");
            sb.AppendLine($"triangles   : {summary.TriangleCount}");
            sb.AppendLine($"mapped      : {summary.MappedCount} ({(summary.ElementCount > 0 ? 100.0 * summary.MappedCount / summary.ElementCount : 0):0.0}%)");
            sb.AppendLine($"proxy       : {summary.ProxyTotal} ({summary.ProxyPercent:0.0}%)");
            sb.AppendLine($"psets       : {summary.PsetUnique} unique / {summary.PsetRefs} refs");
            sb.AppendLine($"types       : {summary.TypeCount} | materials: {summary.MaterialCount} | storeys: {summary.StoreyCount} | groups: {summary.GroupCount}");
            sb.AppendLine($"bytes       : {summary.FileSizeBytes}");
            sb.AppendLine($"seconds     : {sw.Elapsed.TotalSeconds:0.0}");
            sb.AppendLine($"validator   : {issues.Count} issue(s)");
            foreach (var i in issues.Take(20)) sb.AppendLine("  " + i);
            sb.AppendLine("\nBy IFC Entity:");
            foreach (var kv in summary.ByEntity.OrderByDescending(x => x.Value))
                sb.AppendLine($"  {kv.Key,-38} {kv.Value,7}");
            sb.AppendLine("\nClassification rules:");
            sb.AppendLine(RuleClassifier.Report());
            File.WriteAllText(outPath + ".summary.txt", sb.ToString(), Encoding.UTF8);
        }
    }
}
