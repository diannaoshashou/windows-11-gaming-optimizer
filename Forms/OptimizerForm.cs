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
    private const string AfterburnerDownloadUrl = "https://www.msi.com/Landing/afterburner/graphics-cards";
    private const string AfterburnerFileName = "MSIAfterburnerSetup467Beta2.zip";

    private readonly LaunchContext context;
    private readonly TextBox output;
    private readonly ProgressBar progress;
    private readonly Button continueButton;
    private readonly Button closeButton;
    private readonly List<TaskResult> results = [];
    private readonly List<string> restoreNotes = [];
    private readonly string logPath;
    private int stepIndex;
    private TaskCompletionSource? continueSignal;

    public OptimizerForm(LaunchContext context)
    {
        this.context = context;
        Directory.CreateDirectory(context.LogRoot);
        logPath = Path.Combine(context.LogRoot, "optimizer-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".log");

        Text = "Windows 11 Gaming Optimizer - Admin";
        StartPosition = FormStartPosition.CenterScreen;
        Width = 900;
        Height = 650;

        var title = new Label
        {
            Text = "正在执行优化任务",
            Dock = DockStyle.Top,
            Height = 42,
            Font = new Font(Font.FontFamily, 14, FontStyle.Bold),
            Padding = new Padding(16, 0, 16, 0),
            TextAlign = ContentAlignment.MiddleLeft
        };

        progress = new ProgressBar
        {
            Dock = DockStyle.Top,
            Height = 20,
            Minimum = 0,
            Maximum = 10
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

        continueButton = new Button
        {
            Text = "继续下一步",
            Width = 130,
            Height = 34,
            Enabled = false
        };
        continueButton.Click += (_, _) =>
        {
            continueSignal?.TrySetResult();
        };

        closeButton = new Button
        {
            Text = "关闭",
            Width = 110,
            Height = 34,
            Enabled = false
        };
        closeButton.Click += (_, _) => Close();

        var panel = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            Height = 58,
            FlowDirection = FlowDirection.RightToLeft,
            Padding = new Padding(12)
        };
        panel.Controls.Add(closeButton);
        panel.Controls.Add(continueButton);

        Controls.Add(output);
        Controls.Add(progress);
        Controls.Add(panel);
        Controls.Add(title);

        Shown += async (_, _) => await RunAllAsync();
    }

    private bool ConfirmRiskAction(string title, string body, string continueText)
    {
        using var form = new RiskConfirmForm(title, body, continueText);
        return form.ShowDialog(this) == DialogResult.OK;
    }

    private async Task RunAllAsync()
    {
        Log("Log path: " + logPath);
        Log("Original user SID: " + context.UserSid);
        Log("Original user profile: " + context.UserProfile);
        Log("");

        await RunStepAsync("开启 Windows 游戏模式", EnableGameMode);
        await RunStepAsync("启用 Ultimate Performance / High Performance 电源计划", EnablePowerPlanAsync);
        await RunStepAsync("优化 Edge 设置", OptimizeEdge);
        await RunStepAsync("清理临时文件", CleanTempFiles);
        await RunStepAsync("尝试卸载 Edge Game Assist", RemoveEdgeGameAssistAsync);
        await RunStepAsync("打开图形设置和启动应用设置", OpenGraphicsAndStartupSettings);
        await RunStepAsync("下载并启动 Autoruns", DownloadAndLaunchAutorunsAsync);
        await RunStepAsync("安装或打开 MSI Afterburner", InstallAfterburnerAsync);
        await RunStepAsync("尝试关闭 VBS / 内存完整性", DisableVbs);
        await RunStepAsync("设置 Windows Update 自定义暂停时间", PauseWindowsUpdate);
        ShowSummary();
        closeButton.Enabled = true;
        progress.Value = progress.Maximum;
    }

    private async Task RunStepAsync(string name, Func<Task> action)
    {
        stepIndex++;
        progress.Value = Math.Min(stepIndex - 1, progress.Maximum);
        Log("== " + name + " ==");

        try
        {
            await action();
            results.Add(new TaskResult(name, true, "成功"));
            Log("OK");
        }
        catch (Exception ex)
        {
            results.Add(new TaskResult(name, false, ex.Message));
            Log("FAILED: " + ex.Message);
        }

        Log("");
        progress.Value = Math.Min(stepIndex, progress.Maximum);
    }

    private Task RunStepAsync(string name, Action action)
    {
        return RunStepAsync(name, () =>
        {
            action();
            return Task.CompletedTask;
        });
    }

    private async Task WaitForUserAsync(string message)
    {
        Log("");
        Log("已打开：" + message);
        Log("请在打开的窗口中查看或调整。准备好后点击“继续下一步”。");

        continueSignal = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        continueButton.Text = "继续下一步";
        continueButton.Enabled = true;
        await continueSignal.Task;

        continueButton.Enabled = false;
        continueButton.Text = "继续下一步";
        continueSignal = null;
        Log("继续执行下一步。");
    }

    private void ShowSummary()
    {
        var success = results.Count(r => r.Success);
        var failed = results.Count - success;
        var sb = new StringBuilder();
        sb.AppendLine("========== Summary ==========");
        sb.AppendLine("Succeeded: " + success);
        sb.AppendLine("Failed: " + failed);
        sb.AppendLine("Log path: " + logPath);
        sb.AppendLine();

        sb.AppendLine("Successful items:");
        foreach (var item in results.Where(r => r.Success))
        {
            sb.AppendLine("- " + item.Name);
        }

        sb.AppendLine();
        sb.AppendLine("Failed items:");
        foreach (var item in results.Where(r => !r.Success))
        {
            sb.AppendLine("- " + item.Name + ": " + item.Message);
        }

        sb.AppendLine();
        sb.AppendLine("恢复/撤销建议:");
        foreach (var note in restoreNotes.Distinct())
        {
            sb.AppendLine("- " + note);
        }

        sb.AppendLine();
        sb.AppendLine("建议现在重启 Windows，让电源计划、VBS/内存完整性、图形设置和更新策略完全生效。");
        Log(sb.ToString());

        MessageBox.Show("优化任务已完成。建议重启 Windows。\n\n日志：\n" + logPath, "Done", MessageBoxButtons.OK, MessageBoxIcon.Information);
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
