using Microsoft.Win32;
using System.Text;

namespace Windows11GamingOptimizer;

internal sealed partial class OptimizerForm : Form
{
    private const int SelectColumnIndex = 0;
    private const int StatusColumnIndex = 3;
    private const string AfterburnerDownloadUrl = "https://www.msi.com/Landing/afterburner/graphics-cards";

    private readonly LaunchContext context;
    private readonly SplitContainer contentSplit;
    private readonly DataGridView taskGrid;
    private readonly TextBox output;
    private readonly ProgressBar progress;
    private readonly Button runSelectedButton;
    private readonly Button runConservativeButton;
    private readonly Button restoreButton;
    private readonly Button openLogsButton;
    private readonly Button openBackupsButton;
    private readonly Button continueButton;
    private readonly Button closeButton;
    private readonly List<OptimizationTaskInfo> tasks;
    private readonly List<TaskResult> results = [];
    private readonly List<string> restoreNotes = [];
    private readonly BackupService backupService;
    private readonly string logPath;
    private bool running;
    private TaskCompletionSource? continueSignal;

    public OptimizerForm(LaunchContext context)
    {
        this.context = context;
        Directory.CreateDirectory(context.LogRoot);
        Directory.CreateDirectory(context.BackupRoot);
        logPath = Path.Combine(context.LogRoot, "optimizer-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".log");
        backupService = new BackupService(context.BackupRoot, Log);
        tasks = BuildTasks();

        Text = "Windows 11 Gaming Optimizer - 控制面板";
        StartPosition = FormStartPosition.CenterScreen;
        Width = 1180;
        Height = 760;

        var title = new Label
        {
            Text = "Windows 11 Gaming Optimizer 控制面板",
            Dock = DockStyle.Top,
            Height = 44,
            Font = new Font(Font.FontFamily, 14, FontStyle.Bold),
            Padding = new Padding(16, 0, 16, 0),
            TextAlign = ContentAlignment.MiddleLeft
        };

        var note = new Label
        {
            Text = "不会自动运行。请逐项勾选后手动执行；高风险、破坏性或降低安全性的项目每次都会再次确认。",
            Dock = DockStyle.Top,
            Height = 30,
            Padding = new Padding(16, 0, 16, 0),
            TextAlign = ContentAlignment.MiddleLeft
        };

        contentSplit = new SplitContainer
        {
            Dock = DockStyle.Fill,
            Orientation = Orientation.Horizontal,
            SplitterWidth = 7,
            Panel1MinSize = 160,
            Panel2MinSize = 80,
            SplitterDistance = 390
        };

        taskGrid = new DataGridView
        {
            Dock = DockStyle.Fill,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            AllowUserToResizeRows = false,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            BackgroundColor = SystemColors.Window,
            BorderStyle = BorderStyle.FixedSingle,
            RowHeadersVisible = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            MultiSelect = false
        };
        ConfigureTaskGrid();

        progress = new ProgressBar
        {
            Dock = DockStyle.Top,
            Height = 18,
            Minimum = 0,
            Maximum = 1
        };

        output = new TextBox
        {
            Dock = DockStyle.Fill,
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Vertical,
            Font = new Font("Consolas", 10),
            BorderStyle = BorderStyle.FixedSingle
        };

        contentSplit.Panel1.Controls.Add(taskGrid);
        contentSplit.Panel2.Controls.Add(output);
        contentSplit.Panel2.Controls.Add(progress);

        var buttonPanel = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            Height = 96,
            FlowDirection = FlowDirection.LeftToRight,
            Padding = new Padding(12),
            WrapContents = true
        };

        runSelectedButton = new Button { Text = "运行已勾选项目", Width = 140, Height = 34 };
        runSelectedButton.Click += async (_, _) => await RunCheckedTasksAsync(conservativeOnly: false);

        runConservativeButton = new Button { Text = "运行已勾选保守项目", Width = 160, Height = 34 };
        runConservativeButton.Click += async (_, _) => await RunCheckedTasksAsync(conservativeOnly: true);

        restoreButton = new Button { Text = "恢复之前设置", Width = 130, Height = 34 };
        restoreButton.Click += (_, _) => RestorePreviousSettings();

        openLogsButton = new Button { Text = "打开日志文件夹", Width = 130, Height = 34 };
        openLogsButton.Click += (_, _) => OpenFolder(context.LogRoot, "日志文件夹");

        openBackupsButton = new Button { Text = "打开备份文件夹", Width = 130, Height = 34 };
        openBackupsButton.Click += (_, _) => OpenFolder(context.BackupRoot, "备份文件夹");

        continueButton = new Button
        {
            Text = "继续",
            Width = 100,
            Height = 34,
            Enabled = false
        };
        continueButton.Click += (_, _) => continueSignal?.TrySetResult();

        closeButton = new Button { Text = "关闭", Width = 100, Height = 34 };
        closeButton.Click += (_, _) => Close();

        buttonPanel.Controls.Add(runSelectedButton);
        buttonPanel.Controls.Add(runConservativeButton);
        buttonPanel.Controls.Add(restoreButton);
        buttonPanel.Controls.Add(openLogsButton);
        buttonPanel.Controls.Add(openBackupsButton);
        buttonPanel.Controls.Add(continueButton);
        buttonPanel.Controls.Add(closeButton);

        Controls.Add(contentSplit);
        Controls.Add(note);
        Controls.Add(title);
        Controls.Add(buttonPanel);

        Shown += (_, _) =>
        {
            Log("Log path: " + logPath);
            Log("Backup folder: " + context.BackupRoot);
            Log("Original user SID: " + context.UserSid);
            Log("Original user profile: " + context.UserProfile);
            foreach (var error in context.ValidationErrors)
            {
                Log("Launch context validation error: " + error);
            }
            Log("Dashboard loaded. No optimization task has been run automatically.");
            Log("");
        };
    }

