using Microsoft.Win32;
using System.ComponentModel;
using System.Diagnostics;
using System.IO.Compression;
using System.Net.Http;
using System.Security.Principal;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Windows11GamingOptimizer;

internal sealed partial class OptimizerForm : Form
{
    private const string EdgeGameAssistPackageName = "Microsoft.Edge.GameAssist";
    private static readonly JsonSerializerOptions CompactJsonOptions = new() { WriteIndented = false };
    private static readonly JsonSerializerOptions IndentedJsonOptions = new() { WriteIndented = true };

    private async Task EnableGameMode()
    {
        var session = backupService.CreateSession("Enable Windows Game Mode");
        backupService.SetRegistryValue(
            session,
            RegistryHive.Users,
            context.UserSid + @"\Software\Microsoft\GameBar",
            "AutoGameModeEnabled",
            1,
            RegistryValueKind.DWord,
            "Enable Windows Game Mode.");
        restoreNotes.Add(@"Game Mode: 可通过“恢复之前设置”恢复 HKCU\Software\Microsoft\GameBar\AutoGameModeEnabled。");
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

    private Task ClearEdgePolicyValuesAsync()
    {
        Log("Clearing only old optimizer-created Edge policy values.");
        Log("No Edge profile, Cookies, Preferences, login state, or User Data files will be modified.");
        var values = new[] { "StartupBoostEnabled", "BackgroundModeEnabled", "HardwareAccelerationModeEnabled" };
        using var key = Registry.Users.OpenSubKey(context.UserSid + @"\Software\Policies\Microsoft\Edge");
        var existing = values.Where(value => key?.GetValue(value) != null).ToList();
        if (existing.Count == 0)
        {
            Log("No optimizer-related Edge policy values found.");
            MessageBox.Show("没有找到本工具相关的 Edge 策略值。\n\n如果 Edge 仍显示 Managed by your organization，请在 Edge 的 edge://policy 页面查看具体策略来源。", "未发现 Edge 策略值", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return Task.CompletedTask;
        }

        var body = "将删除下面这些 Edge 策略值，用于清理旧版本造成的 Managed by your organization 提示：\n\n" +
                   string.Join(Environment.NewLine, existing.Select(value => @"HKCU\Software\Policies\Microsoft\Edge\" + value)) +
                   "\n\n不会修改 Edge Cookies、登录状态、Preferences 或 User Data。";
        if (!ConfirmRiskAction("清理 Edge 管理策略提示", body, "删除这些策略值"))
        {
            Log("User cancelled Edge policy cleanup.");
            return Task.CompletedTask;
        }

        var session = backupService.CreateSession("Clear Edge policy values");
        foreach (var value in existing)
        {
            backupService.DeleteRegistryValue(
                session,
                RegistryHive.Users,
                context.UserSid + @"\Software\Policies\Microsoft\Edge",
                value,
                "Clear old optimizer-created Edge policy value.");
        }

        restoreNotes.Add("Edge policy cleanup: 已删除旧版本写入的 Edge 策略值；可用“恢复之前设置”还原。");
        MessageBox.Show("已清理本工具旧版本写入的 Edge 策略值。\n\n请完全关闭并重新打开 Edge 后检查 Managed by your organization 是否消失。", "Edge 策略已清理", MessageBoxButtons.OK, MessageBoxIcon.Information);
        return Task.CompletedTask;
    }

    private async Task OpenEdgeSystemSettingsGuidance()
    {
        Log("Opening Edge system settings manually.");
        Log("No Edge registry policy values will be written.");
        Log("No Edge profile, Cookies, Preferences, login state, or User Data files will be modified.");

        if (!ProcessTools.OpenMicrosoftEdgeUri("edge://settings/system/manageSystem", Log))
        {
            MessageBox.Show(
                "未找到 Microsoft Edge，无法自动打开 Edge 设置页。\n\n请手动打开 Edge，然后在地址栏输入：\nedge://settings/system/manageSystem",
                "无法打开 Edge",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
            return;
        }

        await WaitForUserAsync("Microsoft Edge 系统设置");
        restoreNotes.Add("Edge system settings: 本工具只打开 Edge 设置页，不写入注册表，不修改 Edge 用户资料、Cookie、登录状态或 Preferences。");
    }

    private Task ApplyEdgeUserSettingsNoPolicyAsync()
    {
        Log("Applying Edge user settings without policy registry keys.");
        Log("Target settings: Startup Boost off, background mode off, hardware acceleration on, video enhancement off.");
        Log("No Edge Cookies, login state, passwords, history, or profile databases will be deleted.");

        var paths = GetEdgeSettingsPaths();
        if (!File.Exists(paths.LocalStatePath) || !File.Exists(paths.DefaultPreferencesPath))
        {
            var missing = new List<string>();
            if (!File.Exists(paths.LocalStatePath))
            {
                missing.Add(paths.LocalStatePath);
            }
            if (!File.Exists(paths.DefaultPreferencesPath))
            {
                missing.Add(paths.DefaultPreferencesPath);
            }

            var message = "没有找到需要修改的 Edge 用户设置文件：" + Environment.NewLine + Environment.NewLine + string.Join(Environment.NewLine, missing);
            Log(message);
            MessageBox.Show(message, "Edge 用户设置文件不存在", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return Task.CompletedTask;
        }

        var runningEdgeCount = CountRunningProcesses("msedge");
        var runningWebViewCount = CountRunningProcesses("msedgewebview2");
        Log("Running msedge.exe process count: " + runningEdgeCount);
        Log("Running msedgewebview2.exe process count, ignored for blocking: " + runningWebViewCount);

        var runningWarning = runningEdgeCount > 0
            ? "警告：检测到 Microsoft Edge 仍在运行，当前有 " + runningEdgeCount + " 个 msedge.exe 进程。" + Environment.NewLine +
              "本工具会继续执行强制写入，但 Edge 之后仍可能把运行中的旧状态写回这些文件。" + Environment.NewLine +
              "如果设置没有生效，请关闭 Edge 后再次运行此项目。" + Environment.NewLine + Environment.NewLine
            : "";

        var body =
            runningWarning +
            "将直接修改当前用户的 Edge 设置文件，不写入任何 Edge 策略注册表键，因此不会因为本操作产生 “Managed by your organization”。" + Environment.NewLine + Environment.NewLine +
            "目标设置：" + Environment.NewLine +
            "- 启动增强：关闭" + Environment.NewLine +
            "- 关闭 Microsoft Edge 后继续运行后台扩展和应用：关闭" + Environment.NewLine +
            "- 在可用时使用图形加速：开启" + Environment.NewLine +
            "- 增强视频：关闭" + Environment.NewLine + Environment.NewLine +
            "将修改的精确文件：" + Environment.NewLine +
            paths.LocalStatePath + Environment.NewLine +
            paths.DefaultPreferencesPath + Environment.NewLine + Environment.NewLine +
            "会先复制备份；不会删除 Cookie、登录状态、密码、历史记录或 User Data 文件夹。";
        if (!ConfirmRiskAction("应用 Edge 用户设置（无策略）", body, "应用这些用户设置"))
        {
            Log("User cancelled Edge user settings update.");
            return Task.CompletedTask;
        }

        if (runningEdgeCount > 0)
        {
            Log("User confirmed forced Edge settings write while msedge.exe is running.");
        }

        var backupDir = CreateFileBackupDirectory("EdgeUserSettings");
        BackupFile(paths.LocalStatePath, Path.Combine(backupDir, "Local State.backup"));
        BackupFile(paths.DefaultPreferencesPath, Path.Combine(backupDir, "Default-Preferences.backup"));

        var changes = new List<object>();
        changes.AddRange(ApplyJsonBooleanSettings(
            paths.LocalStatePath,
            [
                new EdgeBooleanSetting("startup_boost.enabled", false, "启动增强"),
                new EdgeBooleanSetting("background_mode.enabled", false, "关闭 Edge 后继续运行后台扩展和应用"),
                new EdgeBooleanSetting("hardware_acceleration_mode.enabled", true, "在可用时使用图形加速")
            ]));
        changes.AddRange(ApplyJsonBooleanSettings(
            paths.DefaultPreferencesPath,
            [
                new EdgeBooleanSetting("video_enhancement.enabled", false, "增强视频")
            ]));

        var state = new
        {
            AppVersion = typeof(Program).Assembly.GetName().Version?.ToString() ?? "0.2.0",
            Timestamp = DateTime.Now.ToString("o"),
            WindowsVersion = Environment.OSVersion.VersionString,
            ActionName = "Apply Edge user settings without policy",
            paths.LocalStatePath,
            paths.DefaultPreferencesPath,
            BackupDirectory = backupDir,
            Changes = changes,
            RestoreStatus = "Manual restore: close Edge, then copy the backup files back to their original paths.",
            Notes = "No Edge policy registry values were written. Cookies, login state, passwords, history, and profile databases were not touched."
        };
        File.WriteAllText(Path.Combine(backupDir, "edge-user-settings-state.json"), JsonSerializer.Serialize(state, IndentedJsonOptions), Encoding.UTF8);

        Log("Edge user settings applied without policy keys.");
        Log("Edge user settings backup folder: " + backupDir);
        restoreNotes.Add("Edge user settings: 已备份 Local State 和 Default\\Preferences；如需恢复，请关闭 Edge 后从备份文件夹手动复制回原路径。备份：" + backupDir);
        MessageBox.Show(
            "已应用 Edge 用户设置。" + Environment.NewLine + Environment.NewLine +
            "请重新打开 Edge 并检查系统设置页面。" + Environment.NewLine + Environment.NewLine +
            "本操作没有写入 Edge policy 注册表键，因此不会由本操作产生 Managed by your organization。",
            "Edge 用户设置已应用",
            MessageBoxButtons.OK,
            MessageBoxIcon.Information);
        return Task.CompletedTask;
    }

    private void CleanTempFiles()
    {
        if (!context.ValidateForTempCleanup(Log))
        {
            MessageBox.Show("启动参数中的用户路径或临时目录未通过安全校验，已拒绝清理。\n\n请查看日志中的具体原因。", "临时目录校验失败", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        var userTemp = Path.GetFullPath(context.UserTemp);
        var windowsTemp = Path.GetFullPath(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Temp"));
        var userPreview = FileTools.PreviewDirectory(userTemp, Log);
        var windowsPreview = FileTools.PreviewDirectory(windowsTemp, Log);
        var body = """
        即将清理以下精确路径。

        已删除的临时文件通常无法恢复；正在使用、拒绝访问或重解析点项目会被跳过。

        """.Replace("\n", Environment.NewLine) +
        userPreview.Summary + Environment.NewLine + Environment.NewLine +
        windowsPreview.Summary + Environment.NewLine + Environment.NewLine +
        "如果路径不正确，请取消。";

        if (!ConfirmRiskAction("确认清理临时文件", body, "清理这些路径"))
        {
            Log("User cancelled temp cleanup after exact path preview.");
            restoreNotes.Add("Temp files: 用户已取消清理，没有删除临时文件。");
            return;
        }

        Log("User confirmed temp cleanup paths.");
        Log("Cleaning user temp: " + userTemp);
        Log("Cleaning Windows temp: " + windowsTemp);
        var userDeleted = FileTools.CleanDirectory(userTemp, Log);
        var windowsDeleted = FileTools.CleanDirectory(windowsTemp, Log);
        Log("Deleted user temp items: " + userDeleted);
        Log("Deleted Windows temp items: " + windowsDeleted);
        restoreNotes.Add("Temp files: 临时文件删除后通常无法恢复；被占用、拒绝访问或重解析点项目已自动跳过。");
    }

    private async Task RemoveEdgeGameAssistAsync()
    {
        Log("Querying Edge Game Assist by exact Appx package name only.");
        Log("Allowed package name: " + EdgeGameAssistPackageName);
        Log("This action does not read, delete, or modify Edge profile data, Cookies, Preferences, login state, or User Data files.");

        var packages = await QueryEdgeGameAssistPackagesAsync();
        if (packages.Count == 0)
        {
            Log("No exact Microsoft.Edge.GameAssist Appx package was found. Nothing removed.");
            MessageBox.Show(
                "没有找到精确匹配的 Microsoft.Edge.GameAssist Appx 包。\n\n本工具没有执行任何移除操作，也没有修改 Edge 用户资料。\n\n如果你仍然看到 Game Assist，请在 Xbox Game Bar 或 Edge 官方设置中手动检查。",
                "未找到 Edge Game Assist",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
            restoreNotes.Add("Edge Game Assist: 未找到精确匹配包，没有执行移除。");
            return;
        }

        var invalidPackages = packages.Where(package => !IsAllowedEdgeGameAssistPackage(package)).ToList();
        if (invalidPackages.Count > 0)
        {
            Log("Package identity was uncertain. Refusing to remove anything.");
            foreach (var package in invalidPackages)
            {
                Log("Unrecognized package candidate: " + FormatPackageForLog(package));
            }

            MessageBox.Show(
                "检测到的包身份不在精确允许列表内，因此不会移除任何内容。\n\n请手动在 Xbox Game Bar 或 Edge 官方设置中检查 Game Assist。",
                "包身份不明确",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
            restoreNotes.Add("Edge Game Assist: 包身份不明确，未执行移除。");
            return;
        }

        var packageNames = packages
            .Select(package => package.PackageFullName)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        var preview = BuildEdgeGameAssistPreview(packages);
        var proceed = ConfirmRiskAction("确认移除 Edge Game Assist", preview, "移除列出的包");
        if (!proceed)
        {
            Log("User cancelled Edge Game Assist removal after exact package preview.");
            restoreNotes.Add("Edge Game Assist: 用户在精确包预览后取消，没有卸载相关组件。");
            return;
        }

        foreach (var packageFullName in packageNames)
        {
            Log("Removing exact Edge Game Assist package: " + packageFullName);
            await RunVisiblePowerShellAsync(
                "Remove-AppxPackage -Package " + PowerShellQuote(packageFullName) + " -AllUsers -ErrorAction Stop");
        }

        restoreNotes.Add("Edge Game Assist: 已按精确 PackageFullName 移除。若需恢复，请从 Microsoft Edge / Xbox Game Bar 官方入口重新安装。");
    }

    private async Task<List<AppxPackageInfo>> QueryEdgeGameAssistPackagesAsync()
    {
        var outputPath = Path.Combine(Path.GetTempPath(), "Windows11GamingOptimizer-EdgeGameAssist-" + Guid.NewGuid().ToString("N") + ".json");
        var command =
            "$packages = @(Get-AppxPackage -AllUsers -Name " + PowerShellQuote(EdgeGameAssistPackageName) + " -ErrorAction SilentlyContinue | " +
            "Select-Object Name,PackageFullName,PackageFamilyName,Publisher,Version,InstallLocation); " +
            "if ($packages.Count -eq 0) { '[]' | Out-File -LiteralPath " + PowerShellQuote(outputPath) + " -Encoding UTF8 } " +
            "else { $packages | ConvertTo-Json -Depth 4 | Out-File -LiteralPath " + PowerShellQuote(outputPath) + " -Encoding UTF8 }";

        try
        {
            await RunVisiblePowerShellAsync(command);
            if (!File.Exists(outputPath))
            {
                Log("Edge Game Assist query did not produce an output file.");
                return [];
            }

            var json = File.ReadAllText(outputPath, Encoding.UTF8).Trim();
            return ParseAppxPackageJson(json);
        }
        finally
        {
            TryDeleteFile(outputPath);
        }
    }

    private static List<AppxPackageInfo> ParseAppxPackageJson(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return [];
        }

        using var doc = JsonDocument.Parse(json);
        if (doc.RootElement.ValueKind == JsonValueKind.Array)
        {
            return JsonSerializer.Deserialize<List<AppxPackageInfo>>(json) ?? [];
        }

        if (doc.RootElement.ValueKind == JsonValueKind.Object)
        {
            var package = JsonSerializer.Deserialize<AppxPackageInfo>(json);
            return package == null ? [] : [package];
        }

        return [];
    }

    private async Task RunVisiblePowerShellAsync(string command)
    {
        await ProcessTools.RunVisibleAsync("powershell.exe", "-NoProfile -Command " + ProcessTools.QuoteArg(command), Log);
    }

    private static bool IsAllowedEdgeGameAssistPackage(AppxPackageInfo package)
    {
        return string.Equals(package.Name, EdgeGameAssistPackageName, StringComparison.OrdinalIgnoreCase) &&
               package.PackageFullName.StartsWith(EdgeGameAssistPackageName + "_", StringComparison.OrdinalIgnoreCase);
    }

    private static string BuildEdgeGameAssistPreview(IReadOnlyList<AppxPackageInfo> packages)
    {
        var sb = new StringBuilder();
        sb.AppendLine("将只移除下面列出的精确 Appx 包。");
        sb.AppendLine();
        sb.AppendLine("允许的包名称：");
        sb.AppendLine(EdgeGameAssistPackageName);
        sb.AppendLine();
        sb.AppendLine("即将移除的 PackageFullName：");
        foreach (var package in packages)
        {
            sb.AppendLine("- " + package.PackageFullName);
            sb.AppendLine("  Name: " + package.Name);
            sb.AppendLine("  Family: " + package.PackageFamilyName);
            sb.AppendLine("  Version: " + package.Version);
            sb.AppendLine("  Publisher: " + package.Publisher);
            if (!string.IsNullOrWhiteSpace(package.InstallLocation))
            {
                sb.AppendLine("  InstallLocation: " + package.InstallLocation);
            }
        }

        sb.AppendLine();
        sb.AppendLine("本操作不会删除或修改 Edge 用户资料、Cookies、Preferences、登录状态或 User Data 文件夹。");
        sb.AppendLine("如果你不确定，请取消。");
        return sb.ToString();
    }

    private static string FormatPackageForLog(AppxPackageInfo package)
    {
        return package.Name + " | " + package.PackageFullName + " | " + package.PackageFamilyName;
    }

    private static string PowerShellQuote(string value)
    {
        return "'" + value.Replace("'", "''") + "'";
    }

    private static void TryDeleteFile(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch
        {
            // Temp query files are best-effort cleanup only.
        }
    }

    private async Task OpenGraphicsSettingsGuidance()
    {
        ProcessTools.OpenUri("ms-settings:display-advancedgraphics-default", Log);
        await WaitForUserAsync("Windows 图形默认设置");
        restoreNotes.Add("Graphics settings: 图形设置由用户在 Windows 设置中手动调整；本工具只打开设置页面。");
    }

    private async Task OpenStartupAppsGuidance()
    {
        ProcessTools.OpenUri("ms-settings:startupapps", Log);
        await WaitForUserAsync("Windows 启动应用设置");
        restoreNotes.Add("Startup apps: 启动应用由用户在 Windows 设置中手动调整；本工具只打开设置页面。");
    }

    private async Task DownloadAndLaunchAutorunsAsync()
    {
        var sourceUri = new Uri("https://download.sysinternals.com/files/Autoruns.zip");
        if (sourceUri.Scheme != Uri.UriSchemeHttps)
        {
            throw new InvalidOperationException("Autoruns download source must use HTTPS.");
        }

        var autorunsDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Windows11GamingOptimizer", "tools", "Autoruns");
        var zipPath = Path.Combine(autorunsDir, "Autoruns.zip");
        Directory.CreateDirectory(autorunsDir);

        using var client = new HttpClient();
        client.Timeout = TimeSpan.FromMinutes(3);
        Log("Downloading Autoruns from HTTPS source: " + sourceUri);
        var data = await client.GetByteArrayAsync(sourceUri);
        await File.WriteAllBytesAsync(zipPath, data);
        ZipFile.ExtractToDirectory(zipPath, autorunsDir, true);

        var autorunsExe = Path.Combine(autorunsDir, "Autoruns64.exe");
        if (!File.Exists(autorunsExe))
        {
            throw new FileNotFoundException("Autoruns64.exe was not found after extraction.", autorunsExe);
        }

        var verification = SignatureTools.VerifyMicrosoftSignedFile(autorunsExe);
        Log("Autoruns signature verification: " + verification.Details);
        Log("Autoruns publisher: " + verification.Publisher);
        Log("Autoruns certificate thumbprint: " + verification.Thumbprint);
        if (!verification.IsTrusted)
        {
            MessageBox.Show("Autoruns 签名验证失败，程序不会启动该文件。\n\n" + verification.Details, "Autoruns 验证失败", MessageBoxButtons.OK, MessageBoxIcon.Error);
            throw new InvalidOperationException("Autoruns signature verification failed: " + verification.Details);
        }

        if (!ConfirmRiskAction("启动已验证的 Autoruns", "Autoruns 已下载到受控目录并通过 Microsoft/Sysinternals 签名验证。\n\n路径：\n" + autorunsExe + "\n\n发布者：\n" + verification.Publisher + "\n\n是否启动？", "启动 Autoruns"))
        {
            Log("User cancelled Autoruns launch after verification.");
            return;
        }

        Process.Start(new ProcessStartInfo
        {
            FileName = autorunsExe,
            WorkingDirectory = autorunsDir,
            UseShellExecute = true
        });
        await WaitForUserAsync("Microsoft Sysinternals Autoruns");
        restoreNotes.Add("Autoruns: 如需移除工具文件，删除 " + autorunsDir + "。");
    }

    private async Task InstallAfterburnerAsync()
    {
        var winget = ProcessTools.FindWinget(context.UserProfile, Log);
        if (string.IsNullOrWhiteSpace(winget))
        {
            Log("winget not found. Opening official MSI Afterburner page only.");
            ProcessTools.OpenUri(AfterburnerDownloadUrl, Log);
            await WaitForUserAsync("MSI Afterburner 官方页面");
            restoreNotes.Add("MSI Afterburner: 本工具没有静默安装或自动运行下载的安装器。若用户手动安装，可在 设置 > 应用 > 已安装的应用 中卸载。");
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
            ProcessTools.OpenUri(AfterburnerDownloadUrl, Log);
            await WaitForUserAsync("MSI Afterburner 官方页面");
        }
    }

    private async Task DisableVbs()
    {
        await ProcessTools.TryCreateRestorePointAsync("Windows11GamingOptimizer disable VBS", Log);
        var session = backupService.CreateSession("Disable VBS / memory integrity");
        backupService.SetRegistryValue(
            session,
            RegistryHive.LocalMachine,
            @"SYSTEM\CurrentControlSet\Control\DeviceGuard",
            "EnableVirtualizationBasedSecurity",
            0,
            RegistryValueKind.DWord,
            "Disable Virtualization Based Security.");
        backupService.SetRegistryValue(
            session,
            RegistryHive.LocalMachine,
            @"SYSTEM\CurrentControlSet\Control\DeviceGuard\Scenarios\HypervisorEnforcedCodeIntegrity",
            "Enabled",
            0,
            RegistryValueKind.DWord,
            "Disable Hypervisor Enforced Code Integrity / memory integrity.");

        Log("VBS / 内存完整性手动检查路径：Windows 安全中心 > 设备安全性 > 内核隔离 > 内存完整性。");
        Log("如果 Windows 仍显示已开启，请重启后再检查；如果要恢复安全防护，请在该页面重新开启内存完整性。");
        ProcessTools.OpenUri("windowsdefender://", Log);
        await WaitForUserAsync("Windows 安全中心");
        restoreNotes.Add(@"VBS / memory integrity: 可用“恢复之前设置”还原注册表值；也可在 Windows 安全中心 > 设备安全性 > 内核隔离 重新开启内存完整性。");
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
        var modeText = pauseForm.UsePolicyMode ? "Advanced / Policy mode" : "Normal mode";

        if (pauseForm.UsePolicyMode)
        {
            var policyPreview = """
            你选择了 Advanced / Policy mode。

            该模式会写入 HKLM\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate，可能导致 Windows Update 显示 “Managed by your organization”。

            将写入：
            - PauseQualityUpdates = 1
            - PauseFeatureUpdates = 1
            - PauseQualityUpdatesStartTime = {0}
            - PauseFeatureUpdatesStartTime = {0}

            选择天数：{1}
            本地结束日期：{2}

            可通过“清除 Windows Update 暂停/策略设置”撤销。
            """;
            if (!ConfirmRiskAction("确认 Windows Update Policy mode", string.Format(policyPreview, startPolicyDate, pauseForm.PauseDays, endLocal.ToString("yyyy-MM-dd")), "写入 Policy mode"))
            {
                Log("User cancelled Windows Update policy mode.");
                return;
            }
        }

        await ProcessTools.TryCreateRestorePointAsync("Windows11GamingOptimizer pause Windows Update", Log);
        var session = backupService.CreateSession("Pause Windows Update - " + modeText);

        SetWindowsUpdateValue(session, @"SOFTWARE\Microsoft\WindowsUpdate\UX\Settings", "PauseFeatureUpdatesStartTime", startIso, RegistryValueKind.String);
        SetWindowsUpdateValue(session, @"SOFTWARE\Microsoft\WindowsUpdate\UX\Settings", "PauseFeatureUpdatesEndTime", endIso, RegistryValueKind.String);
        SetWindowsUpdateValue(session, @"SOFTWARE\Microsoft\WindowsUpdate\UX\Settings", "PauseQualityUpdatesStartTime", startIso, RegistryValueKind.String);
        SetWindowsUpdateValue(session, @"SOFTWARE\Microsoft\WindowsUpdate\UX\Settings", "PauseQualityUpdatesEndTime", endIso, RegistryValueKind.String);
        SetWindowsUpdateValue(session, @"SOFTWARE\Microsoft\WindowsUpdate\UX\Settings", "PauseUpdatesStartTime", startIso, RegistryValueKind.String);
        SetWindowsUpdateValue(session, @"SOFTWARE\Microsoft\WindowsUpdate\UX\Settings", "PauseUpdatesExpiryTime", endIso, RegistryValueKind.String);
        SetWindowsUpdateValue(session, @"SOFTWARE\Microsoft\WindowsUpdate\UpdatePolicy\Settings", "PausedFeatureStatus", 1, RegistryValueKind.DWord);
        SetWindowsUpdateValue(session, @"SOFTWARE\Microsoft\WindowsUpdate\UpdatePolicy\Settings", "PausedQualityStatus", 1, RegistryValueKind.DWord);
        SetWindowsUpdateValue(session, @"SOFTWARE\Microsoft\WindowsUpdate\UpdatePolicy\Settings", "PausedFeatureDate", updatePolicyDate, RegistryValueKind.String);
        SetWindowsUpdateValue(session, @"SOFTWARE\Microsoft\WindowsUpdate\UpdatePolicy\Settings", "PausedQualityDate", updatePolicyDate, RegistryValueKind.String);

        if (pauseForm.UsePolicyMode)
        {
            SetWindowsUpdateValue(session, @"SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate", "PauseQualityUpdates", 1, RegistryValueKind.DWord);
            SetWindowsUpdateValue(session, @"SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate", "PauseFeatureUpdates", 1, RegistryValueKind.DWord);
            SetWindowsUpdateValue(session, @"SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate", "PauseQualityUpdatesStartTime", startPolicyDate, RegistryValueKind.String);
            SetWindowsUpdateValue(session, @"SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate", "PauseFeatureUpdatesStartTime", startPolicyDate, RegistryValueKind.String);
        }

        var confirmedExpiry = ReadRegistryString(RegistryHive.LocalMachine, @"SOFTWARE\Microsoft\WindowsUpdate\UX\Settings", "PauseUpdatesExpiryTime");

        Log("Windows Update 已按用户选择写入暂停设置。");
        Log("选择天数: " + pauseForm.PauseDays + " 天");
        Log("目前已暂停到: " + endLocal.ToString("yyyy-MM-dd"));
        Log("模式: " + modeText);
        Log("Windows read-back PauseUpdatesExpiryTime: " + (confirmedExpiry ?? "<missing>"));
        Log("提示：Windows 设置页可能按系统版本和策略限制实际可选范围，最终状态以 Windows Update 页面显示为准。");

        using var resultForm = new PauseResultForm(endLocal, pauseForm.PauseDays);
        resultForm.ShowDialog(this);

        var policyValuesPresent = GetWindowsUpdatePolicyPauseValues();
        var resultMessage =
            "选择天数: " + pauseForm.PauseDays + Environment.NewLine +
            "本地结束日期: " + endLocal.ToString("yyyy-MM-dd") + Environment.NewLine +
            "模式: " + modeText + Environment.NewLine +
            "Windows read-back PauseUpdatesExpiryTime: " + (confirmedExpiry ?? "<missing>") + Environment.NewLine +
            "Policy pause values present: " + (policyValuesPresent.Count == 0 ? "No" : string.Join(", ", policyValuesPresent));
        MessageBox.Show(resultMessage, "Windows Update 暂停结果", MessageBoxButtons.OK, policyValuesPresent.Count == 0 ? MessageBoxIcon.Information : MessageBoxIcon.Warning);

        ProcessTools.OpenUri("ms-settings:windowsupdate", Log);
        await WaitForUserAsync("Windows Update 设置");
        restoreNotes.Add(@"Windows Update: 可用“恢复之前设置”或“清除 Windows Update 暂停/策略设置”撤销本工具写入的暂停值。");
    }

    private void ClearWindowsUpdatePauseSettings()
    {
        var session = backupService.CreateSession("Clear Windows Update pause and policy settings");
        var values = new Dictionary<string, string[]>
        {
            [@"SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate"] =
            [
                "PauseQualityUpdates",
                "PauseFeatureUpdates",
                "PauseQualityUpdatesStartTime",
                "PauseFeatureUpdatesStartTime"
            ],
            [@"SOFTWARE\Microsoft\WindowsUpdate\UX\Settings"] =
            [
                "PauseFeatureUpdatesStartTime",
                "PauseFeatureUpdatesEndTime",
                "PauseQualityUpdatesStartTime",
                "PauseQualityUpdatesEndTime",
                "PauseUpdatesStartTime",
                "PauseUpdatesExpiryTime"
            ],
            [@"SOFTWARE\Microsoft\WindowsUpdate\UpdatePolicy\Settings"] =
            [
                "PausedFeatureStatus",
                "PausedQualityStatus",
                "PausedFeatureDate",
                "PausedQualityDate"
            ]
        };

        foreach (var pair in values)
        {
            foreach (var valueName in pair.Value)
            {
                backupService.DeleteRegistryValue(
                    session,
                    RegistryHive.LocalMachine,
                    pair.Key,
                    valueName,
                    "Clear Windows Update pause/policy value created or managed by this tool.");
            }
        }

        Log("Windows Update pause/policy values were cleared.");
        ProcessTools.OpenUri("ms-settings:windowsupdate", Log);
        restoreNotes.Add("Windows Update clear: 已清理暂停/策略值；可通过“恢复之前设置”还原清理前状态。");
    }

    private void SetWindowsUpdateValue(BackupSessionState session, string subKey, string valueName, object value, RegistryValueKind kind)
    {
        backupService.SetRegistryValue(
            session,
            RegistryHive.LocalMachine,
            subKey,
            valueName,
            value,
            kind,
            "Windows Update pause value.");
    }

    private static string? ReadRegistryString(RegistryHive hive, string subKey, string valueName)
    {
        using var baseKey = RegistryKey.OpenBaseKey(hive, RegistryView.Default);
        using var key = baseKey.OpenSubKey(subKey);
        return key?.GetValue(valueName)?.ToString();
    }

    private static List<string> GetWindowsUpdatePolicyPauseValues()
    {
        using var key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate");
        return key?.GetValueNames().Where(name => name.Contains("Pause", StringComparison.OrdinalIgnoreCase)).ToList() ?? [];
    }

    private EdgeSettingsPaths GetEdgeSettingsPaths()
    {
        var edgeRoot = Path.GetFullPath(Path.Combine(context.UserProfile, "AppData", "Local", "Microsoft", "Edge", "User Data"));
        var localStatePath = Path.GetFullPath(Path.Combine(edgeRoot, "Local State"));
        var defaultPreferencesPath = Path.GetFullPath(Path.Combine(edgeRoot, "Default", "Preferences"));
        EnsurePathUnder(localStatePath, edgeRoot, "Edge Local State");
        EnsurePathUnder(defaultPreferencesPath, edgeRoot, "Edge Default Preferences");
        return new EdgeSettingsPaths(localStatePath, defaultPreferencesPath);
    }

    private string GetEdgeUserSettingsStatus()
    {
        var runningEdgeCount = CountRunningProcesses("msedge");
        if (runningEdgeCount > 0)
        {
            return "Edge 正在运行；可确认后强制写入";
        }

        try
        {
            var paths = GetEdgeSettingsPaths();
            if (!File.Exists(paths.LocalStatePath) || !File.Exists(paths.DefaultPreferencesPath))
            {
                return "未找到 Edge 用户设置文件";
            }

            var startupBoost = ReadJsonBoolean(paths.LocalStatePath, "startup_boost.enabled");
            var backgroundMode = ReadJsonBoolean(paths.LocalStatePath, "background_mode.enabled");
            var hardwareAcceleration = ReadJsonBoolean(paths.LocalStatePath, "hardware_acceleration_mode.enabled");
            var videoEnhancement = ReadJsonBoolean(paths.DefaultPreferencesPath, "video_enhancement.enabled");

            return "启动增强=" + FormatEdgeBool(startupBoost) +
                   ", 后台=" + FormatEdgeBool(backgroundMode) +
                   ", 图形加速=" + FormatEdgeBool(hardwareAcceleration) +
                   ", 增强视频=" + FormatEdgeBool(videoEnhancement);
        }
        catch (Exception ex)
        {
            Log("Could not read Edge user settings status: " + ex.Message);
            return "无法读取 Edge 用户设置";
        }
    }

    private static List<object> ApplyJsonBooleanSettings(string path, IReadOnlyList<EdgeBooleanSetting> settings)
    {
        var root = ReadJsonObject(path);
        var changes = new List<object>();
        foreach (var setting in settings)
        {
            var original = SetJsonBoolean(root, setting.JsonPath, setting.Value);
            changes.Add(new
            {
                File = path,
                setting.JsonPath,
                setting.DisplayName,
                OriginalValue = original,
                NewValue = setting.Value
            });
        }

        WriteAllTextShared(path, root.ToJsonString(CompactJsonOptions));
        return changes;
    }

    private static bool? ReadJsonBoolean(string path, string jsonPath)
    {
        var root = ReadJsonObject(path);
        var node = TryGetJsonNode(root, jsonPath);
        if (node == null)
        {
            return null;
        }

        return node.GetValueKind() == JsonValueKind.True || node.GetValueKind() == JsonValueKind.False
            ? node.GetValue<bool>()
            : null;
    }

    private static JsonObject ReadJsonObject(string path)
    {
        Exception? lastError = null;
        for (var attempt = 1; attempt <= 5; attempt++)
        {
            try
            {
                var text = ReadAllTextShared(path);
                return JsonNode.Parse(text, documentOptions: new JsonDocumentOptions { AllowTrailingCommas = true }) as JsonObject
                    ?? throw new InvalidOperationException("JSON root is not an object: " + path);
            }
            catch (Exception ex) when (ex is IOException || ex is JsonException || ex is UnauthorizedAccessException)
            {
                lastError = ex;
                Thread.Sleep(200);
            }
        }

        throw new InvalidOperationException("Could not read stable JSON from: " + path, lastError);
    }

    private static string SetJsonBoolean(JsonObject root, string jsonPath, bool value)
    {
        var parts = jsonPath.Split('.', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0)
        {
            throw new InvalidOperationException("JSON path is empty.");
        }

        var current = root;
        foreach (var part in parts.Take(parts.Length - 1))
        {
            if (current.TryGetPropertyValue(part, out var child) && child is JsonObject childObject)
            {
                current = childObject;
                continue;
            }

            childObject = [];
            current[part] = childObject;
            current = childObject;
        }

        var leaf = parts[^1];
        var original = current.TryGetPropertyValue(leaf, out var originalNode)
            ? originalNode?.ToJsonString(CompactJsonOptions) ?? "null"
            : "<missing>";
        current[leaf] = value;
        return original;
    }

    private static JsonNode? TryGetJsonNode(JsonObject root, string jsonPath)
    {
        JsonNode? current = root;
        foreach (var part in jsonPath.Split('.', StringSplitOptions.RemoveEmptyEntries))
        {
            if (current is not JsonObject currentObject || !currentObject.TryGetPropertyValue(part, out current))
            {
                return null;
            }
        }

        return current;
    }

    private string CreateFileBackupDirectory(string suffix)
    {
        Directory.CreateDirectory(context.BackupRoot);
        var timestamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
        var dir = Path.Combine(context.BackupRoot, timestamp + "-" + suffix);
        var counter = 1;
        while (Directory.Exists(dir))
        {
            dir = Path.Combine(context.BackupRoot, timestamp + "-" + suffix + "-" + counter);
            counter++;
        }

        Directory.CreateDirectory(dir);
        Log("Created file backup directory: " + dir);
        return dir;
    }

    private void BackupFile(string sourcePath, string backupPath)
    {
        CopyFileShared(sourcePath, backupPath);
        Log("Backed up file: " + sourcePath + " -> " + backupPath);
    }

    private static string ReadAllTextShared(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
        return reader.ReadToEnd();
    }

    private static void WriteAllTextShared(string path, string contents)
    {
        var bytes = Encoding.UTF8.GetBytes(contents);
        using var stream = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete);
        stream.Write(bytes, 0, bytes.Length);
        stream.Flush(true);
    }

    private static void CopyFileShared(string sourcePath, string backupPath)
    {
        using var source = new FileStream(sourcePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var destination = new FileStream(backupPath, FileMode.Create, FileAccess.Write, FileShare.None);
        source.CopyTo(destination);
        destination.Flush(true);
    }

    private static int CountRunningProcesses(string processName)
    {
        var processes = Process.GetProcessesByName(processName);
        try
        {
            return processes.Count(process => !process.HasExited);
        }
        finally
        {
            foreach (var process in processes)
            {
                process.Dispose();
            }
        }
    }

    private static void EnsurePathUnder(string path, string parent, string label)
    {
        var normalizedPath = Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
        var normalizedParent = Path.GetFullPath(parent).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
        if (!normalizedPath.StartsWith(normalizedParent, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(label + " path is outside the expected Edge User Data directory: " + path);
        }
    }

    private static string FormatEdgeBool(bool? value)
    {
        return value switch
        {
            true => "开",
            false => "关",
            null => "未设置"
        };
    }

    private sealed record EdgeSettingsPaths(string LocalStatePath, string DefaultPreferencesPath);

    private sealed record EdgeBooleanSetting(string JsonPath, bool Value, string DisplayName);
}
