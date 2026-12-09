using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Autodesk.Navisworks.Api;
using Gabotoxic.NwdToIfc.Collect;

namespace Gabotoxic.NwdToIfc.Data
{
    public enum BimSoftware
    {
        Unknown = 0,
        Revit,
        Plant3D,
        AdvanceSteel,
        Tekla,
        Civil3D,
        Smart3D,
        AvevaE3D,
        IfcSource,
        AutoCad
    }

    public readonly struct AuthoringResult
    {
        public readonly BimSoftware Software;
        public readonly string ClassKey;
        public readonly string Rule;
        public readonly string Evidence;

        public AuthoringResult(BimSoftware software, string classKey, string rule, string evidence)
        {
            Software = software;
            ClassKey = classKey;
            Rule = rule;
            Evidence = evidence;
        }
    }

    /// <summary>
    /// Motor multi-software de NWD to IFC Gabotoxic.
    /// Detecta automáticamente el software BIM de origen (AutoCAD Plant 3D, Advance Steel, Tekla,
    /// Revit, Civil 3D, Smart 3D / SP3D y AVEVA E3D / PDMS), clasifica elementos a entidades IFC4
    /// reales con reglas bilingües (ES/EN) y extrae roles semánticos automáticamente.
    /// </summary>
    public static class AuthoringEngine
    {
        private const int MaxAncestors = 6;

        public static string DisplayName(BimSoftware s) => s switch
        {
            BimSoftware.Revit => "Autodesk Revit",
            BimSoftware.Plant3D => "AutoCAD Plant 3D",
            BimSoftware.AdvanceSteel => "Advance Steel",
            BimSoftware.Tekla => "Tekla Structures",
            BimSoftware.Civil3D => "Autodesk Civil 3D",
            BimSoftware.Smart3D => "Smart 3D (SP3D)",
            BimSoftware.AvevaE3D => "AVEVA E3D / PDMS",
            BimSoftware.IfcSource => "IFC nativo",
            BimSoftware.AutoCad => "AutoCAD / DWG",
            _ => "Desconocido"
        };

        /// <summary>
        /// Escanea una muestra rápida del documento abierto y devuelve los softwares BIM detectados
        /// ordenados por frecuencia, junto con el PropSource recomendado.
        /// </summary>
        public static (List<(BimSoftware Software, int Count)> Detected, PropSource RecommendedPropSource, Dictionary<string, double> PropertyLevelElevations)
            SurveyDocument(Document doc, double unitScale)
        {
            var counts = new Dictionary<BimSoftware, int>();
            var levelElevs = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
            if (doc == null) return (new List<(BimSoftware, int)>(), PropSource.ParentObject, levelElevs);

            var sample = ItemCollector.CollectSample(doc, 600);
            foreach (var leaf in sample)
            {
                var sw = DetectItemSoftware(leaf, levelElevs, unitScale);
                if (sw != BimSoftware.Unknown)
                    counts[sw] = counts.TryGetValue(sw, out int c) ? c + 1 : 1;
            }

            var list = counts.OrderByDescending(kv => kv.Value).Select(kv => (kv.Key, kv.Value)).ToList();
            bool deep = counts.ContainsKey(BimSoftware.Smart3D) || counts.ContainsKey(BimSoftware.AvevaE3D) || counts.ContainsKey(BimSoftware.Plant3D);
            return (list, deep ? PropSource.AllParents : PropSource.ParentObject, levelElevs);
        }

        private static BimSoftware DetectItemSoftware(ModelItem leaf, Dictionary<string, double>? levelElevs, double unitScale)
        {
            try
            {
                ModelItem? cur = leaf;
                BimSoftware fallback = BimSoftware.Unknown;
                for (int d = 0; cur != null && d <= MaxAncestors; d++)
                {
                    string cn = cur.ClassName ?? "";
                    if (cn.StartsWith("Ifc", StringComparison.OrdinalIgnoreCase)) return BimSoftware.IfcSource;
                    if (cn.StartsWith("AcPpDb3d", StringComparison.OrdinalIgnoreCase)) return BimSoftware.Plant3D;
                    if (cn.StartsWith("AstX", StringComparison.OrdinalIgnoreCase)) return BimSoftware.AdvanceSteel;
                    if (cn.StartsWith("AeccDb", StringComparison.OrdinalIgnoreCase)) return BimSoftware.Civil3D;

                    foreach (var cat in cur.PropertyCategories)
                    {
                        string intName = cat.Name ?? "";
                        string dispName = cat.DisplayName ?? "";

                        if (levelElevs != null && intName.Equals("LcRevitData_Parameter", StringComparison.OrdinalIgnoreCase)
                            && (dispName.IndexOf("Level", StringComparison.OrdinalIgnoreCase) >= 0
                                || dispName.IndexOf("Constraint", StringComparison.OrdinalIgnoreCase) >= 0
                                || dispName.IndexOf("Nivel", StringComparison.OrdinalIgnoreCase) >= 0))
                        {
                            TryCaptureLevelElevation(cat, levelElevs, unitScale);
                        }

                        if (IsPlant3DCategory(intName, dispName)) return BimSoftware.Plant3D;
                        if (IsAdvanceSteelCategory(intName, dispName)) return BimSoftware.AdvanceSteel;
                        if (IsTeklaCategory(intName, dispName)) return BimSoftware.Tekla;
                        if (IsSmart3DCategory(intName, dispName)) return BimSoftware.Smart3D;
                        if (IsAvevaCategory(intName, dispName)) return BimSoftware.AvevaE3D;
                        if (IsCivil3DCategory(intName, dispName)) return BimSoftware.Civil3D;
                        if (intName.Equals("LcRevitData_Element", StringComparison.OrdinalIgnoreCase)) return BimSoftware.Revit;
                    }

                    if (fallback == BimSoftware.Unknown && cur.IsLayer)
                    {
                        string layer = cur.DisplayName ?? "";
                        if (IsCivilLayer(layer)) fallback = BimSoftware.Civil3D;
                    }
                    if (fallback == BimSoftware.Unknown && cn.StartsWith("LcDWG", StringComparison.OrdinalIgnoreCase))
                        fallback = BimSoftware.AutoCad;

                    if (cur.HasModel) break;
                    cur = ItemTree.Parent(cur);
                }
                return fallback;
            }
            catch { return BimSoftware.Unknown; }
        }