    private List<OptimizationTaskInfo> BuildTasks()
    {
        return
        [
            new(
                "game-mode",
                "启用 Windows 游戏模式",
                nameof(EnableGameMode),
                OptimizationRiskLevel.Low,
                "让 Windows 优先识别游戏负载。",
                RollbackAvailability.Reversible,
                selectedByDefault: true,
                conservative: true,
                requiresConfirmation: false,
                GetGameModeStatus,
                EnableGameMode),
            new(
                "power-plan",
                "启用 High Performance / Ultimate Performance 电源计划",
                nameof(EnablePowerPlanAsync),
                OptimizationRiskLevel.Low,
                "减少省电策略对游戏性能的影响。",
                RollbackAvailability.Reversible,
                selectedByDefault: true,
                conservative: true,
                requiresConfirmation: false,
                () => "运行时检测并记录当前电源计划",
                EnablePowerPlanAsync),
            new(
                "graphics-settings",
                "打开图形设置指导",
                nameof(OpenGraphicsSettingsGuidance),
                OptimizationRiskLevel.Manual,
                "让用户手动选择每个游戏的 GPU 偏好。",
                RollbackAvailability.NotApplicable,
                selectedByDefault: true,
                conservative: true,
                requiresConfirmation: false,
                () => "手动设置项",
                OpenGraphicsSettingsGuidance),
            new(
                "startup-apps",
                "打开启动应用指导",
                nameof(OpenStartupAppsGuidance),
                OptimizationRiskLevel.Manual,
                "让用户手动关闭不需要的开机启动项。",
                RollbackAvailability.NotApplicable,
                selectedByDefault: true,
                conservative: true,
                requiresConfirmation: false,
                () => "手动设置项",
                OpenStartupAppsGuidance),
            new(
                "edge-user-settings",
                "应用 Edge 用户设置（无策略）",
                nameof(ApplyEdgeUserSettingsNoPolicyAsync),
                OptimizationRiskLevel.Medium,
                "按用户设置文件关闭启动增强/后台运行，开启图形加速，关闭增强视频；不会写入 Edge policy。",
                RollbackAvailability.PartiallyReversible,
                selectedByDefault: false,
                conservative: false,
                requiresConfirmation: true,
                GetEdgeUserSettingsStatus,
                ApplyEdgeUserSettingsNoPolicyAsync),
            new(
                "edge-settings",
                "打开 Edge 系统设置",
                nameof(OpenEdgeSystemSettingsGuidance),
                OptimizationRiskLevel.Manual,
                "打开 Edge 到 edge://settings/system/manageSystem，让用户自己调整后台运行等选项。",
                RollbackAvailability.NotApplicable,
                selectedByDefault: false,
                conservative: false,
                requiresConfirmation: false,
                () => "手动设置项；不会写入注册表，不会修改 Edge 用户资料",
                OpenEdgeSystemSettingsGuidance),
            new(
                "edge-policy-cleanup",
                "清理 Edge 管理策略提示",
                nameof(ClearEdgePolicyValuesAsync),
                OptimizationRiskLevel.Medium,
                "删除本工具旧版本写入的 Edge 性能策略值，修复 Managed by your organization 提示。",
                RollbackAvailability.Reversible,
                selectedByDefault: false,
                conservative: false,
                requiresConfirmation: true,
                GetEdgePolicyStatus,
                ClearEdgePolicyValuesAsync),
            new(
                "clean-temp",
                "清理临时文件",
                nameof(CleanTempFiles),
                OptimizationRiskLevel.High,
                "释放临时目录空间。",
                RollbackAvailability.ManualOnly,
                selectedByDefault: false,
                conservative: false,
                requiresConfirmation: true,
                () => "运行前会校验路径并显示预览计数",
                () =>
                {
                    CleanTempFiles();
                    return Task.CompletedTask;
                }),
            new(
                "edge-game-assist",
                "移除 Edge Game Assist",
                nameof(RemoveEdgeGameAssistAsync),
                OptimizationRiskLevel.High,
                "移除可能不需要的游戏辅助组件。",
                RollbackAvailability.ManualOnly,
                selectedByDefault: false,
                conservative: false,
                requiresConfirmation: true,
                () => "运行时仅按 Microsoft.Edge.GameAssist 精确名称查询并预览",
                RemoveEdgeGameAssistAsync),
            new(
                "autoruns",
                "下载并启动 Autoruns",
                nameof(DownloadAndLaunchAutorunsAsync),
                OptimizationRiskLevel.High,
                "帮助用户手动检查启动项和后台组件。",
                RollbackAvailability.NotApplicable,
                selectedByDefault: false,
                conservative: false,
                requiresConfirmation: true,
                () => "下载到 ProgramData，启动前验证 Microsoft/Sysinternals 签名",
                DownloadAndLaunchAutorunsAsync),
            new(
                "afterburner",
                "安装或打开 MSI Afterburner",
                nameof(InstallAfterburnerAsync),
                OptimizationRiskLevel.High,
                "提供显卡监控和调校入口。",
                RollbackAvailability.ManualOnly,
                selectedByDefault: false,
                conservative: false,
                requiresConfirmation: true,
                () => "优先 winget 交互安装；否则只打开 MSI 官方页面",
                InstallAfterburnerAsync),
            new(
                "disable-vbs",
                "关闭 VBS / 内存完整性",
                nameof(DisableVbs),
                OptimizationRiskLevel.SecurityReducing,
                "可能降低虚拟化安全功能对性能的影响。",
                RollbackAvailability.PartiallyReversible,
                selectedByDefault: false,
                conservative: false,
                requiresConfirmation: true,
                GetVbsStatus,
                DisableVbs),
            new(
                "pause-windows-update",
                "暂停 Windows Update",
                nameof(PauseWindowsUpdate),
                OptimizationRiskLevel.High,
                "避免游戏期间被更新打断。",
                RollbackAvailability.PartiallyReversible,
                selectedByDefault: false,
                conservative: false,
                requiresConfirmation: true,
                GetWindowsUpdatePauseStatus,
                PauseWindowsUpdate),
            new(
                "clear-windows-update",
                "清除 Windows Update 暂停/策略设置",
                nameof(ClearWindowsUpdatePauseSettings),
                OptimizationRiskLevel.Medium,
                "删除本工具创建的 Windows Update 暂停值和策略值，解除混乱的 managed 状态。",
                RollbackAvailability.Reversible,
                selectedByDefault: false,
                conservative: false,
                requiresConfirmation: true,
                GetWindowsUpdatePauseStatus,
                () =>
                {
                    ClearWindowsUpdatePauseSettings();
                    return Task.CompletedTask;
                })
        ];
    }

