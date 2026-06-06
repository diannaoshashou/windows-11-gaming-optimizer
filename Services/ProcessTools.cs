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

    public static string RunCaptured(string fileName, string arguments, Action<string> log)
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
        var stdout = process.StandardOutput.ReadToEnd();
        var stderr = process.StandardError.ReadToEnd();
        process.WaitForExit();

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

    public static bool OpenMicrosoftEdgeUri(string uri, Action<string> log)
    {
        var edgePath = FindMicrosoftEdge(log);
        if (string.IsNullOrWhiteSpace(edgePath))
        {
            log("Microsoft Edge executable was not found. Could not open: " + uri);
            return false;
        }

        try
        {
            log("Open Microsoft Edge: " + edgePath + " " + uri);
            Process.Start(new ProcessStartInfo
            {
                FileName = edgePath,
                Arguments = QuoteArg(uri),
                UseShellExecute = false
            });
            return true;
        }
        catch (Exception ex)
        {
            log("Could not open Microsoft Edge URL: " + ex.Message);
            return false;
        }
    }

    private static string? FindMicrosoftEdge(Action<string> log)
    {
        var candidates = new[]
        {
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Microsoft", "Edge", "Application", "msedge.exe"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Microsoft", "Edge", "Application", "msedge.exe"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Microsoft", "Edge", "Application", "msedge.exe")
        };

        foreach (var candidate in candidates)
        {
            if (File.Exists(candidate))
            {
                log("Found Microsoft Edge: " + candidate);
                return candidate;
            }
        }

        try
        {
            using var process = new Process();
            process.StartInfo = new ProcessStartInfo
            {
                FileName = "where.exe",
                Arguments = "msedge",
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
                log("Found Microsoft Edge: " + first);
                return first;
            }
        }
        catch (Exception ex)
        {
            log("where msedge failed: " + ex.Message);
        }

        return null;
    }

    public static async Task TryCreateRestorePointAsync(string description, Action<string> log)
    {
        try
        {
            log("Trying to create Windows restore point: " + description);
            await RunVisibleAsync(
                "powershell.exe",
                "-NoProfile -Command " + QuoteArg("Checkpoint-Computer -Description " + PowerShellSingleQuote(description) + " -RestorePointType MODIFY_SETTINGS"),
                log);
            log("Windows restore point request completed.");
        }
        catch (Exception ex)
        {
            log("Windows restore point creation failed or System Restore is disabled: " + ex.Message);
            MessageBox.Show(
                "无法创建 Windows 系统还原点，可能是系统还原未启用。\n\n程序会继续使用自己的注册表备份/恢复记录。\n\n错误：" + ex.Message,
                "系统还原点创建失败",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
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

    public static string PowerShellSingleQuote(string value)
    {
        return "'" + value.Replace("'", "''") + "'";
    }
}
