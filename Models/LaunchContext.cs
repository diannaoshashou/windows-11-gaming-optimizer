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

internal sealed class LaunchContext
{
    public string UserSid { get; private set; } = WindowsIdentity.GetCurrent().User?.Value ?? "";
    public string UserProfile { get; private set; } = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
    public string UserTemp { get; private set; } = Path.GetTempPath();

    public string LogRoot => Path.Combine(UserProfile, "AppData", "Local", "Windows11GamingOptimizer", "logs");

    public static LaunchContext FromArgs(string[] args)
    {
        var result = new LaunchContext();
        for (var i = 0; i < args.Length; i++)
        {
            if (args[i] == "--user-sid" && i + 1 < args.Length)
            {
                result.UserSid = args[++i];
            }
            else if (args[i] == "--user-profile" && i + 1 < args.Length)
            {
                result.UserProfile = args[++i];
            }
            else if (args[i] == "--user-temp" && i + 1 < args.Length)
            {
                result.UserTemp = args[++i];
            }
        }

        return result;
    }
}
