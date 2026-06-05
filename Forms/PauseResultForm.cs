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

internal sealed class PauseResultForm : Form
{
    private readonly Label messageLabel;
    private readonly System.Windows.Forms.Timer timer;
    private int secondsRemaining = 3;
    private bool closeAllowed;
    private bool timerStarted;

    public PauseResultForm(DateTime pauseUntil, int days)
    {
        Text = "Windows Update 已暂停";
        StartPosition = FormStartPosition.CenterParent;
        Width = 520;
        Height = 230;
        MinimizeBox = false;
        MaximizeBox = false;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        TopMost = true;

        var titleLabel = new Label
        {
            Text = "Windows Update 暂停设置已写入",
            Dock = DockStyle.Top,
            Height = 50,
            Font = new Font(Font.FontFamily, 13, FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = new Padding(16, 0, 16, 0)
        };

        messageLabel = new Label
        {
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = new Padding(18, 0, 18, 0),
            Font = new Font("Microsoft YaHei UI", 10),
            Text = BuildMessage(pauseUntil, days, secondsRemaining)
        };

        Controls.Add(messageLabel);
        Controls.Add(titleLabel);

        timer = new System.Windows.Forms.Timer { Interval = 1000 };
        timer.Tick += (_, _) =>
        {
            secondsRemaining--;
            if (secondsRemaining <= 0)
            {
                timer.Stop();
                closeAllowed = true;
                TopMost = false;
                messageLabel.Text = BuildMessage(pauseUntil, days, 0) + Environment.NewLine + Environment.NewLine + "已读，可以用右上角叉叉关闭。";
                return;
            }

            messageLabel.Text = BuildMessage(pauseUntil, days, secondsRemaining);
        };

        Shown += (_, _) => StartReadHold();
        Activated += (_, _) => StartReadHold();
        MouseEnter += (_, _) => StartReadHold();
        messageLabel.MouseEnter += (_, _) => StartReadHold();
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (!closeAllowed)
        {
            e.Cancel = true;
            TopMost = true;
            Activate();
            messageLabel.Text += Environment.NewLine + Environment.NewLine + "请等待 3 秒确认已读后再关闭。";
            StartReadHold();
            return;
        }

        base.OnFormClosing(e);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            timer.Dispose();
        }

        base.Dispose(disposing);
    }

    private void StartReadHold()
    {
        TopMost = true;
        if (timerStarted)
        {
            return;
        }

        timerStarted = true;
        timer.Start();
    }

    private static string BuildMessage(DateTime pauseUntil, int days, int seconds)
    {
        var baseText = "目前已暂停到：" + pauseUntil.ToString("yyyy-MM-dd") + Environment.NewLine +
                       "暂停天数：" + days + " 天" + Environment.NewLine +
                       "请打开 Windows Update 页面核对实际显示日期。";

        if (seconds <= 0)
        {
            return baseText;
        }

        return baseText + Environment.NewLine + Environment.NewLine +
               "此窗口会保持最顶层 " + seconds + " 秒，之后才能用右上角叉叉关闭。";
    }
}