        private static void TryCaptureLevelElevation(PropertyCategory cat, Dictionary<string, double> levelElevs, double unitScale)
        {
            try
            {
                var pCat = cat.Properties.FindPropertyByName("LcRevitPropertyElementCategory");
                if (pCat == null) return;
                string cval = PropertyHarvester.ValueToString(pCat.Value);
                if (!cval.Equals("Levels", StringComparison.OrdinalIgnoreCase) && !cval.Equals("Niveles", StringComparison.OrdinalIgnoreCase))
                    return;

                var pName = cat.Properties.FindPropertyByName("LcRevitPropertyElementName");
                var pElev = cat.Properties.FindPropertyByDisplayName("Elevation")
                         ?? cat.Properties.FindPropertyByDisplayName("Alzado")
                         ?? cat.Properties.FindPropertyByName("lcldrevit_parameter_-1007102");
                if (pName == null || pElev == null) return;

                string name = PropertyHarvester.ValueToString(pName.Value).Trim();
                string elevStr = PropertyHarvester.ValueToString(pElev.Value).Trim();
                if (name.Length > 0 && !levelElevs.ContainsKey(name)
                    && double.TryParse(elevStr, NumberStyles.Float, CultureInfo.InvariantCulture, out double elev))
                {
                    levelElevs[name] = elev * unitScale;
                }
            }
            catch { }
        }

        /// <summary>
        /// Clasifica un elemento usando propiedades ya recolectadas + recorrido ligero del árbol.
        /// Soporta los 7 softwares BIM + vocabulario industrial/estructural/civil bilingüe (ES/EN).
        /// </summary>
        public static AuthoringResult? ClassifyElement(ModelItem item, List<IfcProp>? harvestedProps, double unitScale)
        {
            try
            {
                var ifcNames = new List<string?>();
                var textNames = new List<string?>();
                string? layerName = null;
                BimSoftware sw = BimSoftware.Unknown;

                // 1. Recolectar nombres/clases del árbol (hasta 6 niveles, capturando capas Civil/DWG)
                ModelItem? node = item;
                for (int d = 0; node != null && d <= MaxAncestors; d++)
                {
                    string cn = node.ClassName ?? "";
                    string cdn = node.ClassDisplayName ?? "";
                    string dn = node.DisplayName ?? "";

                    if (node.IsLayer)
                    {
                        layerName ??= dn;
                        if (sw == BimSoftware.Unknown && IsCivilLayer(dn)) sw = BimSoftware.Civil3D;
                        break;
                    }
                    if (IsSpatialClass(cn)) break;

                    if (cn.StartsWith("Ifc", StringComparison.OrdinalIgnoreCase)) { ifcNames.Add(cn); sw = BimSoftware.IfcSource; }
                    if (cdn.StartsWith("Ifc", StringComparison.OrdinalIgnoreCase)) { ifcNames.Add(cdn); sw = BimSoftware.IfcSource; }

                    if (sw == BimSoftware.Unknown)
                    {
                        if (cn.StartsWith("AcPpDb3d", StringComparison.OrdinalIgnoreCase)) sw = BimSoftware.Plant3D;
                        else if (cn.StartsWith("AstX", StringComparison.OrdinalIgnoreCase)) sw = BimSoftware.AdvanceSteel;
                        else if (cn.StartsWith("AeccDb", StringComparison.OrdinalIgnoreCase)) sw = BimSoftware.Civil3D;
                    }

                    if (!string.IsNullOrWhiteSpace(cdn) && !IsGenericNodeLabel(cdn)) textNames.Add(cdn);
                    if (!string.IsNullOrWhiteSpace(dn) && !IsGenericNodeLabel(dn)) textNames.Add(dn);

                    if (node.HasModel) break;
                    node = ItemTree.Parent(node);
                }

                // 2. Clasificación directa si el origen ya es IFC nativo
                foreach (var t in ifcNames)
                {
                    var guess = RuleClassifier.Classify(new[] { t }, null, Array.Empty<string?>(), null);
                    if (guess is { } g) return new AuthoringResult(BimSoftware.IfcSource, g.ClassKey, "Entidad IFC nativa", g.Evidence);
                }

                // 3. Inspeccionar propiedades recolectadas por software de origen
                if (harvestedProps != null && harvestedProps.Count > 0)
                {
                    var byAuthor = ClassifyFromProperties(harvestedProps, ref sw);
                    if (byAuthor.HasValue) return byAuthor.Value;
                }

                // 4. Clasificación por capa Civil 3D / DWG (ej. C-TINN-VIEW, C-TOPO-MAJR, C-SSWR, S-BEAM)
                if (!string.IsNullOrWhiteSpace(layerName))
                {
                    var byLayer = ClassifyByLayer(layerName!, sw);
                    if (byLayer.HasValue) return byLayer.Value;
                }

                // 5. Fallback: clasificador por nombre bilingüe (ES + EN + industrial + civil) con veto geométrico
                (double X, double Y, double Z)? size = null;
                var bb = Geometry.ItemBox.Of(item);
                if (bb != null && !bb.IsEmpty)
                    size = ((bb.Max.X - bb.Min.X) * unitScale, (bb.Max.Y - bb.Min.Y) * unitScale, (bb.Max.Z - bb.Min.Z) * unitScale);

                // Añadir nombres clave desde propiedades (Name, Type, Family, ShortDescription, SubassemblyName, Profile)
                if (harvestedProps != null)
                {
                    foreach (var p in harvestedProps)
                    {
                        if (p.Name.Equals("Name", StringComparison.OrdinalIgnoreCase)
                            || p.Name.Equals("Type", StringComparison.OrdinalIgnoreCase)
                            || p.Name.Equals("Family", StringComparison.OrdinalIgnoreCase)
                            || p.Name.Equals("ShortDescription", StringComparison.OrdinalIgnoreCase)
                            || p.Name.Equals("SubassemblyName", StringComparison.OrdinalIgnoreCase)
                            || p.Name.Equals("AssemblyName", StringComparison.OrdinalIgnoreCase)
                            || p.Name.Equals("CodeName", StringComparison.OrdinalIgnoreCase)
                            || p.Name.Equals("Model Role", StringComparison.OrdinalIgnoreCase)
                            || p.Name.Equals("Profile", StringComparison.OrdinalIgnoreCase))
                        {
                            if (!string.IsNullOrWhiteSpace(p.Value)) textNames.Add(p.Value);
                        }
                    }
                }

                var byName = ClassifyByBilingualName(textNames, size, sw);
                if (byName.HasValue) return byName.Value;

                return null;
            }
            catch
            {
                return null;
            }
        }

