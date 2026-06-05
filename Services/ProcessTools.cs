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

internal static class ProcessTools
{
    public static bool IsAdministrator()
    {
        using var identity = WindowsIdentity.GetCurrent();
        var principal = new WindowsPrincipal(identity);
        return principal.IsInRole(WindowsBuiltInRole.Administrator);
    }

    public static string QuoteArg(string value)
    {
        return "\"" + value.Replace("\"", "\\\"") + "\"";
    }

    public static async Task<string> RunCapturedAsync(string fileName, string arguments, Action<string> log)
    {
        log("Command: " + fileName + " " + arguments);
        using var process = new Process();
        process.StartInfo = new ProcessStartInfo
        {
            FileName = fileName,
            Arguments = arguments,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };

        process.Start();
        var stdoutTask = process.StandardOutput.ReadToEndAsync();
        var stderrTask = process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync();
        var stdout = await stdoutTask;
        var stderr = await stderrTask;

        if (!string.IsNullOrWhiteSpace(stdout))
        {
            log(stdout.Trim());
        }
        if (!string.IsNullOrWhiteSpace(stderr))
        {
            log(stderr.Trim());
        }
        if (process.ExitCode != 0)
        {
            throw new InvalidOperationException(fileName + " exited with code " + process.ExitCode);
        }

        return stdout + stderr;
    }

    public static async Task RunVisibleAsync(string fileName, string arguments, Action<string> log)
    {
        log("Visible command: " + fileName + " " + arguments);
        using var process = new Process();
        process.StartInfo = new ProcessStartInfo
        {
            FileName = fileName,
            Arguments = arguments,
            UseShellExecute = true,
            WindowStyle = ProcessWindowStyle.Normal
        };

        process.Start();
        await process.WaitForExitAsync();
        if (process.ExitCode != 0)
        {
            throw new InvalidOperationException(fileName + " exited with code " + process.ExitCode);
        }
    }

    public static void OpenUri(string uri, Action<string> log)
    {
        try
        {
            log("Open: " + uri);
            Process.Start(new ProcessStartInfo
            {
                FileName = uri,
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            log("Could not open " + uri + ": " + ex.Message);
        }
    }

    public static void StartToolPreferInheritedAdmin(string fileName, string workingDirectory, Action<string> log)
    {
        try
        {
            log("Start tool with inherited admin token: " + fileName);
            Process.Start(new ProcessStartInfo
            {
                FileName = fileName,
                UseShellExecute = true,
                WorkingDirectory = workingDirectory
            });
            return;
        }
        catch (Exception ex)
        {
            log("Inherited start failed: " + ex.Message);
        }

        try
        {
            log("Retry tool start with runas: " + fileName);
            Process.Start(new ProcessStartInfo
            {
                FileName = fileName,
                UseShellExecute = true,
                Verb = "runas",
                WorkingDirectory = workingDirectory
            });
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == 1223)
        {
            log("User cancelled Autoruns UAC prompt.");
        }
        catch (Exception ex)
        {
            log("runas start failed: " + ex.Message);
        }
    }

    public static string? FindWinget(string userProfile, Action<string> log)
    {
        var candidates = new[]
        {
            Path.Combine(userProfile, "AppData", "Local", "Microsoft", "WindowsApps", "winget.exe"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Microsoft", "WindowsApps", "winget.exe")
        };

        foreach (var candidate in candidates)
        {
            if (File.Exists(candidate))
            {
                log("Found winget: " + candidate);
                return candidate;
            }
        }

        try
        {
            using var process = new Process();
            process.StartInfo = new ProcessStartInfo
            {
                FileName = "where.exe",
                Arguments = "winget",
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            };
            process.Start();
            var output = process.StandardOutput.ReadToEnd();
            process.WaitForExit(3000);
            var first = output.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
            if (!string.IsNullOrWhiteSpace(first) && File.Exists(first))
            {
                log("Found winget: " + first);
                return first;
            }
        }
        catch (Exception ex)
        {
            log("where winget failed: " + ex.Message);
        }

        return null;
    }
}
