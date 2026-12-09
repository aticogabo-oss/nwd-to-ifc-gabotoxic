using System;
using System.Linq;
using Autodesk.Navisworks.Api.Automation;

namespace Gabotoxic.NwdToIfc.Headless
{
    internal static class Program
    {
        private static int Main(string[] args)
        {
            if (args.Length < 4)
            {
                Console.Error.WriteLine("usage: GabotoxicHeadlessRunner <model.nwd> <plugin.dll> <inspect|export> <outPath> [extraArgs...]");
                return 2;
            }
            var app = new NavisworksApplication();
            try
            {
                app.DisableProgress();
                app.OpenFile(args[0]);
                app.AddPluginAssembly(args[1]);
                var pluginArgs = args.Skip(2).ToArray();
                app.ExecuteAddInPlugin("GabotoxicHeadless.GBTX", pluginArgs);
                return 0;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine(ex);
                return 1;
            }
            finally
            {
                app.Dispose();
            }
        }
    }
}