        private static AuthoringResult? ClassifyFromProperties(List<IfcProp> props, ref BimSoftware sw)
        {
            string? p3dClass = null, p3dCat = null, p3dDesc = null;
            string? asObjType = null, asRole = null;
            string? teklaName = null, teklaProfile = null, teklaType = null;
            string? sp3dPart = null, sp3dComp = null, sp3dEquip = null, sp3dMember = null;
            string? avevaType = null;
            string? civilCorridor = null, civilSub = null, civilCode = null, civilPart = null, civilLayer = null;
            string? revitCat = null;

            foreach (var p in props)
            {
                string cat = p.Pset;
                string name = p.Name;
                string val = p.Value;
                if (string.IsNullOrWhiteSpace(val)) continue;

                // Plant 3D
                if (IsPlant3DCategory("", cat) || name.Equals("PnPClassName", StringComparison.OrdinalIgnoreCase) || name.Equals("PartCategory", StringComparison.OrdinalIgnoreCase))
                {
                    sw = BimSoftware.Plant3D;
                    if (name.Equals("PnPClassName", StringComparison.OrdinalIgnoreCase)) p3dClass ??= val;
                    else if (name.Equals("PartCategory", StringComparison.OrdinalIgnoreCase)) p3dCat ??= val;
                    else if (name.Equals("ShortDescription", StringComparison.OrdinalIgnoreCase)) p3dDesc ??= val;
                }
                // Advance Steel
                else if (IsAdvanceSteelCategory("", cat) || name.Equals("Model Role", StringComparison.OrdinalIgnoreCase))
                {
                    sw = BimSoftware.AdvanceSteel;
                    if (name.Equals("Object Type", StringComparison.OrdinalIgnoreCase) || name.Equals("Tipo de objeto", StringComparison.OrdinalIgnoreCase)) asObjType ??= val;
                    else if (name.Equals("Model Role", StringComparison.OrdinalIgnoreCase) || name.Equals("Rol de modelo", StringComparison.OrdinalIgnoreCase)) asRole ??= val;
                }
                // Tekla Structures
                else if (IsTeklaCategory("", cat))
                {
                    sw = BimSoftware.Tekla;
                    if (name.Equals("Type", StringComparison.OrdinalIgnoreCase)) teklaType ??= val;
                    else if (name.Equals("Name", StringComparison.OrdinalIgnoreCase)) teklaName ??= val;
                    else if (name.Equals("Profile", StringComparison.OrdinalIgnoreCase)) teklaProfile ??= val;
                }
                // Smart 3D (SP3D)
                else if (IsSmart3DCategory("", cat))
                {
                    sw = BimSoftware.Smart3D;
                    if (name.Equals("Part Class", StringComparison.OrdinalIgnoreCase)) sp3dPart ??= val;
                    else if (name.Equals("Component Type", StringComparison.OrdinalIgnoreCase) || name.Equals("Piping Commodity", StringComparison.OrdinalIgnoreCase)) sp3dComp ??= val;
                    else if (name.Equals("Equipment Type", StringComparison.OrdinalIgnoreCase)) sp3dEquip ??= val;
                    else if (name.Equals("Member Type", StringComparison.OrdinalIgnoreCase)) sp3dMember ??= val;
                }
                // AVEVA E3D / PDMS
                else if (IsAvevaCategory("", cat))
                {
                    sw = BimSoftware.AvevaE3D;
                    if (name.Equals("Type", StringComparison.OrdinalIgnoreCase)) avevaType ??= val;
                }
                // Civil 3D (AecDbPropertySet Corridor / Pipe / Structure)
                else if (IsCivil3DCategory("", cat))
                {
                    sw = BimSoftware.Civil3D;
                    if (name.Equals("CorridorName", StringComparison.OrdinalIgnoreCase)) civilCorridor ??= val;
                    else if (name.Equals("SubassemblyName", StringComparison.OrdinalIgnoreCase)) civilSub ??= val;
                    else if (name.Equals("CodeName", StringComparison.OrdinalIgnoreCase)) civilCode ??= val;
                    else if (name.Equals("Part Name", StringComparison.OrdinalIgnoreCase) || name.Equals("Network Name", StringComparison.OrdinalIgnoreCase)) civilPart ??= val;
                }
                // Revit
                else if (cat.Equals("Element", StringComparison.OrdinalIgnoreCase) || cat.Equals("Elemento", StringComparison.OrdinalIgnoreCase))
                {
                    if (name.Equals("Category", StringComparison.OrdinalIgnoreCase) || name.Equals("Categoría", StringComparison.OrdinalIgnoreCase))
                    {
                        sw = BimSoftware.Revit;
                        revitCat ??= val;
                    }
                    else if (name.Equals("Capa", StringComparison.OrdinalIgnoreCase) || name.Equals("Layer", StringComparison.OrdinalIgnoreCase))
                    {
                        civilLayer ??= val;
                    }
                }
                else if (cat.Equals("General", StringComparison.OrdinalIgnoreCase)
                         && (name.Equals("Capa", StringComparison.OrdinalIgnoreCase) || name.Equals("Layer", StringComparison.OrdinalIgnoreCase)))
                {
                    civilLayer ??= val;
                }
            }

            // Evaluar reglas por software en orden de especificidad
            if (p3dClass != null || p3dCat != null || p3dDesc != null)
            {
                var r = MapPlant3D(p3dClass, p3dCat, p3dDesc);
                if (r != null) return new AuthoringResult(BimSoftware.Plant3D, r, "Plant 3D", p3dClass ?? p3dCat ?? p3dDesc!);
            }
            if (asRole != null || asObjType != null)
            {
                var r = MapAdvanceSteel(asObjType, asRole);
                if (r != null) return new AuthoringResult(BimSoftware.AdvanceSteel, r, "Advance Steel", asRole ?? asObjType!);
            }
            if (teklaType != null || teklaName != null || teklaProfile != null)
            {
                var r = MapTekla(teklaType, teklaName, teklaProfile);
                if (r != null) return new AuthoringResult(BimSoftware.Tekla, r, "Tekla", teklaName ?? teklaType ?? teklaProfile!);
            }
            if (sp3dPart != null || sp3dComp != null || sp3dEquip != null || sp3dMember != null)
            {
                var r = MapSmart3D(sp3dPart, sp3dComp, sp3dEquip, sp3dMember);
                if (r != null) return new AuthoringResult(BimSoftware.Smart3D, r, "Smart 3D", sp3dComp ?? sp3dPart ?? sp3dEquip ?? sp3dMember!);
            }
            if (avevaType != null)
            {
                var r = MapAveva(avevaType);
                if (r != null) return new AuthoringResult(BimSoftware.AvevaE3D, r, "AVEVA E3D/PDMS", avevaType);
            }
            if (civilCorridor != null || civilSub != null || civilCode != null || civilPart != null)
            {
                string ev = civilSub ?? civilCode ?? civilCorridor ?? civilPart!;
                var r = MapCivil3D(ev);
                return new AuthoringResult(BimSoftware.Civil3D, r, "Civil 3D", ev);
            }
            if (revitCat != null)
            {
                var r = MapRevitCategory(revitCat);
                if (r != null) return new AuthoringResult(BimSoftware.Revit, r, "Categoría Revit", revitCat);
            }
            if (civilLayer != null)
            {
                var byLayer = ClassifyByLayer(civilLayer, sw);
                if (byLayer.HasValue) return byLayer.Value;
            }
            return null;
        }

