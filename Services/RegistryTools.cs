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

internal static class RegistryTools
{
    public static RegistryKey OpenUserSubKey(string sid, string subKey, bool writable)
    {
        if (!string.IsNullOrWhiteSpace(sid))
        {
            var usersPath = sid + "\\" + subKey;
            var existing = Registry.Users.OpenSubKey(usersPath, writable);
            if (existing != null)
            {
                return existing;
            }

            return Registry.Users.CreateSubKey(usersPath, writable)
                ?? throw new InvalidOperationException("Cannot create HKEY_USERS\\" + usersPath);
        }

        return Registry.CurrentUser.CreateSubKey(subKey, writable)
            ?? throw new InvalidOperationException("Cannot create HKCU\\" + subKey);
    }

    public static void LogExistingValue(RegistryKey key, string valueName, Action<string> log)
    {
        try
        {
            var value = key.GetValue(valueName, null);
            var kind = value == null ? "missing" : key.GetValueKind(valueName).ToString();
            log("Original registry value: " + key.Name + "\\" + valueName + " = " + (value ?? "<missing>") + " (" + kind + ")");
        }
        catch (Exception ex)
        {
            log("Could not read registry value " + key.Name + "\\" + valueName + ": " + ex.Message);
        }
    }
}
