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

internal sealed class RiskConfirmForm : Form
{
    public RiskConfirmForm(string title, string body, string continueText)
    {
        Text = title;
        StartPosition = FormStartPosition.CenterParent;
        Width = 620;
        Height = 430;
        MinimizeBox = false;
        MaximizeBox = false;
        FormBorderStyle = FormBorderStyle.FixedDialog;

        var titleLabel = new Label
        {
            Text = title,
            Dock = DockStyle.Top,
            Height = 46,
            Font = new Font(Font.FontFamily, 13, FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = new Padding(16, 0, 16, 0)
        };

        var bodyBox = new TextBox
        {
            Dock = DockStyle.Fill,
            Multiline = true,
            ReadOnly = true,
            WordWrap = true,
            ScrollBars = ScrollBars.Vertical,
            BorderStyle = BorderStyle.FixedSingle,
            Font = new Font("Microsoft YaHei UI", 10),
            Text = body.Replace("\n", Environment.NewLine)
        };

        var bodyPanel = new Panel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(16, 0, 16, 0)
        };
        bodyPanel.Controls.Add(bodyBox);

        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            Height = 62,
            FlowDirection = FlowDirection.RightToLeft,
            Padding = new Padding(12)
        };

        var proceed = new Button
        {
            Text = continueText,
            Width = 120,
            Height = 34,
            DialogResult = DialogResult.OK
        };
        var cancel = new Button
        {
            Text = "取消跳过",
            Width = 110,
            Height = 34,
            DialogResult = DialogResult.Cancel
        };

        AcceptButton = proceed;
        CancelButton = cancel;
        buttons.Controls.Add(proceed);
        buttons.Controls.Add(cancel);

        Controls.Add(bodyPanel);
        Controls.Add(buttons);
        Controls.Add(titleLabel);
    }
}
