using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

namespace Gabotoxic.NwdToIfc.Data
{
    /// <summary>
    /// Enriquecedor automático de Property Sets estándar buildingSMART IFC4 para NWD to IFC Gabotoxic.
    ///
    /// Filosofía "Conservar nativo + Poblar estándar IFC":
    ///   • Mantiene intactas las pestañas originales del software BIM (Plant 3D, Advance Steel, Tekla,
    ///     Revit, Civil 3D, Smart 3D, AVEVA E3D) para no perder ningún dato nativo.
    ///   • Adicionalmente genera el Pset_*Common oficial correspondiente a la entidad IFC clasificada,
    ///     con valores tipados numéricos/booleanos limpios cuando corresponde.
    /// </summary>
    public static class StandardPsetEnricher
    {
        public static bool Enabled = true;
        public static bool WriteAuditPset = true;

        private static readonly Regex UnitNumRegex = new Regex(
            @"^\s*([+-]?\d+(?:[.,]\d+)?)\s*(mm|cm|m|in|ft|kg|lb|mpa|bar|psi|kpa|deg|°)?\s*$",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        /// <summary>
        /// Agrega el Pset estándar buildingSMART correspondiente a <paramref name="classKey"/>
        /// leyendo los valores desde las propiedades nativas ya recolectadas.
        /// </summary>
        public static List<IfcProp>? Enrich(
            List<IfcProp>? props,
            string? classKey,
            AuthoringResult? authoring,
            string typeName,
            string materialName)
        {
            if (props == null) return null;
            if (!Enabled && !WriteAuditPset) return props;

            if (WriteAuditPset && authoring.HasValue)
            {
                var a = authoring.Value;
                if (a.Software != BimSoftware.Unknown)
                    AddIfMissing(props, RuleClassifier.AuditPset, "SoftwareOrigen", AuthoringEngine.DisplayName(a.Software), PropKind.Text);
                AddIfMissing(props, RuleClassifier.AuditPset, "ReglaClasificacion", a.Rule, PropKind.Text);
                if (!string.IsNullOrWhiteSpace(a.Evidence))
                    AddIfMissing(props, RuleClassifier.AuditPset, "Evidencia", a.Evidence, PropKind.Text);
            }

            if (!Enabled) return props;

            string friendly = TypeMapping.Friendly(classKey);
            string pset = StandardCommonPsetFor(friendly);
            if (string.IsNullOrEmpty(pset)) return props;

            // 1. Reference (común a casi todos los Pset_*Common)
            string reference = !string.IsNullOrWhiteSpace(typeName)
                ? typeName
                : FindFirst(props, "Reference", "Type", "Section Name", "Profile", "ShortDescription", "AssemblyName", "Tag", "Mark");
            if (!string.IsNullOrWhiteSpace(reference))
                AddIfMissing(props, pset, "Reference", reference, PropKind.Text);

            // 2. Status (Phase Created / Phase / Status)
            string status = FindFirst(props, "Status", "Phase Created", "Phase", "Estado");
            if (!string.IsNullOrWhiteSpace(status))
                AddIfMissing(props, pset, "Status", NormalizeStatus(status), PropKind.Text);

            // 3. Propiedades específicas por familia de entidad IFC4
            switch (pset)
            {
                case "Pset_WallCommon":
                case "Pset_SlabCommon":
                case "Pset_BeamCommon":
                case "Pset_ColumnCommon":
                case "Pset_MemberCommon":
                case "Pset_PlateCommon":
                case "Pset_FootingCommon":
                case "Pset_PileCommon":
                case "Pset_RoofCommon":
                case "Pset_CoveringCommon":
                    PopulateStructuralCommon(props, pset);
                    break;

                case "Pset_PipeSegmentTypeCommon":
                case "Pset_PipeFittingTypeCommon":
                case "Pset_ValveTypeCommon":
                case "Pset_PumpTypeCommon":
                case "Pset_TankTypeCommon":
                    PopulatePipingCommon(props, pset, materialName);
                    break;

                case "Pset_MechanicalFastenerBolt":
                    PopulateFastenerCommon(props, pset, materialName);
                    break;

                case "Pset_CableCarrierSegmentTypeCommon":
                case "Pset_DuctSegmentTypeCommon":
                    PopulateMepCarrierCommon(props, pset, materialName);
                    break;

                case "Pset_CivilElementCommon":
                    PopulateCivilCommon(props, pset);
                    break;

                case "Pset_DistributionChamberElementTypeManhole":
                    PopulateManholeCommon(props, pset, materialName);
                    break;
            }

            return props;
        }

        private static string StandardCommonPsetFor(string friendly) => friendly switch
        {
            "Wall" or "Wall (standard case)" => "Pset_WallCommon",
            "Slab" => "Pset_SlabCommon",
            "Beam" => "Pset_BeamCommon",
            "Column" => "Pset_ColumnCommon",
            "Member" => "Pset_MemberCommon",
            "Plate" => "Pset_PlateCommon",
            "Footing" => "Pset_FootingCommon",
            "Pile" => "Pset_PileCommon",
            "Roof" => "Pset_RoofCommon",
            "Covering" => "Pset_CoveringCommon",
            "Door" => "Pset_DoorCommon",
            "Window" => "Pset_WindowCommon",
            "Railing" => "Pset_RailingCommon",
            "Stair" or "Stair flight" => "Pset_StairCommon",
            "Pipe segment" => "Pset_PipeSegmentTypeCommon",
            "Pipe fitting" => "Pset_PipeFittingTypeCommon",
            "Valve" => "Pset_ValveTypeCommon",
            "Pump" => "Pset_PumpTypeCommon",
            "Tank" => "Pset_TankTypeCommon",
            "Duct segment" => "Pset_DuctSegmentTypeCommon",
            "Cable carrier segment" => "Pset_CableCarrierSegmentTypeCommon",
            "Mechanical fastener" => "Pset_MechanicalFastenerBolt",
            "Civil element" => "Pset_CivilElementCommon",
            "Distribution chamber" => "Pset_DistributionChamberElementTypeManhole",
            _ => "Pset_BuildingElementProxyCommon"
        };

        private static void PopulateStructuralCommon(List<IfcProp> props, string pset)
        {
            string func = FindFirst(props, "Function", "Función", "IsExternal");
            if (!string.IsNullOrWhiteSpace(func))
            {
                bool isExt = func.IndexOf("Exterior", StringComparison.OrdinalIgnoreCase) >= 0 || func.Equals("T", StringComparison.OrdinalIgnoreCase) || func.Equals("True", StringComparison.OrdinalIgnoreCase);
                bool isInt = func.IndexOf("Interior", StringComparison.OrdinalIgnoreCase) >= 0 || func.Equals("F", StringComparison.OrdinalIgnoreCase) || func.Equals("False", StringComparison.OrdinalIgnoreCase);
                if (isExt || isInt) AddIfMissing(props, pset, "IsExternal", isExt ? "T" : "F", PropKind.Boolean);
            }

            string structural = FindFirst(props, "Structural", "LoadBearing", "Estructural");
            if (!string.IsNullOrWhiteSpace(structural))
            {
                if (structural.Equals("T", StringComparison.OrdinalIgnoreCase) || structural.Equals("True", StringComparison.OrdinalIgnoreCase))
                    AddIfMissing(props, pset, "LoadBearing", "T", PropKind.Boolean);
                else if (structural.Equals("F", StringComparison.OrdinalIgnoreCase) || structural.Equals("False", StringComparison.OrdinalIgnoreCase))
                    AddIfMissing(props, pset, "LoadBearing", "F", PropKind.Boolean);
            }

            string fire = FindFirst(props, "Fire Rating", "FireRating", "Resistencia al fuego");
            if (!string.IsNullOrWhiteSpace(fire)) AddIfMissing(props, pset, "FireRating", fire, PropKind.Text);

            if (pset == "Pset_BeamCommon" || pset == "Pset_MemberCommon")
            {
                string span = FindFirstExcludingPsetPrefix(props, "Rebar Cover", "Span", "Cut Length", "Length", "Longitud");
                if (TryParseMeasure(span, out var spanVal)) AddIfMissing(props, pset, "Span", spanVal, PropKind.Real);
            }
        }

        private static void PopulatePipingCommon(List<IfcProp> props, string pset, string materialName)
        {
            string nd = FindFirst(props, "NominalDiameter", "Nominal Diameter", "NPD", "Bore", "Size", "Diameter", "Diámetro");
            if (!string.IsNullOrWhiteSpace(nd))
            {
                if (TryParseMeasure(nd, out var num)) AddIfMissing(props, pset, pset == "Pset_ValveTypeCommon" ? "Size" : "NominalDiameter", num, PropKind.Real);
                else AddIfMissing(props, pset, pset == "Pset_ValveTypeCommon" ? "Size" : "NominalDiameter", nd, PropKind.Text);
            }

            string wall = FindFirst(props, "WallThickness", "Wall Thickness", "Thickness", "Schedule", "Espesor");
            if (TryParseMeasure(wall, out var wallNum)) AddIfMissing(props, pset, "WallThickness", wallNum, PropKind.Real);

            string press = FindFirst(props, "PressureClass", "Pressure Class", "Rating", "Class", "Spec");
            if (!string.IsNullOrWhiteSpace(press)) AddIfMissing(props, pset, pset == "Pset_PipeFittingTypeCommon" ? "PressureClass" : "WorkingPressure", press, PropKind.Text);

            string mat = !string.IsNullOrWhiteSpace(materialName) ? materialName : FindFirst(props, "Material", "Material Grade", "Matref", "MaterialCode");
            if (!string.IsNullOrWhiteSpace(mat)) AddIfMissing(props, pset, "Material", mat, PropKind.Text);
        }

        private static void PopulateFastenerCommon(List<IfcProp> props, string pset, string materialName)
        {
            string dia = FindFirst(props, "NominalDiameter", "Diameter", "Bolt Diameter", "Diámetro");
            if (TryParseMeasure(dia, out var dVal)) AddIfMissing(props, pset, "NominalDiameter", dVal, PropKind.Real);

            string len = FindFirst(props, "Length", "Bolt Length", "Longitud");
            if (TryParseMeasure(len, out var lVal)) AddIfMissing(props, pset, "Length", lVal, PropKind.Real);

            string mat = !string.IsNullOrWhiteSpace(materialName) ? materialName : FindFirst(props, "Material", "Bolt Grade", "Grade");
            if (!string.IsNullOrWhiteSpace(mat)) AddIfMissing(props, pset, "Material", mat, PropKind.Text);
        }

        private static void PopulateMepCarrierCommon(List<IfcProp> props, string pset, string materialName)
        {
            string w = FindFirst(props, "Width", "Ancho", "NominalWidth");
            if (TryParseMeasure(w, out var wVal)) AddIfMissing(props, pset, pset == "Pset_DuctSegmentTypeCommon" ? "NominalDiameterOrWidth" : "NominalWidth", wVal, PropKind.Real);

            string h = FindFirst(props, "Height", "Altura", "NominalHeight");
            if (TryParseMeasure(h, out var hVal)) AddIfMissing(props, pset, "NominalHeight", hVal, PropKind.Real);

            if (!string.IsNullOrWhiteSpace(materialName)) AddIfMissing(props, pset, "Material", materialName, PropKind.Text);
        }

        private static void PopulateCivilCommon(List<IfcProp> props, string pset)
        {
            CopyIfFound(props, pset, "CorridorName", "CorridorName");
            CopyIfFound(props, pset, "BaselineName", "BaselineName");
            CopyIfFound(props, pset, "AssemblyName", "AssemblyName");
            CopyIfFound(props, pset, "SubassemblyName", "SubassemblyName");
            CopyIfFound(props, pset, "StartStation", "StartStation", "AssemblyStartStation");
            CopyIfFound(props, pset, "EndStation", "EndStation", "AssemblyEndStation");
            CopyIfFound(props, pset, "CodeName", "CodeName");
        }

        private static void PopulateManholeCommon(List<IfcProp> props, string pset, string materialName)
        {
            string inv = FindFirst(props, "Invert Elevation", "InvertLevel", "Cota de fondo");
            if (TryParseMeasure(inv, out var invVal)) AddIfMissing(props, pset, "InvertLevel", invVal, PropKind.Real);
            if (!string.IsNullOrWhiteSpace(materialName)) AddIfMissing(props, pset, "WallMaterial", materialName, PropKind.Text);
        }

        private static void CopyIfFound(List<IfcProp> props, string targetPset, string targetName, params string[] srcNames)
        {
            string val = FindFirst(props, srcNames);
            if (!string.IsNullOrWhiteSpace(val)) AddIfMissing(props, targetPset, targetName, val, PropKind.Text);
        }

        private static string FindFirst(List<IfcProp> props, params string[] names)
            => FindFirstExcludingPsetPrefix(props, null, names);

        private static string FindFirstExcludingPsetPrefix(List<IfcProp> props, string? excludePsetPrefix, params string[] names)
        {
            foreach (var n in names)
            {
                for (int i = 0; i < props.Count; i++)
                {
                    if (excludePsetPrefix != null && props[i].Pset.StartsWith(excludePsetPrefix, StringComparison.OrdinalIgnoreCase))
                        continue;
                    if (string.Equals(props[i].Name, n, StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(props[i].Value))
                        return props[i].Value.Trim();
                }
            }
            return "";
        }

        private static void AddIfMissing(List<IfcProp> props, string pset, string name, string value, PropKind kind)
        {
            if (string.IsNullOrWhiteSpace(value)) return;
            for (int i = 0; i < props.Count; i++)
                if (string.Equals(props[i].Pset, pset, StringComparison.OrdinalIgnoreCase)
                    && string.Equals(props[i].Name, name, StringComparison.OrdinalIgnoreCase))
                    return;
            props.Add(new IfcProp { Pset = pset, Name = name, Value = value, Kind = kind });
        }

        private static string NormalizeStatus(string raw)
        {
            string s = raw.Trim().ToUpperInvariant();
            if (s.Contains("NEW") || s.Contains("NUEV")) return "NEW";
            if (s.Contains("EXIST")) return "EXISTING";
            if (s.Contains("DEMOL")) return "DEMOLISH";
            if (s.Contains("TEMP")) return "TEMPORARY";
            return raw.Trim();
        }

        /// <summary>Extrae un valor numérico limpio de cadenas como "150 mm", "6 in", "0.25".</summary>
        public static bool TryParseMeasure(string raw, out string invariantNumber)
        {
            invariantNumber = "";
            if (string.IsNullOrWhiteSpace(raw)) return false;
            var m = UnitNumRegex.Match(raw);
            if (!m.Success) return false;
            string num = m.Groups[1].Value.Replace(',', '.');
            if (!double.TryParse(num, NumberStyles.Float, CultureInfo.InvariantCulture, out double v)) return false;
            invariantNumber = v.ToString("R", CultureInfo.InvariantCulture);
            return true;
        }
    }
}
