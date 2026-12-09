using System;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Gabotoxic.NwdToIfc.UI
{
    internal static class AboutDialog
    {
        private static readonly Brush Ink = Fill("#0F172A");
        private static readonly Brush Accent = Fill("#14B8A6");
        private static readonly Brush Paper = Brushes.White;
        private static readonly Brush Paper70 = Fill("#B3FFFFFF");
        private static readonly Brush Paper45 = Fill("#73FFFFFF");
        private static readonly Brush Hairline = Fill("#26FFFFFF");

        public static void Show()
        {
            var version = Assembly.GetExecutingAssembly().GetName().Version;
            var versionText = version == null ? "1.0.0" : $"{version.Major}.{version.Minor}.{Math.Max(version.Build, 0)}";

            var window = new Window
            {
                Title = "Acerca de NWD to IFC Gabotoxic",
                WindowStyle = WindowStyle.None,
                AllowsTransparency = true,
                Background = Brushes.Transparent,
                SizeToContent = SizeToContent.Height,
                Width = 500,
                WindowStartupLocation = WindowStartupLocation.CenterScreen,
                ResizeMode = ResizeMode.NoResize,
                ShowInTaskbar = false,
                FontFamily = new FontFamily("Segoe UI"),
            };

            var body = new StackPanel { Margin = new Thickness(28) };

            var header = new Grid();
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var logo = LoadLogo("about_32.png");
            if (logo != null)
            {
                var img = new Image { Source = logo, Width = 44, Height = 44, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 2, 14, 0) };
                RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
                header.Children.Add(img);
            }

            var titles = new StackPanel();
            titles.Children.Add(new TextBlock
            {
                Text = "NWD to IFC Gabotoxic",
                Foreground = Paper,
                FontSize = 20,
                FontWeight = FontWeights.SemiBold,
            });
            titles.Children.Add(new TextBlock
            {
                Text = "Exportador multi-software de Navisworks (.nwd/.nwf/.nwc) a IFC4 e IFC2x3.",
                Foreground = Paper70,
                FontSize = 12.5,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 4, 0, 0),
            });
            Grid.SetColumn(titles, 1);
            header.Children.Add(titles);

            var close = ChromeClose(window);
            Grid.SetColumn(close, 2);
            header.Children.Add(close);
            body.Children.Add(header);

            body.Children.Add(new TextBlock
            {
                Text = "Optimizado para modelos federados provenientes de:\n• AutoCAD Plant 3D  • Advance Steel  • Tekla Structures\n• Autodesk Revit  • Civil 3D  • Smart 3D (SP3D)  • AVEVA E3D / PDMS",
                Foreground = Paper70,
                FontSize = 12.5,
                LineHeight = 19,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 18, 0, 0),
            });

            body.Children.Add(new TextBlock
            {
                Text = "Compatibilidad: Autodesk Navisworks Manage / Simulate 2025, 2026 y 2027.\nLicencia MIT (incluye motor geométrico/STEP de código abierto bajo MIT).",
                Foreground = Paper45,
                FontSize = 11.5,
                LineHeight = 17,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 12, 0, 0),
            });

            body.Children.Add(new Border { BorderBrush = Hairline, BorderThickness = new Thickness(0, 1, 0, 0), Margin = new Thickness(0, 18, 0, 0) });

            var footer = new Grid { Margin = new Thickness(0, 14, 0, 0) };
            footer.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            footer.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            footer.Children.Add(new TextBlock
            {
                Text = "Versión " + versionText + "  ·  Gabotoxic",
                Foreground = Accent,
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center,
            });
            var closeButton = PrimaryButton("Cerrar", () => window.Close());
            Grid.SetColumn(closeButton, 1);
            footer.Children.Add(closeButton);
            body.Children.Add(footer);

            var root = new Border
            {
                Background = Ink,
                BorderBrush = Hairline,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(14),
                Child = body,
            };
            window.Content = root;
            window.MouseLeftButtonDown += (_, e) => { if (e.ButtonState == MouseButtonState.Pressed) window.DragMove(); };
            window.KeyDown += (_, e) => { if (e.Key == Key.Escape) window.Close(); };
            window.ShowDialog();
        }

        private static FrameworkElement PrimaryButton(string text, Action onClick)
        {
            var border = new Border
            {
                Background = Accent,
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(24, 8, 24, 8),
                Cursor = Cursors.Hand,
                Child = new TextBlock { Text = text, Foreground = Fill("#0F172A"), FontSize = 13, FontWeight = FontWeights.SemiBold },
            };
            border.MouseEnter += (_, _) => border.Background = Fill("#2DD4BF");
            border.MouseLeave += (_, _) => border.Background = Accent;
            border.MouseLeftButtonDown += (_, e) => e.Handled = true;
            border.MouseLeftButtonUp += (_, e) => { e.Handled = true; onClick(); };
            return border;
        }

        private static FrameworkElement ChromeClose(Window window)
        {
            var border = new Border
            {
                Width = 30, Height = 26, CornerRadius = new CornerRadius(6), Background = Brushes.Transparent,
                Cursor = Cursors.Hand, VerticalAlignment = VerticalAlignment.Top,
                Child = new TextBlock { Text = "✕", Foreground = Paper45, FontSize = 13, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center },
            };
            border.MouseEnter += (_, _) => border.Background = Fill("#1AFFFFFF");
            border.MouseLeave += (_, _) => border.Background = Brushes.Transparent;
            border.MouseLeftButtonDown += (_, e) => e.Handled = true;
            border.MouseLeftButtonUp += (_, e) => { e.Handled = true; window.Close(); };
            return border;
        }

        private static ImageSource? LoadLogo(string file)
        {
            try
            {
                var dir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
                var path = dir == null ? null : Path.Combine(dir, "Resources", file);
                if (path == null || !File.Exists(path)) return null;
                var bmp = new BitmapImage();
                bmp.BeginInit();
                bmp.CacheOption = BitmapCacheOption.OnLoad;
                bmp.UriSource = new Uri(path, UriKind.Absolute);
                bmp.EndInit();
                bmp.Freeze();
                return bmp;
            }
            catch { return null; }
        }

        private static Brush Fill(string hex)
        {
            var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
            brush.Freeze();
            return brush;
        }
    }
}
