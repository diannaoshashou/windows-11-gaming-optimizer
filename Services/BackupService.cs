using Microsoft.Win32;
using System.Text.Json;

namespace Windows11GamingOptimizer;

internal sealed class BackupService
{
    private readonly string backupRoot;
    private readonly Action<string> log;
    private readonly JsonSerializerOptions jsonOptions = new() { WriteIndented = true };

    public BackupService(string backupRoot, Action<string> log)
    {
        this.backupRoot = backupRoot;
        this.log = log;
        Directory.CreateDirectory(backupRoot);
    }

    public BackupSessionState CreateSession(string actionName)
    {
        Directory.CreateDirectory(backupRoot);
        var timestamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
        var dir = Path.Combine(backupRoot, timestamp);
        var suffix = 1;
        while (Directory.Exists(dir))
        {
            dir = Path.Combine(backupRoot, timestamp + "-" + suffix);
            suffix++;
        }

        Directory.CreateDirectory(dir);
        var state = new BackupSessionState
        {
            AppVersion = GetAppVersion(),
            Timestamp = DateTime.Now.ToString("o"),
            WindowsVersion = Environment.OSVersion.VersionString,
            ActionName = actionName,
            SessionDirectory = dir
        };
        SaveState(state);
        log("Created backup session: " + dir);
        return state;
    }

    public void SetRegistryValue(
        BackupSessionState session,
        RegistryHive hive,
        string subKeyPath,
        string valueName,
        object value,
        RegistryValueKind kind,
        string notes)
    {
        BackupValue(session, hive, subKeyPath, valueName, RegistryValueSnapshot.FromValue(value, kind), notes);
        using var baseKey = OpenBaseKey(hive, writable: true);
        using var key = baseKey.CreateSubKey(subKeyPath, true)
            ?? throw new InvalidOperationException("Cannot create registry key: " + FormatRoot(hive) + "\\" + subKeyPath);
        key.SetValue(valueName, value, kind);
        log("Set registry value: " + FormatRoot(hive) + "\\" + subKeyPath + "\\" + valueName + " = " + value + " (" + kind + ")");
    }

    public void DeleteRegistryValue(
        BackupSessionState session,
        RegistryHive hive,
        string subKeyPath,
        string valueName,
        string notes)
    {
        BackupValue(session, hive, subKeyPath, valueName, RegistryValueSnapshot.MissingValue(), notes);
        using var baseKey = OpenBaseKey(hive, writable: true);
        using var key = baseKey.OpenSubKey(subKeyPath, true);
        if (key == null)
        {
            log("Registry key not found while deleting value: " + FormatRoot(hive) + "\\" + subKeyPath);
            return;
        }

        key.DeleteValue(valueName, throwOnMissingValue: false);
        log("Deleted registry value: " + FormatRoot(hive) + "\\" + subKeyPath + "\\" + valueName);
    }

