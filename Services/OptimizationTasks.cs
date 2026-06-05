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

internal sealed partial class OptimizerForm : Form
{
    private async Task EnableGameMode()
    {
        using var key = RegistryTools.OpenUserSubKey(context.UserSid, @"Software\Microsoft\GameBar", true);
        RegistryTools.LogExistingValue(key, "AutoGameModeEnabled", Log);
        key.SetValue("AutoGameModeEnabled", 1, RegistryValueKind.DWord);
        restoreNotes.Add(@"Game Mode: 设置 > 游戏 > 游戏模式，或恢复日志中 HKCU\Software\Microsoft\GameBar\AutoGameModeEnabled 的原始值。");
        ProcessTools.OpenUri("ms-settings:gaming-gamemode", Log);
        await WaitForUserAsync("Windows 游戏模式设置");
    }

    private async Task EnablePowerPlanAsync()
    {
        var previous = await ProcessTools.RunCapturedAsync("powercfg.exe", "/getactivescheme", Log);
        Log("Previous active power scheme: " + previous.Trim());
        var previousGuid = Regex.Match(previous, @"[0-9a-fA-F-]{36}").Value;

        var ultimateGuid = "";
        try
        {
            var output = await ProcessTools.RunCapturedAsync("powercfg.exe", "-duplicatescheme e9a42b02-d5df-448d-aa00-03f14749eb61", Log);
            ultimateGuid = Regex.Match(output, @"[0-9a-fA-F-]{36}").Value;
        }
        catch (Exception ex)
        {
            Log("Creating Ultimate Performance failed: " + ex.Message);
        }

        if (string.IsNullOrWhiteSpace(ultimateGuid))
        {
            var list = await ProcessTools.RunCapturedAsync("powercfg.exe", "/list", Log);
            foreach (Match match in Regex.Matches(list, @"([0-9a-fA-F-]{36}).*(Ultimate|卓越|卓著|最佳)", RegexOptions.IgnoreCase))
            {
                ultimateGuid = match.Groups[1].Value;
                break;
            }
        }

        if (!string.IsNullOrWhiteSpace(ultimateGuid))
        {
            await ProcessTools.RunCapturedAsync("powercfg.exe", "-setactive " + ultimateGuid, Log);
            restoreNotes.Add("Power plan: 如需恢复，运行 powercfg -setactive " + previousGuid + "。如需删除本次创建的 Ultimate Performance，运行 powercfg -delete " + ultimateGuid + "。");
            return;
        }

        await ProcessTools.RunCapturedAsync("powercfg.exe", "-setactive 8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c", Log);
        restoreNotes.Add("Power plan: 如需恢复，运行 powercfg -setactive " + previousGuid + "。");
    }

    private void OptimizeEdge()
    {
        using var key = RegistryTools.OpenUserSubKey(context.UserSid, @"Software\Policies\Microsoft\Edge", true);
        RegistryTools.LogExistingValue(key, "StartupBoostEnabled", Log);
        RegistryTools.LogExistingValue(key, "BackgroundModeEnabled", Log);
        RegistryTools.LogExistingValue(key, "HardwareAccelerationModeEnabled", Log);

        key.SetValue("StartupBoostEnabled", 0, RegistryValueKind.DWord);
        key.SetValue("BackgroundModeEnabled", 0, RegistryValueKind.DWord);
        key.SetValue("HardwareAccelerationModeEnabled", 1, RegistryValueKind.DWord);

        restoreNotes.Add(@"Edge: 删除或恢复日志中的 HKCU\Software\Policies\Microsoft\Edge\StartupBoostEnabled、BackgroundModeEnabled、HardwareAccelerationModeEnabled。");
    }

