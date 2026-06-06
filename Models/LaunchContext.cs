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
    public bool IsElevatedRelaunch { get; private set; }
    public List<string> ValidationErrors { get; } = [];

    public string AppDataRoot => Path.Combine(UserProfile, "AppData", "Local", "Windows11GamingOptimizer");
    public string LogRoot => Path.Combine(AppDataRoot, "logs");
    public string BackupRoot => Path.Combine(AppDataRoot, "backups");
    public bool IsValid => ValidationErrors.Count == 0;

    public static LaunchContext FromArgs(string[] args)
    {
        var result = new LaunchContext();
        for (var i = 0; i < args.Length; i++)
        {
            if (args[i] == "--elevated")
            {
                result.IsElevatedRelaunch = true;
            }
            else if (args[i] == "--user-sid" && i + 1 < args.Length)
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

        result.Validate();
        return result;
    }

    public bool ValidateForTempCleanup(Action<string> log)
    {
        Validate();
        if (ValidationErrors.Count > 0)
        {
            foreach (var error in ValidationErrors)
            {
                log("Launch context validation failed: " + error);
            }

            return false;
        }

        return true;
    }

    private void Validate()
    {
        ValidationErrors.Clear();
        UserSid = ValidateSid(UserSid);
        UserProfile = ValidateUserProfile(UserProfile);
        UserTemp = ValidateUserTemp(UserTemp, UserProfile);
    }

    private string ValidateSid(string sid)
    {
        if (string.IsNullOrWhiteSpace(sid))
        {
            ValidationErrors.Add("User SID is empty.");
            return "";
        }

        try
        {
            _ = new SecurityIdentifier(sid);
            if (Registry.Users.OpenSubKey(sid) == null)
            {
                ValidationErrors.Add("User SID hive is not loaded under HKEY_USERS: " + sid);
            }
            return sid;
        }
        catch (Exception ex)
        {
            ValidationErrors.Add("User SID is invalid: " + ex.Message);
            return sid;
        }
    }

    private string ValidateUserProfile(string userProfile)
    {
        var fullPath = Canonicalize(userProfile, "UserProfile");
        if (string.IsNullOrWhiteSpace(fullPath))
        {
            return userProfile;
        }

        if (!Directory.Exists(fullPath))
        {
            ValidationErrors.Add("UserProfile does not exist: " + fullPath);
        }

        RejectDangerousDirectory(fullPath, "UserProfile");
        var ntUser = Path.Combine(fullPath, "NTUSER.DAT");
        if (!File.Exists(ntUser))
        {
            ValidationErrors.Add("UserProfile does not look like a real Windows user profile because NTUSER.DAT is missing: " + fullPath);
        }

        return fullPath;
    }

    private string ValidateUserTemp(string userTemp, string userProfile)
    {
        var fullPath = Canonicalize(userTemp, "UserTemp");
        if (string.IsNullOrWhiteSpace(fullPath))
        {
            return userTemp;
        }

        if (!Directory.Exists(fullPath))
        {
            ValidationErrors.Add("UserTemp does not exist: " + fullPath);
        }

        RejectDangerousDirectory(fullPath, "UserTemp");

        var expected = Path.GetFullPath(Path.Combine(userProfile, "AppData", "Local", "Temp"));
        if (!PathsEqual(fullPath, expected))
        {
            ValidationErrors.Add("UserTemp must match the original user's real temp directory: " + expected + ". Received: " + fullPath);
        }

        return fullPath;
    }

    private string Canonicalize(string path, string label)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            ValidationErrors.Add(label + " is empty.");
            return "";
        }

        try
        {
            var fullPath = Path.GetFullPath(path);
            if (path.Contains("..", StringComparison.Ordinal))
            {
                ValidationErrors.Add(label + " contains traversal segments: " + path);
            }

            return fullPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        }
        catch (Exception ex)
        {
            ValidationErrors.Add(label + " is not a valid path: " + ex.Message);
            return path;
        }
    }

    private void RejectDangerousDirectory(string path, string label)
    {
        var root = Path.GetPathRoot(path)?.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        if (!string.IsNullOrWhiteSpace(root) && PathsEqual(path, root))
        {
            ValidationErrors.Add(label + " cannot be a drive root: " + path);
        }

        var windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        var programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        var programFilesX86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
        var system32 = Path.Combine(windows, "System32");

        foreach (var blocked in new[] { windows, programFiles, programFilesX86, system32 })
        {
            if (!string.IsNullOrWhiteSpace(blocked) && (PathsEqual(path, blocked) || IsUnder(path, blocked)))
            {
                ValidationErrors.Add(label + " points to a protected system location: " + path);
                return;
            }
        }
    }

    private static bool IsUnder(string path, string parent)
    {
        var normalizedPath = path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
        var normalizedParent = Path.GetFullPath(parent).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
        return normalizedPath.StartsWith(normalizedParent, StringComparison.OrdinalIgnoreCase);
    }

    private static bool PathsEqual(string left, string right)
    {
        return string.Equals(
            Path.GetFullPath(left).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar),
            Path.GetFullPath(right).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar),
            StringComparison.OrdinalIgnoreCase);
    }
}
