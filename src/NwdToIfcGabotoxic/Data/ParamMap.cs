using System;
using System.Collections.Generic;
using System.Linq;

namespace Gabotoxic.NwdToIfc.Data
{
    /// <summary>Regla de mapeo de parámetros: copia o mueve una propiedad nativa a un Pset estándar IFC.</summary>
    public sealed class ParamMapRule
    {
        public string SourceCategory = ""; // categoría origen (vacío = cualquiera)
        public string Source = "";         // propiedad origen (insensible a mayúsculas)
        public string TargetPset = "";     // Pset destino (vacío = mantener original)
        public string TargetName = "";     // nombre destino (vacío = mantener original)
    }

    /// <summary>
    /// Catálogo ampliado de Property Sets estándar buildingSMART IFC4 (arquitectura, estructura,
    /// acero, planta industrial / piping, MEP, eléctrico e infraestructura civil).
    /// </summary>
    public static class PsetCatalog
    {
        /// <summary>
        /// Cuando es true (por defecto en NWD to IFC Gabotoxic), las reglas de mapeo COPIAN la
        /// propiedad al Pset estándar IFC conservando intacta la propiedad en su pestaña nativa.
        /// </summary>
        public static bool KeepOriginalOnMap = true;

        public static readonly Dictionary<string, string[]> Common = new(StringComparer.OrdinalIgnoreCase)
        {
            { "Pset_WallCommon", new[] { "Reference", "Status", "IsExternal", "LoadBearing", "FireRating", "AcousticRating", "ThermalTransmittance", "Combustible", "Compartmentation", "ExtendToStructure" } },
            { "Pset_SlabCommon", new[] { "Reference", "Status", "IsExternal", "LoadBearing", "FireRating", "AcousticRating", "ThermalTransmittance", "Combustible", "PitchAngle" } },
            { "Pset_BeamCommon", new[] { "Reference", "Status", "IsExternal", "LoadBearing", "FireRating", "Span", "Slope", "Roll" } },
            { "Pset_ColumnCommon", new[] { "Reference", "Status", "IsExternal", "LoadBearing", "FireRating", "Slope", "Roll" } },
            { "Pset_MemberCommon", new[] { "Reference", "Status", "IsExternal", "LoadBearing", "FireRating", "Span", "Slope", "Roll" } },
            { "Pset_PlateCommon", new[] { "Reference", "Status", "IsExternal", "LoadBearing", "FireRating", "AcousticRating", "ThermalTransmittance" } },
            { "Pset_FootingCommon", new[] { "Reference", "Status", "LoadBearing" } },
            { "Pset_PileCommon", new[] { "Reference", "Status", "LoadBearing" } },
            { "Pset_RailingCommon", new[] { "Reference", "Status", "Height", "Diameter", "IsExternal" } },
            { "Pset_StairCommon", new[] { "Reference", "Status", "NumberOfRiser", "NumberOfTreads", "RiserHeight", "TreadLength", "IsExternal" } },
            { "Pset_CoveringCommon", new[] { "Reference", "Status", "IsExternal", "FireRating", "AcousticRating", "ThermalTransmittance", "Combustible", "Finish", "TotalThickness" } },
            { "Pset_RoofCommon", new[] { "Reference", "Status", "IsExternal", "FireRating", "AcousticRating", "ThermalTransmittance", "Combustible", "ProjectedArea", "TotalArea" } },
            { "Pset_DoorCommon", new[] { "Reference", "Status", "FireRating", "AcousticRating", "SecurityRating", "IsExternal", "ThermalTransmittance", "FireExit", "SelfClosing" } },
            { "Pset_WindowCommon", new[] { "Reference", "Status", "FireRating", "AcousticRating", "SecurityRating", "IsExternal", "ThermalTransmittance", "GlazingAreaFraction" } },
            { "Pset_SpaceCommon", new[] { "Reference", "IsExternal", "GrossPlannedArea", "NetPlannedArea", "PubliclyAccessible", "Category" } },
            { "Pset_BuildingElementProxyCommon", new[] { "Reference", "Status", "IsExternal", "LoadBearing" } },
            // Planta industrial / Piping / MEP
            { "Pset_PipeSegmentTypeCommon", new[] { "Reference", "Status", "WorkingPressure", "PressureRange", "NominalDiameter", "InnerDiameter", "OuterDiameter", "WallThickness", "Material" } },
            { "Pset_PipeFittingTypeCommon", new[] { "Reference", "Status", "PressureClass", "NominalDiameter", "Material" } },
            { "Pset_ValveTypeCommon", new[] { "Reference", "Status", "ValveMechanism", "ValveOperation", "ValvePattern", "Size", "WorkingPressure", "Material" } },
            { "Pset_PumpTypeCommon", new[] { "Reference", "Status", "FlowRateRange", "FlowResistanceRange", "ConnectionSize", "NetPositiveSuctionHead", "Material" } },
            { "Pset_TankTypeCommon", new[] { "Reference", "Status", "StorageType", "NominalCapacity", "NominalLengthOrDiameter", "NominalWidthOrDiameter", "NominalDepth", "Material" } },
            { "Pset_HeatExchangerTypeCommon", new[] { "Reference", "Status", "Arrangement", "Material" } },
            { "Pset_CompressorTypeCommon", new[] { "Reference", "Status", "PowerSource", "NominalCapacity", "Material" } },
            { "Pset_DuctSegmentTypeCommon", new[] { "Reference", "Status", "Shape", "NominalDiameterOrWidth", "NominalHeight", "Material" } },
            { "Pset_CableCarrierSegmentTypeCommon", new[] { "Reference", "Status", "NominalWidth", "NominalHeight", "Material" } },
            // Acero y conexiones
            { "Pset_MechanicalFastenerBolt", new[] { "NominalDiameter", "Length", "ThreadLength", "ThreadDiameter", "NutsCount", "WashersCount", "Material" } },
            { "Pset_DiscreteAccessoryFixingSocket", new[] { "Reference", "Status", "Material" } },
            // Civil / Infraestructura
            { "Pset_DistributionChamberElementTypeManhole", new[] { "InvertLevel", "SoffitLevel", "WallMaterial", "WallThickness", "BaseMaterial", "BaseThickness", "AccessCoverMaterial", "AccessLengthOrRadius", "AccessWidth" } },
            { "Pset_CivilElementCommon", new[] { "Reference", "Status", "CorridorName", "BaselineName", "AssemblyName", "SubassemblyName", "StartStation", "EndStation" } },
            // Fabricante
            { "Pset_ManufacturerTypeInformation", new[] { "GlobalTradeItemNumber", "ArticleNumber", "ModelReference", "ModelLabel", "Manufacturer", "ProductionYear", "AssemblyPlace" } },
            { "Pset_ManufacturerOccurrence", new[] { "AcquisitionDate", "BarCode", "SerialNumber", "BatchReference", "AssemblyPlace" } },
        };