    private void CleanTempFiles()
    {
        var proceed = ConfirmRiskAction(
            "确认清理临时文件",
            """
            即将清理用户临时目录和 Windows 临时目录。

            可能的后果：
            - 正在被软件使用的临时文件会被跳过。
            - 已删除的临时文件通常无法恢复。
            - 某些安装包缓存或应用缓存可能被删除，之后软件可能需要重新生成缓存。

            这不会删除你的桌面、文档、下载、图片或游戏存档。
            """,
            "继续清理");

        if (!proceed)
        {
            Log("用户取消了临时文件清理，自动进入下一步。");
            restoreNotes.Add("Temp files: 用户已取消清理，没有删除临时文件。");
            return;
        }

        Log("用户确认清理临时文件。");
        var userDeleted = FileTools.CleanDirectory(context.UserTemp, Log);
        var windowsDeleted = FileTools.CleanDirectory(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Temp"), Log);
        Log("Deleted user temp items: " + userDeleted);
        Log("Deleted Windows temp items: " + windowsDeleted);
        restoreNotes.Add("Temp files: 临时文件删除后通常无法恢复；被占用或拒绝访问的文件已自动跳过。");
    }

    private async Task RemoveEdgeGameAssistAsync()
    {
        var proceed = ConfirmRiskAction(
            "确认移除 Edge Game Assist",
            """
            即将尝试移除 Edge Game Assist 相关 Appx 包。

            可能的后果：
            - Xbox Game Bar 内某些 Edge 游戏助手小组件可能不可用。
            - 如果系统没有这个组件，本步骤会记录为空或失败，但不会影响后续优化。
            - 程序只匹配 Edge Game Assist，不会强删 Xbox 核心组件或系统目录。

            如果你不确定，可以点击取消，程序会直接进入下一步。
            """,
            "继续移除");

        if (!proceed)
        {
            Log("用户取消了 Edge Game Assist 移除，自动进入下一步。");
            restoreNotes.Add("Edge Game Assist: 用户已取消移除，没有卸载相关组件。");
            return;
        }

        Log("用户确认尝试移除 Edge Game Assist。");
        const string command = "Get-AppxPackage -AllUsers | Where-Object { $_.Name -like '*Edge*Game*Assist*' -or $_.PackageFullName -like '*Edge*Game*Assist*' } | ForEach-Object { Remove-AppxPackage -Package $_.PackageFullName -AllUsers -ErrorAction Continue }";
        await ProcessTools.RunCapturedAsync("powershell.exe", "-NoProfile -Command " + ProcessTools.QuoteArg(command), Log);
        restoreNotes.Add("Edge Game Assist: 如需恢复，请从 Microsoft Store 或 Xbox Game Bar 相关入口重新安装对应组件。");
    }

    private async Task OpenGraphicsAndStartupSettings()
    {
        ProcessTools.OpenUri("ms-settings:display-advancedgraphics-default", Log);
        await WaitForUserAsync("Windows 图形默认设置");

        ProcessTools.OpenUri("ms-settings:startupapps", Log);
        await WaitForUserAsync("Windows 启动应用设置");

        restoreNotes.Add("Graphics/startup apps: 图形设置和启动项由用户在 Windows 设置中手动调整。");
    }

    private async Task DownloadAndLaunchAutorunsAsync()
    {
        var autorunsDir = Path.Combine(context.UserProfile, "Autoruns");
        var zipPath = Path.Combine(Path.GetTempPath(), "Autoruns.zip");
        Directory.CreateDirectory(autorunsDir);

        using var client = new HttpClient();
        client.Timeout = TimeSpan.FromMinutes(3);
        var data = await client.GetByteArrayAsync("https://download.sysinternals.com/files/Autoruns.zip");
        await File.WriteAllBytesAsync(zipPath, data);
        ZipFile.ExtractToDirectory(zipPath, autorunsDir, true);

        var autorunsExe = Path.Combine(autorunsDir, "Autoruns64.exe");
        if (!File.Exists(autorunsExe))
        {
            throw new FileNotFoundException("Autoruns64.exe was not found after extraction.", autorunsExe);
        }

        ProcessTools.StartToolPreferInheritedAdmin(autorunsExe, autorunsDir, Log);
        await WaitForUserAsync("Microsoft Sysinternals Autoruns");
        restoreNotes.Add("Autoruns: 如需移除工具文件，删除 " + autorunsDir + "。");
    }

    private async Task InstallAfterburnerAsync()
    {
        var winget = ProcessTools.FindWinget(context.UserProfile, Log);
        if (string.IsNullOrWhiteSpace(winget))
        {
            Log("winget not found. Checking existing MSI Afterburner downloads before opening download URL.");
            await OpenAfterburnerDownloadIfMissingAsync();
            restoreNotes.Add("MSI Afterburner: 如果通过 MSI 页面手动安装，可在 设置 > 应用 > 已安装的应用 中卸载。");
            return;
        }

        try
        {
            await ProcessTools.RunVisibleAsync(winget, "install --id Guru3D.Afterburner --source winget --interactive --accept-source-agreements --accept-package-agreements", Log);
            restoreNotes.Add("MSI Afterburner: 可在 设置 > 应用 > 已安装的应用 中卸载。");
        }
        catch (Exception ex)
        {
            Log("winget install failed: " + ex.Message);
            await OpenAfterburnerDownloadIfMissingAsync();
        }
    }

    private async Task OpenAfterburnerDownloadIfMissingAsync()
    {
        var existingFiles = FindExistingAfterburnerDownloads();
        if (existingFiles.Count > 0)
        {
            Log("发现本机已经存在 MSI Afterburner 下载文件，跳过自动打开下载链接。");
            foreach (var file in existingFiles)
            {
                Log("Existing MSI Afterburner file: " + file);
            }

            restoreNotes.Add("MSI Afterburner: 已检测到下载目录里存在 " + AfterburnerFileName + " 或同名副本，程序没有重复打开下载链接。");
            return;
        }

        Log("未发现现有 MSI Afterburner 下载文件，打开 MSI 直链。");
        ProcessTools.OpenUri(AfterburnerDownloadUrl, Log);
        await WaitForUserAsync("MSI Afterburner 下载链接");
    }

    private List<string> FindExistingAfterburnerDownloads()
    {
        var matches = new List<string>();
        var dirs = GetKnownDownloadDirectories();
        var pattern = new Regex(@"^MSIAfterburnerSetup467Beta2( \(\d+\))?\.zip(\.crdownload)?$", RegexOptions.IgnoreCase);

        foreach (var dir in dirs)
        {
            try
            {
                Log("检查下载目录: " + dir);
                if (!Directory.Exists(dir))
                {
                    Log("下载目录不存在，跳过: " + dir);
                    continue;
                }

                foreach (var file in Directory.EnumerateFiles(dir, "MSIAfterburnerSetup467Beta2*"))
                {
                    if (pattern.IsMatch(Path.GetFileName(file)))
                    {
                        matches.Add(file);
                    }
                }
            }
            catch (Exception ex)
            {
                Log("检查下载目录失败: " + dir + " - " + ex.Message);
            }
        }

        return matches.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }

    private List<string> GetKnownDownloadDirectories()
    {
        var dirs = new List<string>();

        foreach (var dir in GetEdgeDownloadDirectories())
        {
            AddDirectory(dirs, dir);
        }

        AddDirectory(dirs, GetWindowsDownloadsDirectory());
        AddDirectory(dirs, Path.Combine(context.UserProfile, "Downloads"));

        return dirs;
    }

    private IEnumerable<string> GetEdgeDownloadDirectories()
    {
        var edgeUserData = Path.Combine(context.UserProfile, "AppData", "Local", "Microsoft", "Edge", "User Data");
        if (!Directory.Exists(edgeUserData))
        {
            yield break;
        }

        IEnumerable<string> preferenceFiles;
        try
        {
            preferenceFiles = Directory.EnumerateFiles(edgeUserData, "Preferences", SearchOption.AllDirectories).ToList();
        }
        catch (Exception ex)
        {
            Log("读取 Edge profile 目录失败: " + ex.Message);
            yield break;
        }

        foreach (var preferenceFile in preferenceFiles)
        {
            string? downloadDir = null;
            try
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(preferenceFile));
                if (doc.RootElement.TryGetProperty("download", out var download) &&
                    download.TryGetProperty("default_directory", out var defaultDirectory) &&
                    defaultDirectory.ValueKind == JsonValueKind.String)
                {
                    downloadDir = defaultDirectory.GetString();
                }
            }
            catch (Exception ex)
            {
                Log("读取 Edge Preferences 失败: " + preferenceFile + " - " + ex.Message);
            }

            if (!string.IsNullOrWhiteSpace(downloadDir))
            {
                yield return ExpandOriginalUserPath(downloadDir);
            }
        }
    }

    private string GetWindowsDownloadsDirectory()
    {
        try
        {
            using var key = Registry.Users.OpenSubKey(context.UserSid + @"\Software\Microsoft\Windows\CurrentVersion\Explorer\User Shell Folders");
            var raw = key?.GetValue("{374DE290-123F-4565-9164-39C4925E467B}")?.ToString();
            if (!string.IsNullOrWhiteSpace(raw))
            {
                return ExpandOriginalUserPath(raw);
            }
        }
        catch (Exception ex)
        {
            Log("读取 Windows Downloads 目录失败: " + ex.Message);
        }

        return Path.Combine(context.UserProfile, "Downloads");
    }

    private string ExpandOriginalUserPath(string path)
    {
        var expanded = path
            .Replace("%USERPROFILE%", context.UserProfile, StringComparison.OrdinalIgnoreCase)
            .Replace("%HOMEDRIVE%%HOMEPATH%", context.UserProfile, StringComparison.OrdinalIgnoreCase);

        return Environment.ExpandEnvironmentVariables(expanded);
    }

    private static void AddDirectory(List<string> dirs, string? dir)
    {
        if (string.IsNullOrWhiteSpace(dir))
        {
            return;
        }

        try
        {
            var fullPath = Path.GetFullPath(dir);
            if (!dirs.Contains(fullPath, StringComparer.OrdinalIgnoreCase))
            {
                dirs.Add(fullPath);
            }
        }
        catch
        {
            // Ignore invalid paths from browser preferences.
        }
    }

    private async Task DisableVbs()
    {
        using var deviceGuard = Registry.LocalMachine.CreateSubKey(@"SYSTEM\CurrentControlSet\Control\DeviceGuard", true)
            ?? throw new InvalidOperationException("Cannot open DeviceGuard registry key.");
        RegistryTools.LogExistingValue(deviceGuard, "EnableVirtualizationBasedSecurity", Log);
        deviceGuard.SetValue("EnableVirtualizationBasedSecurity", 0, RegistryValueKind.DWord);

        using var hvci = Registry.LocalMachine.CreateSubKey(@"SYSTEM\CurrentControlSet\Control\DeviceGuard\Scenarios\HypervisorEnforcedCodeIntegrity", true)
            ?? throw new InvalidOperationException("Cannot open HVCI registry key.");
        RegistryTools.LogExistingValue(hvci, "Enabled", Log);
        hvci.SetValue("Enabled", 0, RegistryValueKind.DWord);

        Log("VBS / 内存完整性手动检查路径：Windows 安全中心 > 设备安全性 > 内核隔离 > 内存完整性。");
        Log("如果 Windows 仍显示已开启，请重启后再检查；如果要恢复安全防护，请在该页面重新开启内存完整性。");
        ProcessTools.OpenUri("windowsdefender://", Log);
        await WaitForUserAsync("Windows 安全中心");
        restoreNotes.Add(@"VBS / memory integrity: 若要恢复，打开 Windows 安全中心 > 设备安全性 > 内核隔离，重新开启内存完整性；或把 HKLM\SYSTEM\CurrentControlSet\Control\DeviceGuard\EnableVirtualizationBasedSecurity 和 HKLM\SYSTEM\CurrentControlSet\Control\DeviceGuard\Scenarios\HypervisorEnforcedCodeIntegrity\Enabled 恢复为日志中的原始值。");
    }

    private async Task PauseWindowsUpdate()
    {
        using var pauseForm = new WindowsUpdatePauseForm();
        if (pauseForm.ShowDialog(this) != DialogResult.OK)
        {
            Log("用户取消了 Windows Update 暂停设置，自动进入下一步。");
            restoreNotes.Add("Windows Update: 用户已取消暂停设置，没有修改更新暂停日期。");
            return;
        }

        var startUtc = DateTime.UtcNow;
        var endLocal = pauseForm.PauseUntil.Date;
        var endUtc = endLocal.AddDays(1).AddSeconds(-1).ToUniversalTime();
        var startPolicyDate = startUtc.ToString("yyyy-MM-dd");
        var startIso = startUtc.ToString("yyyy-MM-ddTHH:mm:ssZ");
        var endIso = endUtc.ToString("yyyy-MM-ddTHH:mm:ssZ");
        var updatePolicyDate = DateTime.Now.ToString("yyyy-MM-dd 00:00:00");

        using var policyKey = Registry.LocalMachine.CreateSubKey(@"SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate", true)
            ?? throw new InvalidOperationException("Cannot open WindowsUpdate policy registry key.");

        foreach (var valueName in new[] { "PauseQualityUpdates", "PauseFeatureUpdates", "PauseQualityUpdatesStartTime", "PauseFeatureUpdatesStartTime" })
        {
            RegistryTools.LogExistingValue(policyKey, valueName, Log);
        }

        policyKey.SetValue("PauseQualityUpdates", 1, RegistryValueKind.DWord);
        policyKey.SetValue("PauseFeatureUpdates", 1, RegistryValueKind.DWord);
        policyKey.SetValue("PauseQualityUpdatesStartTime", startPolicyDate, RegistryValueKind.String);
        policyKey.SetValue("PauseFeatureUpdatesStartTime", startPolicyDate, RegistryValueKind.String);

        using var uxKey = Registry.LocalMachine.CreateSubKey(@"SOFTWARE\Microsoft\WindowsUpdate\UX\Settings", true)
            ?? throw new InvalidOperationException("Cannot open WindowsUpdate UX settings registry key.");
        foreach (var valueName in new[] { "PauseFeatureUpdatesStartTime", "PauseFeatureUpdatesEndTime", "PauseQualityUpdatesStartTime", "PauseQualityUpdatesEndTime", "PauseUpdatesStartTime", "PauseUpdatesExpiryTime" })
        {
            RegistryTools.LogExistingValue(uxKey, valueName, Log);
        }

        uxKey.SetValue("PauseFeatureUpdatesStartTime", startIso, RegistryValueKind.String);
        uxKey.SetValue("PauseFeatureUpdatesEndTime", endIso, RegistryValueKind.String);
        uxKey.SetValue("PauseQualityUpdatesStartTime", startIso, RegistryValueKind.String);
        uxKey.SetValue("PauseQualityUpdatesEndTime", endIso, RegistryValueKind.String);
        uxKey.SetValue("PauseUpdatesStartTime", startIso, RegistryValueKind.String);
        uxKey.SetValue("PauseUpdatesExpiryTime", endIso, RegistryValueKind.String);

        using var settingsKey = Registry.LocalMachine.CreateSubKey(@"SOFTWARE\Microsoft\WindowsUpdate\UpdatePolicy\Settings", true)
            ?? throw new InvalidOperationException("Cannot open WindowsUpdate UpdatePolicy settings registry key.");
        foreach (var valueName in new[] { "PausedFeatureStatus", "PausedQualityStatus", "PausedFeatureDate", "PausedQualityDate" })
        {
            RegistryTools.LogExistingValue(settingsKey, valueName, Log);
        }

        settingsKey.SetValue("PausedFeatureStatus", 1, RegistryValueKind.DWord);
        settingsKey.SetValue("PausedQualityStatus", 1, RegistryValueKind.DWord);
        settingsKey.SetValue("PausedFeatureDate", updatePolicyDate, RegistryValueKind.String);
        settingsKey.SetValue("PausedQualityDate", updatePolicyDate, RegistryValueKind.String);

        Log("Windows Update 已按用户选择写入暂停设置。");
        Log("选择天数: " + pauseForm.PauseDays + " 天");
        Log("目前已暂停到: " + endLocal.ToString("yyyy-MM-dd"));
        Log("提示：Windows 设置页可能按系统版本和策略限制实际可选范围，最终状态以 Windows Update 页面显示为准。");

        using var resultForm = new PauseResultForm(endLocal, pauseForm.PauseDays);
        resultForm.ShowDialog(this);

        ProcessTools.OpenUri("ms-settings:windowsupdate", Log);
        await WaitForUserAsync("Windows Update 设置");
        restoreNotes.Add(@"Windows Update: 若要恢复，打开 设置 > Windows Update > 恢复更新；或删除 HKLM\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate 下 PauseQualityUpdates、PauseFeatureUpdates、PauseQualityUpdatesStartTime、PauseFeatureUpdatesStartTime，并清理 HKLM\SOFTWARE\Microsoft\WindowsUpdate\UX\Settings 下 Pause* 相关值。");
    }
}