    private void ConfigureTaskGrid()
    {
        taskGrid.Columns.Add(new DataGridViewCheckBoxColumn
        {
            HeaderText = "选择",
            FillWeight = 42,
            ReadOnly = false
        });
        taskGrid.Columns.Add(new DataGridViewTextBoxColumn
        {
            HeaderText = "功能",
            FillWeight = 150,
            ReadOnly = true
        });
        taskGrid.Columns.Add(new DataGridViewTextBoxColumn
        {
            HeaderText = "函数",
            FillWeight = 115,
            ReadOnly = true
        });
        taskGrid.Columns.Add(new DataGridViewTextBoxColumn
        {
            HeaderText = "当前状态",
            FillWeight = 150,
            ReadOnly = true
        });
        taskGrid.Columns.Add(new DataGridViewTextBoxColumn
        {
            HeaderText = "风险",
            FillWeight = 105,
            ReadOnly = true
        });
        taskGrid.Columns.Add(new DataGridViewTextBoxColumn
        {
            HeaderText = "预期收益",
            FillWeight = 175,
            ReadOnly = true
        });
        taskGrid.Columns.Add(new DataGridViewTextBoxColumn
        {
            HeaderText = "回滚",
            FillWeight = 130,
            ReadOnly = true
        });

        taskGrid.CurrentCellDirtyStateChanged += (_, _) =>
        {
            if (taskGrid.IsCurrentCellDirty)
            {
                taskGrid.CommitEdit(DataGridViewDataErrorContexts.Commit);
            }
        };

        foreach (var task in tasks)
        {
            var rowIndex = taskGrid.Rows.Add(
                task.SelectedByDefault,
                task.Name,
                task.FunctionName,
                SafeGetStatus(task),
                task.RiskLabel,
                task.ExpectedBenefit,
                task.RollbackLabel);
            var row = taskGrid.Rows[rowIndex];
            row.Tag = task;
            if (task.RiskLevel is OptimizationRiskLevel.High or OptimizationRiskLevel.SecurityReducing)
            {
                row.DefaultCellStyle.BackColor = Color.FromArgb(255, 248, 232);
            }
        }
    }

