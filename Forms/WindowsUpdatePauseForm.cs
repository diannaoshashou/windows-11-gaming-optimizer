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

internal sealed class WindowsUpdatePauseForm : Form
{
    private readonly NumericUpDown daysInput;
    private readonly DateTimePicker untilPicker;
    private readonly CheckBox policyModeCheckBox;
    private bool syncing;

    public int PauseDays { get; private set; } = 35;
    public DateTime PauseUntil { get; private set; } = DateTime.Today.AddDays(35);
    public bool UsePolicyMode => policyModeCheckBox.Checked;

    public WindowsUpdatePauseForm()
    {
        Text = "选择 Windows Update 暂停时间";
        StartPosition = FormStartPosition.CenterParent;
        Width = 640;
        Height = 430;
        MinimizeBox = false;
        MaximizeBox = false;
        FormBorderStyle = FormBorderStyle.FixedDialog;

        var today = DateTime.Today;
        var minDate = today.AddDays(1);
        var maxDate = today.AddDays(70);

        var titleLabel = new Label
        {
            Text = "选择 Windows Update 暂停时间",
            Dock = DockStyle.Top,
            Height = 48,
            Font = new Font(Font.FontFamily, 13, FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = new Padding(16, 0, 16, 0)
        };

        var description = new TextBox
        {
            Dock = DockStyle.Top,
            Height = 122,
            Multiline = true,
            ReadOnly = true,
            WordWrap = true,
            BorderStyle = BorderStyle.FixedSingle,
            Font = new Font("Microsoft YaHei UI", 10),
            Text = """
            你可以按天数暂停，也可以直接选择暂停到哪一天。

            最大可选择 70 天，也就是 10 周。
            注意：部分 Windows 版本或策略可能仍按系统支持范围限制实际生效日期，最终以 Windows Update 页面显示为准。
            """.Replace("\n", Environment.NewLine)
        };

        var grid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 5,
            Padding = new Padding(16, 14, 16, 8)
        };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 170));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 58));
        grid.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        daysInput = new NumericUpDown
        {
            Minimum = 1,
            Maximum = 70,
            Value = 35,
            Dock = DockStyle.Left,
            Width = 120
        };
        untilPicker = new DateTimePicker
        {
            MinDate = minDate,
            MaxDate = maxDate,
            Value = today.AddDays(35),
            Format = DateTimePickerFormat.Custom,
            CustomFormat = "yyyy-MM-dd",
            Dock = DockStyle.Left,
            Width = 160
        };

        var preview = new Label
        {
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            Font = new Font("Microsoft YaHei UI", 10, FontStyle.Bold)
        };
        policyModeCheckBox = new CheckBox
        {
            Text = "高级 / Policy mode：写入策略键，可能显示“Managed by your organization”",
            Dock = DockStyle.Fill,
            AutoSize = false
        };

        void UpdatePreview()
        {
            PauseDays = (int)daysInput.Value;
            PauseUntil = untilPicker.Value.Date;
            preview.Text = "目前将暂停到：" + PauseUntil.ToString("yyyy-MM-dd") + "（" + PauseDays + " 天）";
        }

        daysInput.ValueChanged += (_, _) =>
        {
            if (syncing)
            {
                return;
            }

            syncing = true;
            untilPicker.Value = today.AddDays((int)daysInput.Value);
            syncing = false;
            UpdatePreview();
        };

        untilPicker.ValueChanged += (_, _) =>
        {
            if (syncing)
            {
                return;
            }

            syncing = true;
            var days = Math.Clamp((untilPicker.Value.Date - today).Days, 1, 70);
            daysInput.Value = days;
            syncing = false;
            UpdatePreview();
        };

        grid.Controls.Add(new Label { Text = "暂停天数：", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 0, 0);
        grid.Controls.Add(daysInput, 1, 0);
        grid.Controls.Add(new Label { Text = "暂停到日期：", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 0, 1);
        grid.Controls.Add(untilPicker, 1, 1);
        grid.Controls.Add(new Label { Text = "确认结果：", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 0, 2);
        grid.Controls.Add(preview, 1, 2);
        grid.Controls.Add(new Label { Text = "模式：", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 0, 3);
        grid.Controls.Add(policyModeCheckBox, 1, 3);

        var buttonPanel = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            Height = 62,
            FlowDirection = FlowDirection.RightToLeft,
            Padding = new Padding(12)
        };

        var ok = new Button
        {
            Text = "确定暂停",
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

        ok.Click += (_, _) => UpdatePreview();
        AcceptButton = ok;
        CancelButton = cancel;
        buttonPanel.Controls.Add(ok);
        buttonPanel.Controls.Add(cancel);

        var contentPanel = new Panel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(16, 0, 16, 0)
        };
        contentPanel.Controls.Add(grid);
        contentPanel.Controls.Add(description);

        Controls.Add(contentPanel);
        Controls.Add(buttonPanel);
        Controls.Add(titleLabel);
        UpdatePreview();
    }
}