    public List<BackupSessionSummary> ListSessions()
    {
        if (!Directory.Exists(backupRoot))
        {
            return [];
        }

        return Directory.EnumerateDirectories(backupRoot)
            .Select(ReadSummary)
            .Where(summary => summary != null)
            .Cast<BackupSessionSummary>()
            .OrderByDescending(summary => summary.SessionDirectory, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public BackupSessionSummary? GetMostRecentSession()
    {
        return ListSessions().FirstOrDefault();
    }

    public bool RestoreMostRecent()
    {
        var summary = GetMostRecentSession();
        if (summary == null)
        {
            log("No backup session found to restore.");
            return false;
        }

        return RestoreSession(summary.SessionDirectory);
    }

    public bool RestoreSession(string sessionDirectory)
    {
        var state = LoadState(sessionDirectory);
        if (state == null)
        {
            log("Could not load backup state: " + sessionDirectory);
            return false;
        }

        log("Restoring backup session: " + sessionDirectory);
        foreach (var entry in state.RegistryValues)
        {
            try
            {
                var hive = ParseHive(entry.RootKey);
                using var baseKey = OpenBaseKey(hive, writable: true);
                using var key = baseKey.CreateSubKey(entry.RegistryKeyPath, true)
                    ?? throw new InvalidOperationException("Cannot create registry key: " + entry.RootKey + "\\" + entry.RegistryKeyPath);

                if (entry.OriginalValueMissing)
                {
                    key.DeleteValue(entry.ValueName, throwOnMissingValue: false);
                    entry.RestoreStatus = "Restored: value deleted because original was missing";
                }
                else
                {
                    var value = entry.OriginalValue.ToRegistryValue();
                    var kind = entry.OriginalValue.ParseKind();
                    key.SetValue(entry.ValueName, value ?? "", kind);
                    entry.RestoreStatus = "Restored: original value written";
                }

                log(entry.RestoreStatus + " - " + entry.DisplayPath);
            }
            catch (Exception ex)
            {
                entry.RestoreStatus = "Failed: " + ex.Message;
                log("Restore failed for " + entry.DisplayPath + ": " + ex.Message);
            }
        }

        SaveState(state);
        return state.RegistryValues.All(entry => entry.RestoreStatus.StartsWith("Restored", StringComparison.OrdinalIgnoreCase));
    }

    private void BackupValue(
        BackupSessionState session,
        RegistryHive hive,
        string subKeyPath,
        string valueName,
        RegistryValueSnapshot newValue,
        string notes)
    {
        var root = FormatRoot(hive);
        var original = RegistryValueSnapshot.MissingValue();
        var originalKind = "Missing";
        var missing = true;

        using (var baseKey = OpenBaseKey(hive, writable: false))
        using (var key = baseKey.OpenSubKey(subKeyPath, false))
        {
            if (key != null)
            {
                var value = key.GetValue(valueName, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
                if (value != null)
                {
                    var kind = key.GetValueKind(valueName);
                    original = RegistryValueSnapshot.FromValue(value, kind);
                    originalKind = kind.ToString();
                    missing = false;
                }
            }
        }

        ExportKey(session, hive, subKeyPath);
        session.RegistryValues.Add(new RegistryValueBackupEntry
        {
            AppVersion = session.AppVersion,
            Timestamp = DateTime.Now.ToString("o"),
            WindowsVersion = session.WindowsVersion,
            ActionName = session.ActionName,
            RootKey = root,
            RegistryKeyPath = subKeyPath,
            ValueName = valueName,
            OriginalValue = original,
            OriginalRegistryValueKind = originalKind,
            NewValue = newValue,
            OriginalValueMissing = missing,
            RestoreStatus = "Not restored",
            Notes = notes
        });
        SaveState(session);
        log("Backed up registry value: " + root + "\\" + subKeyPath + "\\" + valueName + " (" + originalKind + ")");
    }

    private void ExportKey(BackupSessionState session, RegistryHive hive, string subKeyPath)
    {
        try
        {
            var root = FormatRegExeRoot(hive);
            var keyPath = root + "\\" + subKeyPath;
            var fileName = MakeSafeFileName(keyPath) + ".reg";
            var outputPath = Path.Combine(session.SessionDirectory, fileName);
            ProcessTools.RunCaptured("reg.exe", "export " + ProcessTools.QuoteArg(keyPath) + " " + ProcessTools.QuoteArg(outputPath) + " /y", log);
        }
        catch (Exception ex)
        {
            log("Registry export failed for " + FormatRoot(hive) + "\\" + subKeyPath + ": " + ex.Message);
        }
    }

    private void SaveState(BackupSessionState state)
    {
        var path = Path.Combine(state.SessionDirectory, "state.json");
        File.WriteAllText(path, JsonSerializer.Serialize(state, jsonOptions), System.Text.Encoding.UTF8);
    }

    private BackupSessionState? LoadState(string sessionDirectory)
    {
        var path = Path.Combine(sessionDirectory, "state.json");
        if (!File.Exists(path))
        {
            return null;
        }

        return JsonSerializer.Deserialize<BackupSessionState>(File.ReadAllText(path, System.Text.Encoding.UTF8));
    }

    private BackupSessionSummary? ReadSummary(string sessionDirectory)
    {
        try
        {
            var state = LoadState(sessionDirectory);
            if (state == null)
            {
                return null;
            }

            return new BackupSessionSummary
            {
                SessionDirectory = sessionDirectory,
                ActionName = state.ActionName,
                Timestamp = state.Timestamp,
                ValueCount = state.RegistryValues.Count
            };
        }
        catch
        {
            return null;
        }
    }

    private static RegistryKey OpenBaseKey(RegistryHive hive, bool writable)
    {
        return RegistryKey.OpenBaseKey(hive, RegistryView.Default);
    }

    private static string FormatRoot(RegistryHive hive)
    {
        return hive switch
        {
            RegistryHive.LocalMachine => "HKEY_LOCAL_MACHINE",
            RegistryHive.Users => "HKEY_USERS",
            RegistryHive.CurrentUser => "HKEY_CURRENT_USER",
            _ => hive.ToString()
        };
    }

    private static string FormatRegExeRoot(RegistryHive hive)
    {
        return hive switch
        {
            RegistryHive.LocalMachine => "HKLM",
            RegistryHive.Users => "HKU",
            RegistryHive.CurrentUser => "HKCU",
            _ => FormatRoot(hive)
        };
    }

    private static RegistryHive ParseHive(string rootKey)
    {
        return rootKey switch
        {
            "HKEY_LOCAL_MACHINE" => RegistryHive.LocalMachine,
            "HKEY_USERS" => RegistryHive.Users,
            "HKEY_CURRENT_USER" => RegistryHive.CurrentUser,
            _ => throw new InvalidOperationException("Unsupported registry root: " + rootKey)
        };
    }

    private static string MakeSafeFileName(string value)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var chars = value.Select(ch => invalid.Contains(ch) || ch == '\\' || ch == '/' || ch == ':' ? '_' : ch).ToArray();
        return new string(chars);
    }

    private static string GetAppVersion()
    {
        return typeof(Program).Assembly.GetName().Version?.ToString() ?? "0.2.0";
    }
}