        // ── Tablas de mapeo por software ────────────────────────────────────────────────────

        private static string? MapPlant3D(string? pnpClass, string? partCat, string? desc)
        {
            string s = $"{pnpClass} {partCat} {desc}".ToLowerInvariant();
            if (HasAny(s, "valve", "checkvalve", "gatevalve", "ballvalve", "globevalve", "butterfly", "controlvalve", "safetyvalve", "reliefvalve")) return "Valve";
            if (HasAny(s, "elbow", "bend", "tee", "cross", "reducer", "flange", "coupling", "union", "cap", "olet", "weldolet", "sockolet", "gasket", "nipple", "stub", "fitting", "nozzle")) return "Pipe fitting";
            if (HasAny(s, "boltset", "bolt", "fastener", "anchor")) return "Mechanical fastener|BOLT";
            if (HasAny(s, "pipe", "tubing", "piping", "spool")) return "Pipe segment|RIGIDSEGMENT";
            if (HasAny(s, "pump", "bomba")) return "Pump";
            if (HasAny(s, "vessel", "tank", "drum", "silo", "hopper", "tower", "columnvessel", "separator")) return "Tank";
            if (HasAny(s, "exchanger", "cooler", "condenser", "reboiler")) return "Heat exchanger";
            if (HasAny(s, "compressor", "blower")) return "Compressor";
            if (HasAny(s, "filter", "strainer")) return "Filter";
            if (HasAny(s, "flowmeter", "orifice", "meter")) return "Flow meter";
            if (HasAny(s, "instrument", "gauge", "transmitter", "sensor")) return "Flow instrument";
            if (HasAny(s, "support", "hanger", "clamp", "shoe", "saddle")) return "Discrete accessory";
            if (HasAny(s, "grating", "rejilla")) return "Slab|FLOOR";
            if (HasAny(s, "stair", "ladder", "escalera")) return "Stair";
            if (HasAny(s, "railing", "handrail", "baranda")) return "Railing|HANDRAIL";
            if (HasAny(s, "footing", "foundation", "zapata")) return "Footing";
            if (HasAny(s, "column", "columna", "pedestal")) return "Column";
            if (HasAny(s, "beam", "girder", "viga", "member", "brace", "structure")) return "Beam";
            if (HasAny(s, "plate", "placa")) return "Plate";
            if (HasAny(s, "equipment", "equipo")) return "Unitary equipment";
            return null;
        }

        private static string? MapAdvanceSteel(string? objType, string? role)
        {
            string s = $"{role} {objType}".ToLowerInvariant();
            if (HasAny(s, "bolt", "anchor", "screw", "stud", "perno", "anclaje")) return "Mechanical fastener|BOLT";
            if (HasAny(s, "weld", "soldadura")) return "Fastener|WELD";
            if (HasAny(s, "column", "columna", "pilar", "post", "pedestal")) return "Column|COLUMN";
            if (HasAny(s, "brace", "bracing", "strut", "diagonal", "arriostre", "puntal", "tie", "sag rod", "girt", "purlin", "correa", "chord")) return "Member|BRACE";
            if (HasAny(s, "beam", "rafter", "girder", "joist", "viga", "lintel", "stringer")) return "Beam|BEAM";
            if (HasAny(s, "grating", "rejilla", "parrilla", "tread")) return "Slab|FLOOR";
            if (HasAny(s, "plate", "gusset", "stiffener", "end plate", "base plate", "placa", "plancha", "cartela", "folded")) return "Plate";
            if (HasAny(s, "handrail", "railing", "guardrail", "baranda", "pasamanos")) return "Railing|HANDRAIL";
            if (HasAny(s, "stair", "ladder", "escalera")) return "Stair";
            if (HasAny(s, "footing", "foundation", "concrete", "zapata")) return "Footing";
            if (HasAny(s, "cladding", "sheeting", "panel", "cobertura")) return "Covering|CLADDING";
            if (HasAny(s, "slab", "floor", "losa")) return "Slab|FLOOR";
            if (HasAny(s, "wall", "muro")) return "Wall";
            return null;
        }

        private static string? MapTekla(string? type, string? name, string? profile)
        {
            string s = $"{name} {type}".ToLowerInvariant();
            if (HasAny(s, "bolt", "nut", "washer", "anchor", "stud", "perno", "anclaje")) return "Mechanical fastener|BOLT";
            if (HasAny(s, "rebar", "reinforcing", "stirrup", "armadura", "fierro", "acero de refuerzo")) return "Reinforcing bar";
            if (HasAny(s, "weld", "soldadura")) return "Fastener|WELD";
            if (HasAny(s, "column", "columna", "pilar", "pedestal")) return "Column|COLUMN";
            if (HasAny(s, "brace", "bracing", "diagonal", "strut", "truss", "purlin", "girt", "arriostre", "correa")) return "Member";
            if (HasAny(s, "beam", "girder", "rafter", "viga", "joist", "lintel")) return "Beam|BEAM";
            if (HasAny(s, "grating", "rejilla")) return "Slab|FLOOR";
            if (HasAny(s, "plate", "plancha", "placa", "gusset", "stiffener", "cleat", "baseplate")) return "Plate";
            if (HasAny(s, "footing", "pad", "foundation", "zapata", "cimiento")) return "Footing";
            if (HasAny(s, "pile", "pilote")) return "Pile";
            if (HasAny(s, "slab", "floor", "losa")) return "Slab|FLOOR";
            if (HasAny(s, "wall", "muro")) return "Wall";
            if (HasAny(s, "handrail", "railing", "baranda")) return "Railing";
            if (HasAny(s, "stair", "ladder", "escalera")) return "Stair";
            if (!string.IsNullOrWhiteSpace(profile))
            {
                string pr = profile!.ToUpperInvariant();
                if (pr.StartsWith("PL") || pr.StartsWith("PLT") || pr.StartsWith("FL")) return "Plate";
                if (pr.StartsWith("W") || pr.StartsWith("H") || pr.StartsWith("IPE") || pr.StartsWith("HEA") || pr.StartsWith("HEB") || pr.StartsWith("C") || pr.StartsWith("L") || pr.StartsWith("HSS")) return "Member";
            }
            return null;
        }

