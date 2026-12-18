using System;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

[assembly: AssemblyTitle("Capri desktop companion")]
[assembly: AssemblyDescription("An unofficial desktop companion")]
[assembly: AssemblyCompany("Capri fan project")]
[assembly: AssemblyProduct("Capri")]
[assembly: AssemblyCopyright("Copyright 2026 Lachy")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0")]

namespace CapriLauncher
{
    internal static class Program
    {
        private static void Say(string what)
        {
            MessageBox.Show(what, "Capri could not start", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }

        [STAThread]
        private static int Main()
        {
            try
            {
                string dir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
                if (string.IsNullOrEmpty(dir))
                {
                    Say("Capri's folder couldn't be read.");
                    return 1;
                }
                string corePath = Path.Combine(dir, "CapriCore.dll");
                if (!File.Exists(corePath))
                {
                    Say("CapriCore.dll is missing. Run Capri's installer again to put her files back.");
                    return 1;
                }
                Assembly core = Assembly.LoadFrom(corePath);
                Type entry = core.GetType("CapriDesktop.Entry");
                MethodInfo start = entry != null ? entry.GetMethod("Start", BindingFlags.Public | BindingFlags.Static) : null;
                if (start == null)
                {
                    Say("CapriCore.dll couldn't be started. Run Capri's installer again to put her files back.");
                    return 1;
                }
                object result = start.Invoke(null, new object[] { Environment.CommandLine });
                return result is int ? (int)result : 0;
            }
            catch (TargetInvocationException ex)
            {
                if (ex.InnerException != null) throw ex.InnerException;
                throw;
            }
            catch (Exception)
            {
                Say("CapriCore.dll couldn't be started. Run Capri's installer again to put her files back.");
                return 1;
            }
        }
    }
}
