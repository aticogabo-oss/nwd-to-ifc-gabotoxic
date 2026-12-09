using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace GabotoxicSnapshots
{
    public sealed class Item
    {
        public string Name { get; set; } = "";
        public bool Checked { get; set; }
        public string Detail { get; set; } = "";
    }

    public sealed class Row
    {
        public ObservableCollection<string> Sets { get; } = new ObservableCollection<string> { "VALVULAS_LINEA_01", "POZA DE LAVADO", "COLUMNS" };
        public ObservableCollection<string> Classes { get; } = new ObservableCollection<string> { "Valve", "Column", "Pipe segment", "Civil element", "Slab" };
        public ObservableCollection<string> Categories { get; } = new ObservableCollection<string> { "(cualquier categoría)", "Element", "Plant 3D", "Advance Steel", "Corridor Shape Information" };
        public ObservableCollection<string> AvailableProps { get; } = new ObservableCollection<string> { "Category", "PnPClassName", "Model Role", "NominalDiameter", "AssemblyName" };
        public ObservableCollection<string> Psets { get; } = new ObservableCollection<string> { "Pset_PipeSegmentTypeCommon", "Pset_ColumnCommon", "Pset_CivilElementCommon" };
        public ObservableCollection<string> ParamNames { get; } = new ObservableCollection<string> { "NominalDiameter", "Reference", "LoadBearing" };
        public ObservableCollection<string> PredefinedOptions { get; } = new ObservableCollection<string> { "ISOLATING", "COLUMN", "RIGIDSEGMENT", "FLOOR", "NOTDEFINED" };
        public string[] Tests { get; } = { "equals", "contains", "starts with" };
        public string Set { get; set; } = "VALVULAS_LINEA_01";
        public string IfcClass { get; set; } = "Valve";
        public string Predefined { get; set; } = "ISOLATING";
        public string Classification { get; set; } = "Pr_65_54";
        public string SourceCategory { get; set; } = "Plant 3D";
        public string SourceProperty { get; set; } = "NominalDiameter";
        public string TargetPset { get; set; } = "Pset_PipeSegmentTypeCommon";
        public string TargetName { get; set; } = "NominalDiameter";
        public string Category { get; set; } = "Plant 3D";
        public string Property { get; set; } = "PnPClassName";
        public string Test { get; set; } = "contains";
        public string Value { get; set; } = "Valve";
        public int Number { get; set; } = 1;
    }

    internal static class Program
    {
        [STAThread]
        private static int Main(string[] args)
        {
            string xamlPath = args[0];
            string resDir = args[1];
            string outDir = args[2];
            Directory.CreateDirectory(outDir);

            var xaml = File.ReadAllText(xamlPath);
            xaml = Regex.Replace(xaml, @"\s+x:Class=""[^""]*""", "");
            xaml = Regex.Replace(xaml, @"\s+(Click|TextChanged|Checked|Unchecked|SelectionChanged|Loaded)=""On[A-Za-z]*""", "");
            var view = (UserControl)XamlReader.Parse(xaml);

            Fill(view, resDir);

            var tabs = (TabControl)view.FindName("Tabs");
            // 1. Exportar (viewport realista 500x920 y completo)
            tabs.SelectedIndex = 0;
            Render(view, 500, Path.Combine(outDir, "01-exportar-top.png"), 900);
            // Exportar parte inferior (Detección multi-software + Pre-flight)
            RenderScrollOffset(view, 500, 900, 620, Path.Combine(outDir, "02-exportar-smart-preflight.png"));

            // 2. Datos (viewport completo de la parte clave de Gabotoxic)
            tabs.SelectedIndex = 1;
            Render(view, 500, Path.Combine(outDir, "03-datos-gabotoxic.png"), 960);

            // 3. Mapeo
            tabs.SelectedIndex = 2;
            Render(view, 500, Path.Combine(outDir, "04-mapeo.png"), 820);

            // 4. Proyecto
            tabs.SelectedIndex = 3;
            Render(view, 500, Path.Combine(outDir, "05-proyecto.png"), 860);

            // 5. Reporte
            tabs.SelectedIndex = 4;
            Render(view, 500, Path.Combine(outDir, "06-reporte.png"), 640);

            Console.WriteLine("Snapshots generated: " + Directory.GetFiles(outDir, "*.png").Length);
            return 0;
        }

        private static T? F<T>(FrameworkElement root, string name) where T : class => root.FindName(name) as T;

        private static void Fill(UserControl v, string resDir)
        {
            if (F<Image>(v, "LogoMark") is Image logo)
            {
                var png = Path.Combine(resDir, "mark_white.png");
                if (File.Exists(png)) logo.Source = new BitmapImage(new Uri(png));
            }
            F<TextBlock>(v, "LblSubtitle")!.Text = "v1.0.0 · Perfil Multi-Software IFC4";

            var chips = F<WrapPanel>(v, "NameChips")!;
            void Chip(string label, bool live = true)
            {
                var b = new Border { Style = (Style)v.FindResource(live ? "NameChip" : "NameChipOff") };
                var sp = new StackPanel { Orientation = Orientation.Horizontal };
                sp.Children.Add(new TextBlock { Text = label, FontSize = 12, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 3, 0) });
                foreach (var g in new[] { "‹", "›", "×" }) sp.Children.Add(new Button { Style = (Style)v.FindResource("ChipCtl"), Content = g });
                b.Child = sp; chips.Children.Add(b);
            }
            void Text(string t, double min = 0)
            {
                var tb = new TextBox { Style = (Style)v.FindResource("NameText"), Text = t };
                if (min > 0) tb.MinWidth = min;
                chips.Children.Add(tb);
            }
            Chip("Archivo modelo"); Text("_"); Chip("Esquema"); Text("_"); Chip("Fecha"); Text("", 30);
            F<System.Windows.Documents.Run>(v, "LblNamePreview")!.Text = "P22132-4900-01-GEN-001_LA_TAPADA_IFC4_2026-12-08.ifc";

            var scope = F<StackPanel>(v, "ScopeOptions")!;
            string[] labels = { "Todo el modelo (visible)", "Selección actual", "Caja de sección activa", "Set guardado / Search set", "Múltiples sets → un IFC por set (lote)" };
            string[] hints = { "1 modelo federado", "0 seleccionados", "", "18 sets", "" };
            for (int i = 0; i < labels.Length; i++)
            {
                var row = new Grid();
                row.ColumnDefinitions.Add(new ColumnDefinition());
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                row.Children.Add(new TextBlock { Text = labels[i], TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center });
                var hint = new TextBlock { Text = hints[i], FontSize = 12, FontWeight = FontWeights.Normal, Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
                hint.SetResourceReference(TextBlock.ForegroundProperty, "Muted");
                Grid.SetColumn(hint, 1); row.Children.Add(hint);
                scope.Children.Add(new RadioButton { Content = row, GroupName = "scope", IsChecked = i == 0, Style = (Style)v.FindResource("OptionCard") });
            }

            void Items(string name, int sel, params string[] items)
            {
                var c = F<ComboBox>(v, name);
                if (c == null) return;
                foreach (var t in items) c.Items.Add(t);
                c.SelectedIndex = sel;
            }
            Items("CmbUnits", 0, "Auto (del modelo)", "Milímetros", "Centímetros", "Metros");
            Items("CmbGroups", 2, "(ninguno)", "IfcGroup", "IfcSystem", "IfcZone");
            Items("CmbBasePoint", 0, "Origen de geometría (recomendado)", "Origen del modelo (coordenadas reales)", "Punto base personalizado");
            Items("CmbSavedSet", 0, "POZA DE LAVADO");
            F<ListBox>(v, "CmbSchema")!.SelectedIndex = 0;
            F<ListBox>(v, "CmbQuality")!.SelectedIndex = 1;
            F<ListBox>(v, "CmbPropSource")!.SelectedIndex = 1;

            foreach (var n in new[] { "ChkInstancing", "ChkMergeParts", "ChkSkipEmptyProps", "ChkValidate", "ChkProfile",
                                      "ChkProps", "ChkStandardPsets", "ChkFilterNoise", "ChkMaterials", "ChkQuantities", "ChkAutoClassify", "ChkGeoref" })
                if (F<CheckBox>(v, n) is CheckBox cb) cb.IsChecked = true;
            if (F<CheckBox>(v, "ChkZip") is CheckBox cz) cz.IsChecked = false;

            foreach (var n in new[] { "TxtSurveyE", "TxtSurveyN", "TxtSurveyElev", "TxtRot" }) F<TextBox>(v, n)!.Text = "0";
            F<TextBox>(v, "TxtCrs")!.Text = "EPSG:32719";
            F<System.Windows.Documents.Run>(v, "LblPreview")!.Text = "209,217.982, 8,115,068.505, 424.903 m";
            F<TextBox>(v, "TxtProject")!.Text = "P22132 - LA TAPADA";
            F<TextBox>(v, "TxtSite")!.Text = "Planta La Tapada";
            F<TextBox>(v, "TxtBuilding")!.Text = "Área 4900";
            F<TextBox>(v, "TxtStorey")!.Text = "Nivel General";

            F<TextBlock>(v, "TxtSmartSummary")!.Text =
                "Software BIM  : Revit (534) · Civil 3D (66)\n" +
                "Sets hallados : 18\n" +
                "Alcance       : Todo el modelo (2,840 elem.)\n" +
                "Pestañas Pset : 11 BIM (ruido filtrado)\n" +
                "Roles semánt. : 4 auto-completados\n" +
                "Revisión      : 2,512 IFC4 · 328 proxy";

            var pf = F<StackPanel>(v, "PreflightHost")!;
            void Pre(string tone, string head, string body)
            {
                string edge = tone == "ok" ? "Ok" : "AmberTx";
                string bg = tone == "ok" ? "OkBg" : "AmberBg";
                string bd = tone == "ok" ? "OkBd" : "AmberBd";
                var outer = new Border { CornerRadius = new CornerRadius(7), Padding = new Thickness(3, 0, 0, 0), Margin = new Thickness(0, 0, 0, 6), Background = (Brush)v.FindResource(edge) };
                var inner = new Border { CornerRadius = new CornerRadius(0, 7, 7, 0), BorderThickness = new Thickness(0, 1, 1, 1), Padding = new Thickness(10, 7, 10, 8),
                                         Background = (Brush)v.FindResource(bg), BorderBrush = (Brush)v.FindResource(bd) };
                outer.Child = inner;
                var text = new StackPanel();
                text.Children.Add(new TextBlock { Text = head, FontSize = 12.5, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap, Foreground = (Brush)v.FindResource("Text") });
                if (!string.IsNullOrEmpty(body))
                    text.Children.Add(new TextBlock { Text = body, FontSize = 12, TextWrapping = TextWrapping.Wrap, LineHeight = 16, Margin = new Thickness(0, 2, 0, 0), Foreground = (Brush)v.FindResource("Muted") });
                inner.Child = text; pf.Children.Add(outer);
            }
            Pre("ok", "IFC4 · Unidades detectadas del modelo (m)", "");
            Pre("ok", "Psets estándar IFC activos + pestañas nativas conservadas", "");
            Pre("ok", "Filtro de ruido Navisworks activo (sin Material RGB / Transformar)", "");

            var roles = F<StackPanel>(v, "RoleHost")!;
            var roleData = new[]
            {
                ("Type → IfcElementType + ObjectType", "Element", "Type", "auto-detectado", "Accent"),
                ("Level → IfcBuildingStorey", "Element", "Level", "auto-detectado", "Accent"),
                ("Material → IfcMaterial", "Type", "Structural Material", "auto-detectado", "Accent"),
                ("Classification → IfcClassificationReference", "Type", "Assembly Code", "auto-detectado", "Accent"),
            };
            foreach (var (label, c, p, tag, tone) in roleData)
            {
                var border = new Border { BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(9), Padding = new Thickness(10, 8, 10, 9), Margin = new Thickness(0, 0, 0, 8) };
                border.SetResourceReference(Border.BorderBrushProperty, "Bd");
                border.SetResourceReference(Border.BackgroundProperty, "Card2");
                var sp = new StackPanel();
                var head = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };
                var tg = new TextBlock { Text = tag, FontSize = 11.5, Margin = new Thickness(10, 0, 0, 0) };
                tg.SetResourceReference(TextBlock.ForegroundProperty, tone);
                DockPanel.SetDock(tg, Dock.Right); head.Children.Add(tg);
                head.Children.Add(new TextBlock { Text = label, FontSize = 12, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap });
                sp.Children.Add(head);
                var grid = new Grid();
                grid.ColumnDefinitions.Add(new ColumnDefinition());
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(6) });
                grid.ColumnDefinitions.Add(new ColumnDefinition());
                var cat = new ComboBox { IsEditable = true, Text = c };
                var par = new ComboBox { IsEditable = true, Text = p };
                Grid.SetColumn(par, 2); grid.Children.Add(cat); grid.Children.Add(par);
                sp.Children.Add(grid); border.Child = sp; roles.Children.Add(border);
            }

            var cats = new[]
            {
                ("Element", "25 propiedades"), ("Type", "18 propiedades"), ("Revit Material", "22 propiedades"),
                ("Corridor Identity", "12 propiedades"), ("Corridor Shape Information", "7 propiedades"),
                ("Plant 3D", "19 propiedades"), ("Advance Steel", "14 propiedades")
            };
            F<ListBox>(v, "LstCategories")!.ItemsSource = cats.Select(x => new Item { Name = x.Item1, Detail = x.Item2, Checked = true }).ToList();
            F<TextBlock>(v, "LblCatCount")!.Text = "7 de 7 pestañas BIM serán exportadas (+ Pset_*Common)";
            F<TextBlock>(v, "LblCatsSub")!.Text = "Pestañas nativas detectadas (pestañas internas de ruido filtradas automáticamente).";

            foreach (var g in new[] { "GridParams", "GridMap", "GridPropRules" })
                if (F<ItemsControl>(v, g) is ItemsControl ic) ic.ItemsSource = new[] { new Row { Number = 1 } };

            F<TextBlock>(v, "TxtReport")!.Text =
                "Reporte — NWD to IFC Gabotoxic v1.0.0\n" +
                "──────────────────────────────────────────────\n" +
                "Archivo    : LA_TAPADA_Gabotoxic_IFC4.ifc\n" +
                "Esquema    : IFC4 (ReferenceView_V1.2) · m\n" +
                "Elementos  : 144 (37,082 tris · 1.24 MB · 0.7s)\n" +
                "Psets      : 301 únicos / 667 refs (nativo+std)\n" +
                "Estructura : 3 Niveles · 7 Tipos · 6 Materiales\n" +
                "Validador  : 0 errores (STEP/IFC4 válido)\n\n" +
                "Entidades IFC4 generadas:\n" +
                "  IFCSLAB                 35  (Autodesk Revit)\n" +
                "  IFCDISCRETEACCESSORY    18  (Regla bilingüe)\n" +
                "  IFCCIVILELEMENT         13  (Civil 3D)\n" +
                "  IFCGEOGRAPHICELEMENT     1  (Topografía)\n" +
                "  IFCBUILDINGELEMENTPROXY 77  (Sin categoría)";
            F<Button>(v, "BtnOpenFile")!.IsEnabled = true;
            F<Button>(v, "BtnOpenFolder")!.IsEnabled = true;
            F<Button>(v, "BtnSaveReport")!.IsEnabled = true;
            F<TextBlock>(v, "LblStatus")!.Text = "Exportación completada · 0 errores de validación IFC4.";
        }

        private static void Render(UserControl view, int width, string path, int height)
        {
            view.Measure(new Size(width, height));
            view.Arrange(new Rect(0, 0, width, height));
            view.UpdateLayout();
            var rtb = new RenderTargetBitmap(width * 2, height * 2, 192, 192, PixelFormats.Pbgra32);
            rtb.Render(view);
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(rtb));
            using var fs = File.Create(path);
            enc.Save(fs);
        }

        private static void RenderScrollOffset(UserControl view, int width, int height, double scrollY, string path)
        {
            view.Measure(new Size(width, height));
            view.Arrange(new Rect(0, 0, width, height));
            view.UpdateLayout();
            var tabs = (TabControl)view.FindName("Tabs");
            if (((TabItem)tabs.SelectedItem).Content is ScrollViewer sv)
            {
                sv.ScrollToVerticalOffset(scrollY);
                view.UpdateLayout();
            }
            var rtb = new RenderTargetBitmap(width * 2, height * 2, 192, 192, PixelFormats.Pbgra32);
            rtb.Render(view);
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(rtb));
            using var fs = File.Create(path);
            enc.Save(fs);
            if (((TabItem)tabs.SelectedItem).Content is ScrollViewer sv2) sv2.ScrollToVerticalOffset(0);
        }
    }
}