        private static string? MapSmart3D(string? partClass, string? compType, string? equipType, string? memberType)
        {
            string s = $"{compType} {partClass} {equipType} {memberType}".ToLowerInvariant();
            if (HasAny(s, "valve", "check", "gate", "globe", "ball", "butterfly", "control")) return "Valve";
            if (HasAny(s, "elbow", "bend", "tee", "cross", "reducer", "flange", "coupling", "union", "cap", "olet", "gasket", "nozzle", "fitting")) return "Pipe fitting";
            if (HasAny(s, "pipe", "piping", "tube")) return "Pipe segment|RIGIDSEGMENT";
            if (HasAny(s, "pump")) return "Pump";
            if (HasAny(s, "vessel", "tank", "drum", "silo", "tower", "hopper", "basin")) return "Tank";
            if (HasAny(s, "exchanger", "cooler", "heater")) return "Heat exchanger";
            if (HasAny(s, "compressor")) return "Compressor";
            if (HasAny(s, "filter", "strainer")) return "Filter";
            if (HasAny(s, "instrument", "flowmeter", "gauge")) return "Flow instrument";
            if (HasAny(s, "cabletray", "cable tray", "cableway", "conduit")) return "Cable carrier segment|CABLETRAYSEGMENT";
            if (HasAny(s, "duct")) return "Duct segment";
            if (HasAny(s, "hanger", "support")) return "Discrete accessory";
            if (HasAny(s, "column")) return "Column";
            if (HasAny(s, "brace", "vertical brace", "horizontal brace", "girt", "purlin")) return "Member|BRACE";
            if (HasAny(s, "beam", "girder", "joist")) return "Beam";
            if (HasAny(s, "grating", "slab", "floor")) return "Slab|FLOOR";
            if (HasAny(s, "plate")) return "Plate";
            if (HasAny(s, "footing", "foundation", "pier", "pedestal")) return "Footing";
            if (HasAny(s, "handrail", "railing")) return "Railing";
            if (HasAny(s, "stair", "ladder")) return "Stair";
            if (HasAny(s, "wall")) return "Wall";
            if (!string.IsNullOrWhiteSpace(equipType)) return "Unitary equipment";
            return null;
        }

        private static string? MapAveva(string avevaType)
        {
            string t = avevaType.Trim().ToUpperInvariant();
            return t switch
            {
                "PIPE" or "TUBI" or "BRAN" => "Pipe segment|RIGIDSEGMENT",
                "ELBO" or "BEND" => "Pipe fitting|BEND",
                "TEE" or "OLET" or "CROS" => "Pipe fitting|JUNCTION",
                "REDU" => "Pipe fitting|TRANSITION",
                "FLAN" or "COUP" or "UNIO" or "GASK" or "CAP" or "CLOS" or "PCOM" or "NOZZ" => "Pipe fitting|CONNECTOR",
                "VALV" or "VTWA" or "VFWA" => "Valve",
                "INST" => "Flow instrument",
                "FILT" => "Filter",
                "PUMP" => "Pump",
                "VESS" or "TANK" or "CYLI" => "Tank",
                "EQUI" or "SUBE" => "Unitary equipment",
                "SCTN" or "GENSEC" => "Beam",
                "PANE" or "PLATE" => "Plate",
                "WALL" or "STWALL" => "Wall",
                "FLOOR" or "SLAB" => "Slab|FLOOR",
                "CWAY" or "CTRAY" or "TRAY" => "Cable carrier segment|CABLETRAYSEGMENT",
                "HVAC" or "DUCT" => "Duct segment",
                "HANDR" or "RPATH" => "Railing|HANDRAIL",
                "STAIR" or "LADDER" => "Stair",
                "BOLT" => "Mechanical fastener|BOLT",
                "SUPPO" or "ATTA" or "HANG" => "Discrete accessory",
                _ => null
            };
        }

        private static string MapCivil3D(string text)
        {
            string s = text.ToLowerInvariant();
            if (HasAny(s, "manhole", "buzon", "buzón", "camara", "cámara", "pozo", "arqueta", "catch basin", "structure", "inlet"))
                return "Distribution chamber|MANHOLE";
            if (HasAny(s, "pipe", "tuberia", "tubería", "culvert", "alcantarilla", "colector"))
                return "Pipe segment|CULVERT";
            if (HasAny(s, "topo", "tinn", "surface", "terrain", "superficie", "terreno"))
                return "Geographic element|TERRAIN";
            return "Civil element";
        }

        private static string? MapRevitCategory(string cat)
        {
            // Primero probar el diccionario inglés existente de RuleClassifier
            var g = RuleClassifier.Classify(Array.Empty<string?>(), cat, Array.Empty<string?>(), null);
            if (g.HasValue) return g.Value.ClassKey;

            // Categorías Revit en español y adicionales
            string c = cat.Trim();
            return c.ToLowerInvariant() switch
            {
                "muros" => "Wall",
                "suelos" => "Slab|FLOOR",
                "cubiertas" => "Roof",
                "techos" => "Covering|CEILING",
                "puertas" => "Door",
                "ventanas" => "Window",
                "escaleras" => "Stair",
                "tramos" => "Stair flight",
                "barandillas" => "Railing",
                "rampas" => "Ramp",
                "pilares" or "pilares estructurales" or "columnas" => "Column|COLUMN",
                "armazón estructural" or "armazon estructural" or "vigas" => "Beam|BEAM",
                "cimentación estructural" or "cimentacion estructural" => "Footing",
                "armadura estructural" => "Reinforcing bar",
                "conexiones estructurales" => "Fastener",
                "placas estructurales" => "Plate",
                "tuberías" or "tuberias" => "Pipe segment|RIGIDSEGMENT",
                "tuberías flexibles" or "tuberias flexibles" => "Pipe segment|FLEXIBLESEGMENT",
                "uniones de tubería" or "uniones de tuberia" => "Pipe fitting",
                "accesorios de tubería" or "accesorios de tuberia" or "pipe accessories" => "Valve",
                "conductos" => "Duct segment|RIGIDSEGMENT",
                "uniones de conducto" => "Duct fitting",
                "bandejas de cables" => "Cable carrier segment|CABLETRAYSEGMENT",
                "uniones de bandeja de cables" => "Cable carrier fitting",
                "tubos" => "Cable carrier segment|CONDUITSEGMENT",
                "uniones de tubo" => "Cable carrier fitting",
                "luminarias" => "Light fixture",
                "equipos mecánicos" or "equipos mecanicos" => "Unitary equipment",
                "equipos eléctricos" or "equipos electricos" or "electrical equipment" => "Distribution board",
                "aparatos sanitarios" => "Sanitary terminal",
                "mobiliario" => "Furniture",
                "topografía" or "topografia" or "topography" or "toposolid" or "sólidos topográficos" => "Geographic element|TERRAIN",
                "site" or "emplazamiento" => "Geographic element",
                "structural connections" => "Discrete accessory",
                "structural rebar" => "Reinforcing bar",
                "structural stiffeners" => "Plate",
                "mechanical equipment" => "Unitary equipment",
                _ => null
            };
        }