    private async Task RunCheckedTasksAsync(bool conservativeOnly)
    {
        if (running)
        {
            return;
        }

        if (!context.IsValid)
        {
            var errors = string.Join(Environment.NewLine, context.ValidationErrors);
            Log("Refusing to run tasks because launch context validation failed: " + errors);
            MessageBox.Show("启动参数未通过安全校验，已拒绝执行任何任务。\n\n" + errors, "启动参数校验失败", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        var selectedTasks = GetCheckedTasks(conservativeOnly);
        if (selectedTasks.Count == 0)
        {
            var message = conservativeOnly ? "没有已勾选的保守项目。" : "请先勾选至少一个项目。";
            MessageBox.Show(message, "没有可运行项目", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        running = true;
        SetRunningState(true);
        progress.Maximum = selectedTasks.Count;
        progress.Value = 0;

        Log("Starting selected task batch. Conservative only: " + conservativeOnly);
        Log("Task count: " + selectedTasks.Count);
        Log("");

        foreach (var task in selectedTasks)
        {
            await RunTaskAsync(task);
            progress.Value = Math.Min(progress.Value + 1, progress.Maximum);
        }

        ShowSummary();
        running = false;
        SetRunningState(false);
    }

    private List<OptimizationTaskInfo> GetCheckedTasks(bool conservativeOnly)
    {
        var selected = new List<OptimizationTaskInfo>();
        foreach (DataGridViewRow row in taskGrid.Rows)
        {
            if (row.Tag is not OptimizationTaskInfo task)
            {
                continue;
            }

            var isChecked = row.Cells[SelectColumnIndex].Value is bool value && value;
            if (!isChecked)
            {
                continue;
            }

            if (conservativeOnly && !task.Conservative)
            {
                continue;
            }

            selected.Add(task);
        }

        return selected;
    }

    private async Task RunTaskAsync(OptimizationTaskInfo task)
    {
        Log("== " + task.Name + " / " + task.FunctionName + " ==");
        Log("Risk: " + task.RiskLabel);
        Log("Rollback: " + task.RollbackLabel);

        if (task.RequiresConfirmation && !ConfirmTaskRun(task))
        {
            results.Add(new TaskResult(task.Name, false, "用户取消，已跳过"));
            Log("Skipped by user.");
            Log("");
            RefreshTaskStatus(task);
            return;
        }

        try
        {
            await task.RunAsync();
            results.Add(new TaskResult(task.Name, true, "成功"));
            Log("OK");
        }
        catch (Exception ex)
        {
            results.Add(new TaskResult(task.Name, false, ex.Message));
            Log("FAILED: " + ex.Message);
        }

        Log("");
        RefreshTaskStatus(task);
    }

    private bool ConfirmTaskRun(OptimizationTaskInfo task)
    {
        var body = $"""
        即将运行：
        {task.Name}

        函数：
        {task.FunctionName}

        风险：
        {task.RiskLabel}

        预期收益：
        {task.ExpectedBenefit}

        回滚可用性：
        {task.RollbackLabel}

        该项目不是默认保守项。请确认你已经理解风险，并且愿意单独运行它。
        """;

        return ConfirmRiskAction("确认运行高风险/非默认项目", body, "确认运行");
    }

    private bool ConfirmRiskAction(string title, string body, string continueText)
    {
        using var form = new RiskConfirmForm(title, body, continueText);
        return form.ShowDialog(this) == DialogResult.OK;
    }

    private async Task WaitForUserAsync(string message)
    {
        Log("");
        Log("已打开：" + message);
        Log("请在打开的窗口中查看或调整。准备好后点击“继续”。");

        continueSignal = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        continueButton.Text = "继续";
        continueButton.Enabled = true;
        await continueSignal.Task;

        continueButton.Enabled = false;
        continueSignal = null;
        Log("继续执行。");
    }

    private void RestorePreviousSettings()
    {
        var sessions = backupService.ListSessions();
        if (sessions.Count == 0)
        {
            MessageBox.Show("没有找到可恢复的备份会话。", "无备份", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        var list = string.Join(Environment.NewLine, sessions.Take(8).Select(session =>
            "- " + session.Timestamp + " | " + session.ActionName + " | values: " + session.ValueCount));
        var confirm = MessageBox.Show(
            "可用备份会话（最多显示 8 个）：\n\n" + list + "\n\n是否恢复最新备份会话？",
            "恢复之前设置",
            MessageBoxButtons.OKCancel,
            MessageBoxIcon.Warning);
        if (confirm != DialogResult.OK)
        {
            Log("Restore cancelled by user.");
            return;
        }

        var restored = backupService.RestoreMostRecent();
        MessageBox.Show(
            restored ? "最新备份会话已恢复。详细结果已写入日志和 state.json。" : "恢复已执行，但有部分项目失败。请查看日志和 state.json。",
            "恢复完成",
            MessageBoxButtons.OK,
            restored ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
    }

    private void OpenFolder(string path, string title)
    {
        try
        {
            Directory.CreateDirectory(path);
            Log("Open " + title + ": " + path);
            ProcessTools.OpenUri(path, Log);
        }
        catch (Exception ex)
        {
            Log("Could not open " + title + ": " + ex.Message);
            MessageBox.Show(ex.Message, "无法打开" + title, MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void SetRunningState(bool isRunning)
    {
        taskGrid.Enabled = !isRunning;
        runSelectedButton.Enabled = !isRunning;
        runConservativeButton.Enabled = !isRunning;
        restoreButton.Enabled = !isRunning;
        openLogsButton.Enabled = !isRunning;
        openBackupsButton.Enabled = !isRunning;
        closeButton.Enabled = !isRunning;
    }

    private void RefreshTaskStatus(OptimizationTaskInfo task)
    {
        foreach (DataGridViewRow row in taskGrid.Rows)
        {
            if (row.Tag == task)
            {
                row.Cells[StatusColumnIndex].Value = SafeGetStatus(task);
                return;
            }
        }
    }

    private static string SafeGetStatus(OptimizationTaskInfo task)
    {
        try
        {
            return task.GetStatus();
        }
        catch (Exception ex)
        {
            return "检测失败：" + ex.Message;
        }
    }

    private string GetGameModeStatus()
    {
        using var key = OpenUserSubKeyReadOnly(@"Software\Microsoft\GameBar");
        var value = key?.GetValue("AutoGameModeEnabled");
        return value switch
        {
            1 => "已开启",
            0 => "未开启",
            null => "未设置",
            _ => "当前值：" + value
        };
    }

    private string GetVbsStatus()
    {
        using var deviceGuard = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\DeviceGuard");
        using var hvci = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\DeviceGuard\Scenarios\HypervisorEnforcedCodeIntegrity");
        var vbs = deviceGuard?.GetValue("EnableVirtualizationBasedSecurity");
        var memoryIntegrity = hvci?.GetValue("Enabled");
        return "VBS=" + (vbs ?? "未设置") + ", 内存完整性=" + (memoryIntegrity ?? "未设置");
    }

    private string GetEdgePolicyStatus()
    {
        using var key = OpenUserSubKeyReadOnly(@"Software\Policies\Microsoft\Edge");
        if (key == null)
        {
            return "未发现 Edge 策略键";
        }

        var names = new[] { "StartupBoostEnabled", "BackgroundModeEnabled", "HardwareAccelerationModeEnabled" }
            .Where(name => key.GetValue(name) != null)
            .ToList();
        return names.Count == 0 ? "未发现本工具相关 Edge 策略值" : "发现策略值: " + string.Join(", ", names);
    }

    private string GetWindowsUpdatePauseStatus()
    {
        using var policyKey = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate");
        using var uxKey = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\WindowsUpdate\UX\Settings");
        var policyValues = policyKey?.GetValueNames().Where(name => name.Contains("Pause", StringComparison.OrdinalIgnoreCase)).ToList() ?? [];
        var expiry = uxKey?.GetValue("PauseUpdatesExpiryTime")?.ToString();
        if (policyValues.Count > 0)
        {
            return "Policy values present: " + string.Join(", ", policyValues);
        }

        return string.IsNullOrWhiteSpace(expiry) ? "未检测到暂停结束时间" : "Pause expiry: " + expiry;
    }

    private RegistryKey? OpenUserSubKeyReadOnly(string subKey)
    {
        if (!string.IsNullOrWhiteSpace(context.UserSid))
        {
            return Registry.Users.OpenSubKey(context.UserSid + "\\" + subKey);
        }

        return Registry.CurrentUser.OpenSubKey(subKey);
    }

    private void ShowSummary()
    {
        var success = results.Count(r => r.Success);
        var failed = results.Count - success;
        var sb = new StringBuilder();
        sb.AppendLine("========== 本次运行摘要 ==========");
        sb.AppendLine("成功: " + success);
        sb.AppendLine("失败/跳过: " + failed);
        sb.AppendLine("日志: " + logPath);
        sb.AppendLine();

        sb.AppendLine("成功项目:");
        foreach (var item in results.Where(r => r.Success))
        {
            sb.AppendLine("- " + item.Name);
        }

        sb.AppendLine();
        sb.AppendLine("失败或跳过项目:");
        foreach (var item in results.Where(r => !r.Success))
        {
            sb.AppendLine("- " + item.Name + ": " + item.Message);
        }

        sb.AppendLine();
        sb.AppendLine("恢复/回滚提示:");
        foreach (var note in restoreNotes.Distinct())
        {
            sb.AppendLine("- " + note);
        }

        Log(sb.ToString());
        MessageBox.Show("本次勾选项目已处理完成。\n\n日志：\n" + logPath, "完成", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private void Log(string message)
    {
        if (InvokeRequired)
        {
            BeginInvoke(() => Log(message));
            return;
        }

        output.AppendText(message + Environment.NewLine);
        try
        {
            File.AppendAllText(logPath, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss ") + message + Environment.NewLine, Encoding.UTF8);
        }
        catch
        {
            // UI output is still available if file logging fails.
        }
    }
}
