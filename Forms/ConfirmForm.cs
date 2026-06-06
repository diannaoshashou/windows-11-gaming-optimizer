using System.ComponentModel;
using System.Diagnostics;

namespace Windows11GamingOptimizer;

internal sealed class ConfirmForm : Form
{
    private readonly LaunchContext context;

    public ConfirmForm(LaunchContext context)
    {
        this.context = context;

        Text = "Windows 11 Gaming Optimizer - 运行前确认";
        StartPosition = FormStartPosition.CenterScreen;
        Width = 780;
        Height = 560;
        MinimizeBox = false;
        MaximizeBox = false;
        FormBorderStyle = FormBorderStyle.FixedDialog;

        var title = new Label
        {
            Text = "运行前确认",
            Dock = DockStyle.Top,
            Height = 52,
            Font = new Font(Font.FontFamily, 16, FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = new Padding(16, 0, 16, 0)
        };

        var body = new TextBox
        {
            Dock = DockStyle.Fill,
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Vertical,
            WordWrap = true,
            BorderStyle = BorderStyle.FixedSingle,
            Text = BuildConfirmText().Replace("\n", Environment.NewLine),
            Font = new Font("Microsoft YaHei UI", 10)
        };

        var bodyPanel = new Panel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(16, 0, 16, 0)
        };
        bodyPanel.Controls.Add(body);

        var panel = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            Height = 68,
            FlowDirection = FlowDirection.RightToLeft,
            Padding = new Padding(12)
        };

        var continueText = ProcessTools.IsAdministrator()
            ? "我理解，进入控制面板"
            : "我理解，并请求管理员权限";
        var ok = new Button { Text = continueText, Width = 190, Height = 36 };
        var cancel = new Button { Text = "取消", Width = 100, Height = 36 };
        ok.Click += (_, _) => ContinueAfterWarning();
        cancel.Click += (_, _) => Close();

        panel.Controls.Add(ok);
        panel.Controls.Add(cancel);
        Controls.Add(bodyPanel);
        Controls.Add(panel);
        Controls.Add(title);
    }

    private static string BuildConfirmText()
    {
        return """
        这个工具会修改 Windows 设置。请先阅读并确认：

        - 本工具会修改 Windows 游戏、注册表、电源计划、更新、临时文件或外部工具相关设置。
        - 某些项目可能降低安全性，例如关闭 VBS / 内存完整性。
        - 某些更改可能需要重启后才会完全生效。
        - 支持备份的注册表更改会先创建 .reg 导出和 JSON 状态备份。
        - 你可以在主控制面板中查看日志、打开备份文件夹，并恢复最近一次备份。
        - 在正式执行系统修改前，建议你先手动创建 Windows 系统还原点。

        继续后不会自动执行优化。你会进入主控制面板，逐项勾选并手动运行。

        默认勾选的项目只包含保守项目：
        - 启用 Windows 游戏模式
        - 启用 High Performance / Ultimate Performance 电源计划
        - 打开图形设置指导
        - 打开启动应用指导

        不会默认勾选的项目包括：
        - 关闭 VBS / 内存完整性
        - 暂停 Windows Update
        - 移除 Edge Game Assist
        - 清理临时文件
        - 安装或启动 MSI Afterburner
        - 下载并启动 Autoruns

        如果你不同意这些风险，请点击“取消”。
        """;
    }

    private void ContinueAfterWarning()
    {
        if (!ProcessTools.IsAdministrator())
        {
            ElevateAndExit();
            return;
        }

        Hide();
        using var dashboard = new OptimizerForm(context);
        dashboard.ShowDialog(this);
        Close();
    }

    private void ElevateAndExit()
    {
        try
        {
            var exe = Process.GetCurrentProcess().MainModule?.FileName ?? Application.ExecutablePath;
            var args = string.Join(" ", new[]
            {
                "--elevated",
                "--user-sid", ProcessTools.QuoteArg(context.UserSid),
                "--user-profile", ProcessTools.QuoteArg(context.UserProfile),
                "--user-temp", ProcessTools.QuoteArg(context.UserTemp)
            });

            Process.Start(new ProcessStartInfo
            {
                FileName = exe,
                Arguments = args,
                UseShellExecute = true,
                Verb = "runas",
                WorkingDirectory = AppContext.BaseDirectory
            });
            Close();
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == 1223)
        {
            MessageBox.Show("你取消了 UAC。本工具没有执行任何修改。", "已取消", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show("无法请求管理员权限：" + ex.Message, "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}