        private static AuthoringResult? ClassifyByLayer(string layer, BimSoftware sw)
        {
            string u = layer.Trim().ToUpperInvariant();
            if (u.Contains("TINN") || u.Contains("TOPO") || u.Contains("TERRAIN") || u.Contains("TERRENO") || u.Contains("SURF") || u.Contains("DTM"))
                return new AuthoringResult(sw == BimSoftware.Unknown ? BimSoftware.Civil3D : sw, "Geographic element|TERRAIN", "Capa Civil/Topografía", layer);
            if (u.Contains("CORR") || u.Contains("ROAD") || u.Contains("VIA") || u.Contains("CANAL") || u.Contains("GRAD") || u.Contains("PAVE") || u.Contains("CUNETA") || u.Contains("TALUD") || u.Contains("BERMA"))
                return new AuthoringResult(sw == BimSoftware.Unknown ? BimSoftware.Civil3D : sw, "Civil element", "Capa Civil 3D", layer);
            if (u.Contains("SSWR") || u.Contains("STRM") || u.Contains("WATR") || u.Contains("PIPE") || u.Contains("TUBER") || u.Contains("DREN"))
                return new AuthoringResult(sw == BimSoftware.Unknown ? BimSoftware.Civil3D : sw, "Pipe segment", "Capa de tubería", layer);
            return null;
        }

        private static readonly (string Word, string ClassKey)[] BilingualNameRules =
        {
            // Accesorios/conexiones primero (para que "pipe elbow" sea fitting y no pipe)
            ("valvula", "Valve"), ("válvula", "Valve"), ("valve", "Valve"),
            ("codo", "Pipe fitting|BEND"), ("elbow", "Pipe fitting|BEND"), ("bend", "Pipe fitting|BEND"),
            ("brida", "Pipe fitting|CONNECTOR"), ("flange", "Pipe fitting|CONNECTOR"),
            ("reduccion", "Pipe fitting|TRANSITION"), ("reducción", "Pipe fitting|TRANSITION"), ("reducer", "Pipe fitting|TRANSITION"),
            ("tee", "Pipe fitting|JUNCTION"), ("boquilla", "Pipe fitting|CONNECTOR"), ("nozzle", "Pipe fitting|CONNECTOR"),
            ("acople", "Pipe fitting|CONNECTOR"), ("coupling", "Pipe fitting|CONNECTOR"), ("gasket", "Pipe fitting|CONNECTOR"),
            ("perno", "Mechanical fastener|BOLT"), ("bolt", "Mechanical fastener|BOLT"), ("anclaje", "Mechanical fastener|ANCHORBOLT"), ("anchor", "Mechanical fastener|ANCHORBOLT"),
            ("bomba", "Pump"), ("pump", "Pump"),
            ("tanque", "Tank"), ("estanque", "Tank"), ("recipiente", "Tank"), ("tolva", "Tank"), ("silo", "Tank"), ("tank", "Tank"), ("vessel", "Tank"), ("hopper", "Tank"),
            ("buzon", "Distribution chamber|MANHOLE"), ("buzón", "Distribution chamber|MANHOLE"), ("manhole", "Distribution chamber|MANHOLE"), ("camara", "Distribution chamber|MANHOLE"), ("cámara", "Distribution chamber|MANHOLE"),
            ("canaleta", "Civil element"), ("canal", "Civil element"), ("sardinel", "Civil element"), ("cuneta", "Civil element"), ("berma", "Civil element"), ("curb", "Civil element"), ("culvert", "Pipe segment|CULVERT"), ("alcantarilla", "Pipe segment|CULVERT"),
            ("bolardo", "Discrete accessory"), ("bollard", "Discrete accessory"), ("soporte", "Discrete accessory"), ("support", "Discrete accessory"), ("bracket", "Discrete accessory"),
            ("grating", "Slab|FLOOR"), ("rejilla", "Slab|FLOOR"), ("parrilla", "Slab|FLOOR"),
            ("bandeja", "Cable carrier segment|CABLETRAYSEGMENT"), ("cable tray", "Cable carrier segment|CABLETRAYSEGMENT"), ("escalerilla", "Cable carrier segment|CABLETRAYSEGMENT"),
            ("tuberia", "Pipe segment"), ("tubería", "Pipe segment"), ("pipe", "Pipe segment"),
            ("ducto", "Duct segment"), ("conducto", "Duct segment"), ("duct", "Duct segment"),
            ("baranda", "Railing|HANDRAIL"), ("pasamanos", "Railing|HANDRAIL"), ("handrail", "Railing|HANDRAIL"), ("railing", "Railing"), ("guardrail", "Railing|GUARDRAIL"),
            ("escalera", "Stair"), ("stair", "Stair"), ("stairs", "Stair"), ("ladder", "Stair"),
            ("zapata", "Footing"), ("cimiento", "Footing"), ("cimentacion", "Footing"), ("cimentación", "Footing"), ("footing", "Footing"), ("foundation", "Footing"),
            ("pilote", "Pile"), ("pile", "Pile"),
            ("pedestal", "Column|COLUMN"), ("columna", "Column|COLUMN"), ("pilar", "Column|COLUMN"), ("column", "Column|COLUMN"),
            ("viga", "Beam|BEAM"), ("correa", "Beam"), ("vigueta", "Beam"), ("beam", "Beam|BEAM"), ("girder", "Beam"), ("purlin", "Beam"), ("joist", "Beam"),
            ("arriostre", "Member|BRACE"), ("puntal", "Member|STRUT"), ("diagonal", "Member|BRACE"), ("brace", "Member|BRACE"), ("truss", "Member"),
            ("plancha", "Plate"), ("placa", "Plate"), ("cartela", "Plate"), ("plate", "Plate"), ("gusset", "Plate"),
            ("losa", "Slab|FLOOR"), ("piso", "Slab|FLOOR"), ("radier", "Slab|BASESLAB"), ("slab", "Slab"), ("floor", "Slab|FLOOR"), ("deck", "Slab"),
            ("muro", "Wall"), ("pared", "Wall"), ("tabique", "Wall"), ("wall", "Wall"),
            ("puerta", "Door"), ("door", "Door"), ("porton", "Door|GATE"), ("portón", "Door|GATE"),
            ("ventana", "Window"), ("window", "Window"),
            ("techo", "Roof"), ("cubierta", "Roof"), ("roof", "Roof"),
            ("cielo raso", "Covering|CEILING"), ("ceiling", "Covering|CEILING"), ("revestimiento", "Covering"), ("cladding", "Covering|CLADDING"),
            ("luminaria", "Light fixture"), ("luminaire", "Light fixture"),
            ("tablero", "Distribution board"), ("switchboard", "Distribution board"),
            ("transformador", "Transformer"), ("transformer", "Transformer"),
            ("motor", "Electric motor"),
        };

