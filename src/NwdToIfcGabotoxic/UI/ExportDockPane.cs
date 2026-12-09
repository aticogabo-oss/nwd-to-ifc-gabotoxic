using System.Windows.Forms;
using System.Windows.Forms.Integration;
using Autodesk.Navisworks.Api.Plugins;

namespace Gabotoxic.NwdToIfc.UI
{
    [Plugin("Gabotoxic.NwdToIfc.ExportDockPane", "GBTX", DisplayName = "NWD to IFC Gabotoxic")]
    [DockPanePlugin(490, 660, FixedSize = false)]
    public class ExportDockPane : DockPanePlugin
    {
        public override Control CreateControlPane()
        {
            AssemblyResolver.Ensure();
            try
            {
                return new ElementHost
                {
                    Dock = DockStyle.Fill,
                    Child = new ExporterView()
                };
            }
            catch (System.Exception ex)
            {
                NwdToIfcGabotoxicPlugin.ShowError("No se pudo construir el panel de NWD to IFC Gabotoxic:\n\n" + ex);
                return new TextBox
                {
                    Dock = DockStyle.Fill,
                    Multiline = true,
                    ReadOnly = true,
                    ScrollBars = ScrollBars.Both,
                    WordWrap = false,
                    Text = "Error al cargar el panel de NWD to IFC Gabotoxic.\r\n\r\n" + ex
                };
            }
        }

        public override void DestroyControlPane(Control pane) => pane?.Dispose();
    }
}
