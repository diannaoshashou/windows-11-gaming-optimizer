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

internal sealed class ConfirmForm : Form
{
    private readonly LaunchContext context;

    public ConfirmForm(LaunchContext context)
    {
        this.context = context;
        Text = "Windows 11 Gaming Optimizer";
        StartPosition = FormStartPosition.CenterScreen;
        Width = 760;
        Height = 560;
        MinimizeBox = false;
        MaximizeBox = false;
        FormBorderStyle = FormBorderStyle.FixedDialog;

        var title = new Label
        {
            Text = "Windows 11 Gaming Optimizer",
            Dock = DockStyle.Top,
            Height = 44,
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
            Height = 64,
            FlowDirection = FlowDirection.RightToLeft,
            Padding = new Padding(12)
        };

        var ok = new Button { Text = "同意并继续", Width = 130, Height = 34 };
        var cancel = new Button { Text = "取消", Width = 100, Height = 34 };
        ok.Click += (_, _) => ElevateAndExit();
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
        1. 工具说明

        这个工具会尝试做一组常见的游戏性能优化。
        点击“同意并继续”后，Windows 会弹出一次正常 UAC。
        管理员确认后，程序会自动执行优化流程。


        2. 自动优化项目

        - 开启 Windows 游戏模式
        - 启用 Ultimate Performance 电源计划，失败则启用 High Performance
        - 优化 Microsoft Edge 启动、后台运行和图形加速设置
        - 尝试关闭 VBS / 内存完整性
        - 弹出窗口让你选择 Windows Update 暂停天数或截止日期，最多 70 天


        3. 需要用户二次确认的项目

        - 清理用户临时目录和 Windows 临时目录
        - 尝试移除 Edge Game Assist

        如果你在二次确认窗口里点击取消，程序会跳过该项并继续下一步。


        4. 会打开给用户查看的页面或工具

        - Windows 游戏模式
        - Windows 图形默认设置
        - Windows 启动应用设置
        - Microsoft Sysinternals Autoruns
        - MSI Afterburner 安装界面或下载页面
        - Windows 安全中心
        - Windows Update 暂停日期选择窗口

        每打开一个页面或工具后，程序会暂停。
        你可以随时点击“继续下一步”，不会一次性弹出所有窗口。


        5. 重要提示

        - 关闭 VBS / 内存完整性可能降低系统安全防护。
        - VBS、图形设置、电源计划和更新策略通常需要重启后才完全生效。
        - 任意单项失败不会中断整个流程，失败会写入日志。
        - 程序结束后会显示本次修改内容和手动恢复建议。
        """;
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
            MessageBox.Show("用户取消了 UAC，未执行任何修改。", "Cancelled", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show("无法请求管理员权限：" + ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}