        private static AuthoringResult? ClassifyByBilingualName(List<string?> names, (double X, double Y, double Z)? size, BimSoftware sw)
        {
            foreach (var raw in names)
            {
                if (string.IsNullOrWhiteSpace(raw)) continue;
                string norm = NormaliseText(raw!);
                foreach (var (word, classKey) in BilingualNameRules)
                {
                    if (ContainsPhrase(norm, word))
                    {
                        // Veto geométrico solo para muros/losas diminutos (como piezas de tornillería)
                        if (size is { } s)
                        {
                            var dims = new[] { s.X, s.Y, s.Z }.OrderBy(v => v).ToArray();
                            string f = TypeMapping.Friendly(classKey);
                            if ((f == "Wall" || f == "Slab" || f == "Roof") && dims[2] < 0.25) continue;
                        }
                        return new AuthoringResult(sw, classKey, "Regla bilingüe por nombre", raw!.Trim());
                    }
                }
            }
            return null;
        }

        /// <summary>
        /// Completa automáticamente roles semánticos vacíos (Type, Level, Material, Classification,
        /// Name y Group/IfcSystem) a partir de las propiedades recolectadas de cualquier software BIM.
        /// </summary>
        public static void FillMissingRoles(List<IfcProp>? props, ref string name, ref string typeName, ref string level, ref string material, ref string classCode, ref string groupName)
        {
            if (props == null || props.Count == 0) return;

            bool needType = string.IsNullOrWhiteSpace(typeName);
            bool needLevel = string.IsNullOrWhiteSpace(level);
            bool needMat = string.IsNullOrWhiteSpace(material);
            bool needClass = string.IsNullOrWhiteSpace(classCode);
            bool needGroup = string.IsNullOrWhiteSpace(groupName);
            bool needName = string.IsNullOrWhiteSpace(name) || IsGenericNodeLabel(name);

            foreach (var p in props)
            {
                if (string.IsNullOrWhiteSpace(p.Value)) continue;
                string n = p.Name;
                string c = p.Pset;

                if (needName && (n.Equals("Tag", StringComparison.OrdinalIgnoreCase)
                                 || n.Equals("Name", StringComparison.OrdinalIgnoreCase) && (c.Equals("Element", StringComparison.OrdinalIgnoreCase) || c.Equals("Tekla", StringComparison.OrdinalIgnoreCase))
                                 || n.Equals("SubassemblyName", StringComparison.OrdinalIgnoreCase)
                                 || n.Equals("ShortDescription", StringComparison.OrdinalIgnoreCase)
                                 || n.Equals("Assembly Mark", StringComparison.OrdinalIgnoreCase)))
                {
                    if (!IsGenericNodeLabel(p.Value)) { name = p.Value.Trim(); needName = false; }
                }

                if (needType && (n.Equals("Type", StringComparison.OrdinalIgnoreCase)
                                 || n.Equals("Section Name", StringComparison.OrdinalIgnoreCase)
                                 || n.Equals("Profile", StringComparison.OrdinalIgnoreCase)
                                 || n.Equals("ShortDescription", StringComparison.OrdinalIgnoreCase)
                                 || n.Equals("Part Class", StringComparison.OrdinalIgnoreCase)
                                 || n.Equals("AssemblyName", StringComparison.OrdinalIgnoreCase)
                                 || n.Equals("Family and Type", StringComparison.OrdinalIgnoreCase)))
                {
                    if (!p.Value.Equals("8mm Head", StringComparison.OrdinalIgnoreCase))
                    {
                        typeName = p.Value.Trim();
                        needType = false;
                    }
                }

                if (needLevel && (n.Equals("Level", StringComparison.OrdinalIgnoreCase)
                                  || n.Equals("Base Level", StringComparison.OrdinalIgnoreCase)
                                  || n.Equals("Reference Level", StringComparison.OrdinalIgnoreCase)
                                  || n.Equals("Base Constraint", StringComparison.OrdinalIgnoreCase)
                                  || n.Equals("Schedule Level", StringComparison.OrdinalIgnoreCase)
                                  || n.Equals("Zone", StringComparison.OrdinalIgnoreCase)
                                  || n.Equals("Nivel", StringComparison.OrdinalIgnoreCase)
                                  || (n.Equals("Name", StringComparison.OrdinalIgnoreCase)
                                      && (c.Equals("Level", StringComparison.OrdinalIgnoreCase)
                                          || c.Equals("Base Level", StringComparison.OrdinalIgnoreCase)
                                          || c.Equals("Reference Level", StringComparison.OrdinalIgnoreCase)
                                          || c.Equals("Base Constraint", StringComparison.OrdinalIgnoreCase)))))
                {
                    level = p.Value.Trim();
                    needLevel = false;
                }

                if (needMat && (n.Equals("Structural Material", StringComparison.OrdinalIgnoreCase)
                                || n.Equals("Material", StringComparison.OrdinalIgnoreCase)
                                || n.Equals("Material Grade", StringComparison.OrdinalIgnoreCase)
                                || n.Equals("Matref", StringComparison.OrdinalIgnoreCase)
                                || (n.Equals("Name", StringComparison.OrdinalIgnoreCase) && c.Equals("Structural Material", StringComparison.OrdinalIgnoreCase))
                                || (n.Equals("Nombre", StringComparison.OrdinalIgnoreCase) && c.Equals("Revit Material", StringComparison.OrdinalIgnoreCase))))
                {
                    if (!p.Value.Equals("ByLayer", StringComparison.OrdinalIgnoreCase)
                        && !p.Value.StartsWith("Índice de color", StringComparison.OrdinalIgnoreCase))
                    {
                        material = p.Value.Trim();
                        needMat = false;
                    }
                }

                if (needClass && (n.Equals("Assembly Code", StringComparison.OrdinalIgnoreCase)
                                  || n.Equals("Classification Number", StringComparison.OrdinalIgnoreCase)
                                  || n.Equals("Keynote", StringComparison.OrdinalIgnoreCase)
                                  || n.Equals("Uniclass", StringComparison.OrdinalIgnoreCase)
                                  || n.Equals("OmniClass", StringComparison.OrdinalIgnoreCase)))
                {
                    classCode = p.Value.Trim();
                    needClass = false;
                }

                if (needGroup && (n.Equals("LineNumberTag", StringComparison.OrdinalIgnoreCase)
                                  || n.Equals("Pipeline", StringComparison.OrdinalIgnoreCase)
                                  || n.Equals("System Path", StringComparison.OrdinalIgnoreCase)
                                  || n.Equals("Network Name", StringComparison.OrdinalIgnoreCase)
                                  || n.Equals("CorridorName", StringComparison.OrdinalIgnoreCase)
                                  || n.Equals("System Name", StringComparison.OrdinalIgnoreCase)))
                {
                    groupName = p.Value.Trim();
                    needGroup = false;
                }
            }
        }

