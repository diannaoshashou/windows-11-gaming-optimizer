using Microsoft.Win32;

namespace Windows11GamingOptimizer;

internal sealed class RegistryValueBackupEntry
{
    public string AppVersion { get; set; } = "";
    public string Timestamp { get; set; } = "";
    public string WindowsVersion { get; set; } = "";
    public string ActionName { get; set; } = "";
    public string RootKey { get; set; } = "";
    public string RegistryKeyPath { get; set; } = "";
    public string ValueName { get; set; } = "";
    public RegistryValueSnapshot OriginalValue { get; set; } = new();
    public string OriginalRegistryValueKind { get; set; } = "";
    public RegistryValueSnapshot NewValue { get; set; } = new();
    public bool OriginalValueMissing { get; set; }
    public string RestoreStatus { get; set; } = "Not restored";
    public string Notes { get; set; } = "";

    public string DisplayPath => RootKey + "\\" + RegistryKeyPath + "\\" + ValueName;
}

internal sealed class RegistryValueSnapshot
{
    public bool Missing { get; set; }
    public string? Data { get; set; }
    public string[]? MultiStringData { get; set; }
    public string? BinaryBase64 { get; set; }
    public string Kind { get; set; } = "";

    public static RegistryValueSnapshot MissingValue()
    {
        return new RegistryValueSnapshot { Missing = true, Kind = "Missing" };
    }

    public static RegistryValueSnapshot FromValue(object? value, RegistryValueKind kind)
    {
        if (value == null)
        {
            return MissingValue();
        }

        var snapshot = new RegistryValueSnapshot
        {
            Missing = false,
            Kind = kind.ToString()
        };

        if (kind == RegistryValueKind.MultiString && value is string[] multi)
        {
            snapshot.MultiStringData = multi;
        }
        else if (kind == RegistryValueKind.Binary && value is byte[] bytes)
        {
            snapshot.BinaryBase64 = Convert.ToBase64String(bytes);
        }
        else
        {
            snapshot.Data = Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture);
        }

        return snapshot;
    }

    public object? ToRegistryValue()
    {
        if (Missing)
        {
            return null;
        }

        var kind = ParseKind();
        return kind switch
        {
            RegistryValueKind.DWord => int.TryParse(Data, out var intValue) ? intValue : 0,
            RegistryValueKind.QWord => long.TryParse(Data, out var longValue) ? longValue : 0L,
            RegistryValueKind.MultiString => MultiStringData ?? [],
            RegistryValueKind.Binary => string.IsNullOrWhiteSpace(BinaryBase64) ? Array.Empty<byte>() : Convert.FromBase64String(BinaryBase64),
            _ => Data ?? ""
        };
    }

    public RegistryValueKind ParseKind()
    {
        return Enum.TryParse<RegistryValueKind>(Kind, out var kind) ? kind : RegistryValueKind.String;
    }
}

internal sealed class BackupSessionState
{
    public string AppVersion { get; set; } = "";
    public string Timestamp { get; set; } = "";
    public string WindowsVersion { get; set; } = "";
    public string ActionName { get; set; } = "";
    public string SessionDirectory { get; set; } = "";
    public List<RegistryValueBackupEntry> RegistryValues { get; set; } = [];
}

internal sealed class BackupSessionSummary
{
    public string SessionDirectory { get; set; } = "";
    public string ActionName { get; set; } = "";
    public string Timestamp { get; set; } = "";
    public int ValueCount { get; set; }
}
