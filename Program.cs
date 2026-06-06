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
        if (context.IsElevatedRelaunch && ProcessTools.IsAdministrator())
        {
            Application.Run(new OptimizerForm(context));
            return;
        }

        Application.Run(new ConfirmForm(context));
    }
}