        public static List<string> PsetNames() => Common.Keys.OrderBy(k => k, StringComparer.OrdinalIgnoreCase).ToList();

        public static List<string> AllParamNames() =>
            Common.Values.SelectMany(v => v).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(s => s, StringComparer.OrdinalIgnoreCase).ToList();

        /// <summary>Aplica reglas de mapeo de parámetros (copia o reubica según <see cref="KeepOriginalOnMap"/>).</summary>
        public static void Apply(List<IfcProp> props, List<ParamMapRule>? rules)
        {
            if (rules == null || rules.Count == 0 || props.Count == 0) return;
            var bySource = IndexFor(rules);
            List<IfcProp>? additions = null;
            int count = props.Count;
            for (int i = 0; i < count; i++)
            {
                var p = props[i];
                if (!bySource.TryGetValue(p.Name, out var candidates)) continue;
                foreach (var r in candidates)
                {
                    if (!string.IsNullOrWhiteSpace(r.SourceCategory) && !string.Equals(p.Pset, r.SourceCategory, StringComparison.OrdinalIgnoreCase)) continue;
                    string targetPset = !string.IsNullOrWhiteSpace(r.TargetPset) ? r.TargetPset.Trim() : p.Pset;
                    string targetName = !string.IsNullOrWhiteSpace(r.TargetName) ? r.TargetName.Trim() : p.Name;
                    if (KeepOriginalOnMap && (!string.Equals(targetPset, p.Pset, StringComparison.OrdinalIgnoreCase) || !string.Equals(targetName, p.Name, StringComparison.OrdinalIgnoreCase)))
                    {
                        additions ??= new List<IfcProp>();
                        additions.Add(new IfcProp { Pset = targetPset, Name = targetName, Value = p.Value, Kind = p.Kind });
                    }
                    else
                    {
                        p.Pset = targetPset;
                        p.Name = targetName;
                    }
                    break;
                }
            }
            if (additions != null) props.AddRange(additions);
        }

        private static List<ParamMapRule>? _indexedRules;
        private static int _indexedCount;
        private static Dictionary<string, List<ParamMapRule>> _index = new(StringComparer.OrdinalIgnoreCase);

        private static Dictionary<string, List<ParamMapRule>> IndexFor(List<ParamMapRule> rules)
        {
            if (ReferenceEquals(rules, _indexedRules) && rules.Count == _indexedCount) return _index;
            var index = new Dictionary<string, List<ParamMapRule>>(StringComparer.OrdinalIgnoreCase);
            foreach (var r in rules)
            {
                if (string.IsNullOrWhiteSpace(r.Source)) continue;
                if (!index.TryGetValue(r.Source, out var list)) index[r.Source] = list = new List<ParamMapRule>();
                list.Add(r);
            }
            _index = index; _indexedRules = rules; _indexedCount = rules.Count;
            return index;
        }
    }
}
