using System;
using System.IO;
using System.Reflection;
using Autodesk.Navisworks.Api.Plugins;

namespace Gabotoxic.NwdToIfc
{
    /// <summary>
    /// Comando de cinta para NWD to IFC Gabotoxic (Navisworks Manage / Simulate 2025, 2026 y 2027).
    /// </summary>
    [Plugin("Gabotoxic.NwdToIfc.Command", "GBTX",
        DisplayName = "NWD to IFC Gabotoxic",
        ToolTip = "Exportación multi-software de Navisworks a IFC4 / IFC2x3")]
    [RibbonLayout("NwdToIfcGabotoxic.xaml")]
    [RibbonTab("ID_Tab_GabotoxicNwdToIfc")]
    [Command("ID_Button_GabotoxicOpenPane",
        DisplayName = "Exportar a IFC",
        Icon = "Resources\\export_16.png",
        LargeIcon = "Resources\\export_32.png",
        ToolTip = "Abrir el panel de NWD to IFC Gabotoxic")]
    [Command("ID_Button_GabotoxicAbout",
        DisplayName = "Acerca de",
        Icon = "Resources\\about_16.png",
        LargeIcon = "Resources\\about_32.png",
        ToolTip = "Información de NWD to IFC Gabotoxic")]
    public class NwdToIfcGabotoxicPlugin : CommandHandlerPlugin
    {
        private const string DockPaneKey = "Gabotoxic.NwdToIfc.ExportDockPane.GBTX";

        public override int ExecuteCommand(string commandId, params string[] parameters)
        {
            AssemblyResolver.Ensure();

            try
            {
                if (commandId == "ID_Button_GabotoxicAbout")
                {
                    UI.AboutDialog.Show();
                    return 0;
                }

                var record = Autodesk.Navisworks.Api.Application.Plugins.FindPlugin(DockPaneKey);
                if (record == null)
                {
                    ShowError(
                        "El panel de NWD to IFC Gabotoxic no está registrado en esta versión de Navisworks " +
                        "(clave buscada: \"" + DockPaneKey + "\").\n\n" +
                        "Verifica que la carpeta de año correspondiente (2025 = API v22, 2026 = v23, 2027 = v24) " +
                        "contenga la DLL compilada para esa versión.");
                    return 0;
                }

                if (!(record is DockPanePluginRecord dockRecord))
                {
                    ShowError("Tipo de plugin inesperado para el panel: " + record.GetType().Name);
                    return 0;
                }

                if (!dockRecord.IsLoaded)
                    dockRecord.LoadPlugin();

                if (dockRecord.LoadedPlugin is DockPanePlugin dockPane)
                    dockPane.Visible = !dockPane.Visible;
                else
                    ShowError("No se pudo cargar el panel (LoadedPlugin = " +
                              (dockRecord.LoadedPlugin?.GetType().Name ?? "null") + ").");
            }
            catch (Exception ex)
            {
                ShowError("No se pudo abrir NWD to IFC Gabotoxic:\n\n" + ex);
            }

            return 0;
        }

        internal static void ShowError(string message) =>
            System.Windows.Forms.MessageBox.Show(
                message, "NWD to IFC Gabotoxic",
                System.Windows.Forms.MessageBoxButtons.OK,
                System.Windows.Forms.MessageBoxIcon.Warning);

        public override CommandState CanExecuteCommand(string commandId) =>
            new CommandState { IsEnabled = true, IsVisible = true };
    }

    internal static class AssemblyResolver
    {
        private static bool _registered;

        public static void Ensure()
        {
            if (_registered) return;
            _registered = true;

            var pluginDir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
            AppDomain.CurrentDomain.AssemblyResolve += (_, args) =>
            {
                var name = new AssemblyName(args.Name).Name + ".dll";
                var path = Path.Combine(pluginDir!, name);
                return File.Exists(path) ? Assembly.LoadFrom(path) : null;
            };
        }
    }
}
