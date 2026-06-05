using Microsoft.Win32;
using System.ComponentModel;
using System.Diagnostics;
using System.IO.Compression;
using System.Net.Http;
using System.Security.Principal;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Windows11GamingOptimizer;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (_, e) => MessageBox.Show(e.Exception.Message, "Unexpected UI error", MessageBoxButtons.OK, MessageBoxIcon.Error);
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
        {
            try
            {
                File.AppendAllText(Path.Combine(AppContext.BaseDirectory, "Windows11GamingOptimizer-crash.log"), e.ExceptionObject + Environment.NewLine);
            }
            catch
            {
                // Last-resort crash logging must never throw.
            }
        };

        ApplicationConfiguration.Initialize();

        var context = LaunchContext.FromArgs(args);
        if (!ProcessTools.IsAdministrator())
        {
            Application.Run(new ConfirmForm(context));
            return;
        }

        Application.Run(new OptimizerForm(context));
    }
}