        // ── Helpers de detección ────────────────────────────────────────────────────────────

        private static bool IsPlant3DCategory(string intName, string dispName) =>
            dispName.IndexOf("Plant 3D", StringComparison.OrdinalIgnoreCase) >= 0
            || intName.IndexOf("P3d", StringComparison.OrdinalIgnoreCase) >= 0
            || intName.IndexOf("AcPp", StringComparison.OrdinalIgnoreCase) >= 0;

        private static bool IsAdvanceSteelCategory(string intName, string dispName) =>
            dispName.IndexOf("Advance Steel", StringComparison.OrdinalIgnoreCase) >= 0
            || intName.IndexOf("Ast", StringComparison.OrdinalIgnoreCase) == 0;

        private static bool IsTeklaCategory(string intName, string dispName) =>
            dispName.IndexOf("Tekla", StringComparison.OrdinalIgnoreCase) >= 0
            || intName.IndexOf("Tekla", StringComparison.OrdinalIgnoreCase) >= 0;

        private static bool IsSmart3DCategory(string intName, string dispName) =>
            dispName.IndexOf("SmartPlant", StringComparison.OrdinalIgnoreCase) >= 0
            || dispName.IndexOf("Smart 3D", StringComparison.OrdinalIgnoreCase) >= 0
            || dispName.Equals("SP3D", StringComparison.OrdinalIgnoreCase)
            || intName.IndexOf("SP3D", StringComparison.OrdinalIgnoreCase) >= 0;

        private static bool IsAvevaCategory(string intName, string dispName) =>
            dispName.IndexOf("PDMS", StringComparison.OrdinalIgnoreCase) >= 0
            || dispName.IndexOf("AVEVA", StringComparison.OrdinalIgnoreCase) >= 0
            || dispName.Equals("E3D", StringComparison.OrdinalIgnoreCase)
            || intName.IndexOf("PDMS", StringComparison.OrdinalIgnoreCase) >= 0;

        private static bool IsCivil3DCategory(string intName, string dispName) =>
            dispName.IndexOf("Corridor", StringComparison.OrdinalIgnoreCase) >= 0
            || dispName.IndexOf("Civil 3D", StringComparison.OrdinalIgnoreCase) >= 0
            || intName.Equals("AecDbPropertySet", StringComparison.OrdinalIgnoreCase)
            || intName.IndexOf("Aecc", StringComparison.OrdinalIgnoreCase) >= 0;

        private static bool IsCivilLayer(string layer)
        {
            string u = layer.ToUpperInvariant();
            return u.Contains("TINN") || u.Contains("TOPO") || u.StartsWith("C-") || u.Contains("CORR") || u.Contains("CANAL");
        }

        private static bool IsSpatialClass(string? cn) =>
            cn != null && (cn.StartsWith("IfcBuildingStorey", StringComparison.OrdinalIgnoreCase)
                           || (cn.StartsWith("IfcBuilding", StringComparison.OrdinalIgnoreCase) && !cn.StartsWith("IfcBuildingElement", StringComparison.OrdinalIgnoreCase))
                           || cn.StartsWith("IfcSite", StringComparison.OrdinalIgnoreCase)
                           || cn.StartsWith("IfcProject", StringComparison.OrdinalIgnoreCase)
                           || cn.StartsWith("IfcSpace", StringComparison.OrdinalIgnoreCase));

        private static bool IsGenericNodeLabel(string s)
        {
            string t = s.Trim();
            return t.Length == 0
                   || t.Equals("Solid", StringComparison.OrdinalIgnoreCase)
                   || t.Equals("3D Solid", StringComparison.OrdinalIgnoreCase)
                   || t.Equals("Block", StringComparison.OrdinalIgnoreCase)
                   || t.Equals("Insert", StringComparison.OrdinalIgnoreCase)
                   || t.Equals("PolyLine", StringComparison.OrdinalIgnoreCase)
                   || t.Equals("3D Face Set", StringComparison.OrdinalIgnoreCase)
                   || t.Equals("Conjunto de caras 3D", StringComparison.OrdinalIgnoreCase)
                   || t.Equals("Geometry", StringComparison.OrdinalIgnoreCase)
                   || t.Equals("Geometría", StringComparison.OrdinalIgnoreCase)
                   || t.Equals("Generic Models", StringComparison.OrdinalIgnoreCase)
                   || t.Equals("Modelos genéricos", StringComparison.OrdinalIgnoreCase);
        }

        private static bool HasAny(string haystack, params string[] needles)
        {
            foreach (var n in needles)
                if (haystack.IndexOf(n, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return false;
        }

        private static string NormaliseText(string text)
        {
            var chars = text.Select(c => char.IsLetterOrDigit(c) ? char.ToLowerInvariant(c) : ' ').ToArray();
            return " " + new string(chars) + " ";
        }

        private static bool ContainsPhrase(string norm, string phrase) =>
            norm.IndexOf(" " + phrase + " ", StringComparison.Ordinal) >= 0;
    }
}
