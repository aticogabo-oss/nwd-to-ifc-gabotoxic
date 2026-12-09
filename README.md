# NWD to IFC Gabotoxic

Plugin nativo y gratuito para **Autodesk Navisworks Manage y Simulate 2025, 2026 y 2027** que convierte modelos federados `.nwd` / `.nwf` / `.nwc` a **IFC4** (e IFC2x3) conservando todas las propiedades BIM nativas y estandarizándolas automáticamente a los **Property Sets oficiales de buildingSMART IFC4**.

---

## Descarga directa (para usuarios)

1. Ve a la sección de [**Última versión (Releases)**](https://github.com/aticogabo-oss/nwd-to-ifc-gabotoxic/releases/latest).
2. Descarga **`NWD_to_IFC_Gabotoxic_v1.0.0.zip`** (incluye el plugin para Navisworks 2025, 2026 y 2027, el instalador automático y el manual ilustrado en PDF).
3. **Descomprime** el `.zip` en cualquier carpeta.
4. Cierra Navisworks y haz doble clic en **`Instalar_NWD_to_IFC_Gabotoxic.bat`**.
5. Abre Navisworks 2025, 2026 o 2027 y verás la pestaña **NWD to IFC Gabotoxic** en la cinta superior.

> **Manual de instalación y uso en PDF (8 páginas ilustradas):** puedes leerlo o descargarlo directamente en [`docs/Manual_NWD_to_IFC_Gabotoxic.pdf`](docs/Manual_NWD_to_IFC_Gabotoxic.pdf) o dentro del `.zip` de la última versión.

---

## Softwares BIM soportados (detección y clasificación automática)

| Software BIM | Atributos / Pestañas detectadas | Entidades IFC4 y Psets estándar |
|---|---|---|
| **AutoCAD Plant 3D** | `PnPClassName`, `PartCategory`, `LineNumberTag`, `Spec`, `NominalDiameter`, `Tag` | `IfcPipeSegment`, `IfcPipeFitting`, `IfcValve`, `IfcPump`, `IfcTank`, `Pset_PipeSegmentTypeCommon`, `Pset_ValveTypeCommon` |
| **Autodesk Advance Steel** | `Object Type`, `Model Role`, `Section Name`, `Assembly Mark`, `Material`, `Coating` | `IfcBeam`, `IfcColumn`, `IfcMember`, `IfcPlate`, `IfcMechanicalFastener`, `Pset_BeamCommon`, `Pset_PlateCommon` |
| **Tekla Structures** | `Profile`, `Name`, `Type`, `Class`, `Material`, `Phase`, `Assembly` | `IfcColumn`, `IfcBeam`, `IfcMember`, `IfcPlate`, `IfcFooting`, `IfcPile`, `IfcReinforcingBar` |
| **Autodesk Revit** | `Element › Category` (ES y EN), `Type`, `Family`, `Level`, `Structural Material`, `Custom` | `IfcWall`, `IfcSlab`, `IfcBeam`, `IfcColumn`, `IfcFooting`, `IfcDoor`, `IfcWindow`, `Pset_*Common` |
| **Autodesk Civil 3D** | `Corridor Identity / Model / Shape`, redes de tuberías, buzones y capas `C-TINN*` / `C-TOPO*` | `IfcCivilElement`, `IfcGeographicElement`, `IfcPipeSegment`, `IfcDistributionChamberElement` |
| **Hexagon Smart 3D (SP3D)** | `Part Class`, `Component Type`, `Piping Commodity`, `NPD`, `Spec`, `System Path` | `IfcPipeSegment`, `IfcPipeFitting`, `IfcValve`, `IfcPump`, `IfcTank`, `IfcCableCarrierSegment` |
| **AVEVA E3D / PDMS** | Códigos `PIPE`, `BRAN`, `ELBO`, `VALV`, `TEE`, `FLAN`, `REDU`, `EQUI`, `SCTN`, `PANE`, `CWAY` | `IfcPipeSegment`, `IfcPipeFitting`, `IfcValve`, `IfcUnitaryEquipment`, `IfcBeam`, `IfcPlate` |

---

## Características principales

- **Conservar nativo + poblar Psets estándar IFC4:** mantiene intactas todas las pestañas nativas del software BIM y rellena automáticamente `Pset_*Common` (`Pset_WallCommon`, `Pset_SlabCommon`, `Pset_BeamCommon`, `Pset_ColumnCommon`, `Pset_PipeSegmentTypeCommon`, `Pset_ValveTypeCommon`, `Pset_CivilElementCommon`, etc.).
- **Limpieza automática de datos de Navisworks:** filtra pestañas internas de renderizado/transformación (en español e inglés) y convierte wrappers técnicos (`DoubleLength:`, `DoubleArea:`, `Level "X", #ID`, `Material "Y", #ID`) en valores numéricos/texto limpios.
- **Roles semánticos y cantidades base:** genera automáticamente `IfcElementType`, `IfcBuildingStorey` (con elevaciones reales), `IfcMaterial`, `IfcClassificationReference` y `Qto_*BaseQuantities`.
- **Motor streaming con instanciado geométrico (`IfcMappedItem`) y validador STEP/IFC4 integrado (`0 errores`).**
- **100 % local:** no envía modelos a la nube ni requiere licencias de pago.

---

## Instalación manual (alternativa al instalador `.bat`)

Si prefieres instalarlo manualmente, copia la carpeta `NWDToIFCGabotoxic.bundle` dentro de:

```text
%APPDATA%\Autodesk\ApplicationPlugins\NWDToIFCGabotoxic.bundle
```

Y si descargaste el `.zip` de internet, ejecuta una vez en PowerShell para desbloquear las DLL:

```powershell
Get-ChildItem "$env:APPDATA\Autodesk\ApplicationPlugins\NWDToIFCGabotoxic.bundle" -Recurse -File | Unblock-File
```

---

## Compilar desde código fuente

Requiere .NET SDK y referencias de Autodesk Navisworks 2025, 2026 o 2027 instaladas:

```powershell
dotnet build src/NwdToIfcGabotoxic/NwdToIfcGabotoxic.csproj -c Release -p:NavisworksYear=2025
dotnet build src/NwdToIfcGabotoxic/NwdToIfcGabotoxic.csproj -c Release -p:NavisworksYear=2026
dotnet build src/NwdToIfcGabotoxic/NwdToIfcGabotoxic.csproj -c Release -p:NavisworksYear=2027
```

---

## Mantenimiento y Licencia

- **Autor y único mantenedor oficial:** [@aticogabo-oss](https://github.com/aticogabo-oss)
- **Licencia:** MIT License — ver [LICENSE](LICENSE) y [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md).
