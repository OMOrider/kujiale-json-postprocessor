using System.Drawing;
using System.Windows.Forms;
using KujialeJsonPostProcessor.Core;

namespace KujialeJsonPostProcessor.App;

/// <summary>点击“修改门板名称”后的只读筛选确认报告：核对后由用户点“确认修改”，本窗不写文件。</summary>
public sealed class ScreeningReportForm : Form
{
    private readonly ScreeningResult _result;
    private readonly Button _copyButton;

    public ScreeningReportForm(ScreeningResult result)
    {
        _result = result;
        Text = "筛选报告 — 待确认修改";
        Icon = SystemIcons.Information;
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96F, 96F);
        Font = UiTheme.Ui();
        BackColor = UiTheme.Background;
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;
        MinimizeBox = false;
        MaximizeBox = true;
        ClientSize = new Size(1200, 760);
        MinimumSize = new Size(980, 640);
        KeyPreview = true;
        DoubleBuffered = true;

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 5,
            Margin = Padding.Empty,
            Padding = Padding.Empty,
            BackColor = UiTheme.Background
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 82F));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 150F));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 118F));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 64F));

        var header = new GradientPanel
        {
            Dock = DockStyle.Fill,
            GradientStart = UiTheme.Header,
            GradientEnd = UiTheme.HeaderEnd,
            Margin = Padding.Empty
        };
        UiTheme.PaintHeaderArt(header, Color.FromArgb(58, 182, 199));
        var title = new Label
        {
            AutoSize = true,
            Text = "筛选报告 — 待确认修改",
            Font = UiTheme.Ui(20f, FontStyle.Bold),
            ForeColor = Color.White,
            BackColor = Color.Transparent,
            Location = new Point(26, 11)
        };
        var subtitle = new Label
        {
            AutoSize = true,
            Text = "以下为只读筛选结果，尚未修改或写入任何文件。核对后点击“确认修改”；点击“取消”不执行修改。",
            Font = UiTheme.Ui(9.5f),
            ForeColor = UiTheme.HeaderSubtle,
            BackColor = Color.Transparent,
            Location = new Point(29, 49)
        };
        header.Controls.Add(title);
        header.Controls.Add(subtitle);
        root.Controls.Add(header, 0, 0);

        var infoPanel = new Panel { Dock = DockStyle.Fill, BackColor = UiTheme.Surface, Margin = Padding.Empty };
        var info = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 4,
            BackColor = UiTheme.Surface,
            Padding = new Padding(24, 10, 24, 8),
            Margin = Padding.Empty
        };
        info.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        info.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        for (int i = 0; i < 4; i++) info.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        AddInfoRow(info, 0, "输入文件：", MakeInfoTextBox(result.InputPath, "筛选报告输入路径"));
        AddInfoRow(info, 1, "默认导出位置：", MakeInfoTextBox(result.OutputPath, "筛选报告默认导出路径"));
        AddInfoRow(info, 2, "筛选完成时间：", MakeInfoLabel(result.ScreenedAtText + "        筛选方式：只读，不写文件", UiTheme.Ink));
        string state = result.Summary.FinalTargets == 0
            ? "筛选完成：未找到目标门板；确认修改可生成字节等价的待导出结果，尚未修改、尚未写入文件"
            : "筛选完成：目标门板 " + result.Summary.FinalTargets + " 个，待改名 " + result.Summary.Modified +
              " 个，名称已符合 " + result.Summary.AlreadyConforming + " 个；尚未修改、尚未写入文件";
        AddInfoRow(info, 3, "结果状态：", MakeInfoLabel(state, Color.FromArgb(37, 97, 148), bold: true));
        infoPanel.Controls.Add(info);
        root.Controls.Add(infoPanel, 0, 1);

        root.Controls.Add(BuildSummaryPanel(result.Summary), 0, 2);

        var tabs = new TabControl
        {
            Dock = DockStyle.Fill,
            Font = UiTheme.Ui(9.5f, FontStyle.Bold),
            Padding = new Point(18, 7),
            Margin = new Padding(20, 0, 20, 0),
            AccessibleName = "筛选报告明细页签"
        };
        tabs.TabPages.Add(BuildTargetsTab(result));
        tabs.TabPages.Add(BuildExcludedTab(result));
        root.Controls.Add(tabs, 0, 3);

        var footer = new Panel { Dock = DockStyle.Fill, BackColor = UiTheme.Background, Margin = Padding.Empty };
        var footerLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 4,
            RowCount = 1,
            Padding = new Padding(24, 8, 24, 16),
            BackColor = Color.Transparent,
            Margin = Padding.Empty
        };
        footerLayout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        footerLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        footerLayout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        footerLayout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        footerLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

        _copyButton = UiTheme.SecondaryButton("复制筛选报告");
        _copyButton.Name = "btnCopyScreeningReport";
        _copyButton.AccessibleName = "复制筛选报告";
        _copyButton.Width = 144;
        _copyButton.Height = 40;
        _copyButton.Margin = new Padding(0);
        _copyButton.Click += async (_, _) =>
        {
            try
            {
                Clipboard.SetDataObject(ReportTextFormatter.ToScreeningText(_result), true);
                _copyButton.Text = "已复制";
                await Task.Delay(1600);
                if (!IsDisposed && !_copyButton.IsDisposed) _copyButton.Text = "复制筛选报告";
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "无法写入剪贴板：" + ex.Message, "复制筛选报告", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        };

        var footnote = new Label
        {
            AutoSize = true,
            Text = "只读预览，不写文件。确认修改后仅生成待导出的内存结果（仍不落盘）。",
            Font = UiTheme.Ui(9f),
            ForeColor = UiTheme.Muted,
            BackColor = UiTheme.Background,
            Anchor = AnchorStyles.Left,
            Margin = new Padding(18, 0, 10, 0)
        };

        var cancelButton = UiTheme.SecondaryButton("取消");
        cancelButton.Name = "btnCancelModification";
        cancelButton.AccessibleName = "取消修改";
        cancelButton.Width = 96;
        cancelButton.Height = 40;
        cancelButton.Margin = new Padding(0);
        cancelButton.DialogResult = DialogResult.Cancel;

        var confirmButton = UiTheme.PrimaryButton("确认修改");
        confirmButton.Name = "btnConfirmModification";
        confirmButton.AccessibleName = "确认修改";
        confirmButton.Width = 128;
        confirmButton.Height = 40;
        confirmButton.Margin = new Padding(8, 0, 0, 0);
        confirmButton.DialogResult = DialogResult.OK;

        footerLayout.Controls.Add(_copyButton, 0, 0);
        footerLayout.Controls.Add(footnote, 1, 0);
        footerLayout.Controls.Add(cancelButton, 2, 0);
        footerLayout.Controls.Add(confirmButton, 3, 0);
        footer.Controls.Add(footerLayout);
        root.Controls.Add(footer, 0, 4);

        Controls.Add(root);
        AcceptButton = confirmButton;
        CancelButton = cancelButton;
        Shown += (_, _) => confirmButton.Focus();
    }

    private static void AddInfoRow(TableLayoutPanel table, int row, string labelText, Control value)
    {
        var label = new Label
        {
            Text = labelText,
            AutoSize = true,
            Font = UiTheme.Ui(9.5f, FontStyle.Bold),
            ForeColor = UiTheme.Muted,
            BackColor = Color.Transparent,
            Margin = new Padding(0, 5, 12, 5),
            Anchor = AnchorStyles.Left
        };
        value.Margin = new Padding(0, 5, 0, 5);
        table.Controls.Add(label, 0, row);
        table.Controls.Add(value, 1, row);
    }

    private static TextBox MakeInfoTextBox(string text, string accessibleName) => new()
    {
        Text = text,
        ReadOnly = true,
        BorderStyle = BorderStyle.None,
        BackColor = UiTheme.Surface,
        ForeColor = UiTheme.Ink,
        Font = UiTheme.Ui(9.5f),
        Dock = DockStyle.Fill,
        ShortcutsEnabled = true,
        TabStop = true,
        AccessibleName = accessibleName
    };

    private static Label MakeInfoLabel(string text, Color color, bool bold = false) => new()
    {
        Text = text,
        AutoSize = true,
        Font = UiTheme.Ui(9.5f, bold ? FontStyle.Bold : FontStyle.Regular),
        ForeColor = color,
        BackColor = Color.Transparent,
        Margin = new Padding(0, 5, 0, 5),
        Anchor = AnchorStyles.Left
    };

    private static Panel BuildSummaryPanel(ReportSummary s)
    {
        var outer = new Panel { Dock = DockStyle.Fill, BackColor = UiTheme.Background, Padding = new Padding(24, 4, 24, 12), Margin = Padding.Empty };
        var table = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 8,
            RowCount = 1,
            BackColor = Color.Transparent,
            Margin = Padding.Empty,
            Padding = Padding.Empty
        };
        for (int i = 0; i < 8; i++) table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 12.5F));
        table.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

        var metrics = new (string Caption, int Value, Color Accent)[]
        {
            ("主树扫描模型数", s.ScannedModels, Color.FromArgb(77, 103, 125)),
            ("合格父模型数", s.QualifiedParents, Color.FromArgb(37, 97, 148)),
            ("直接子模型数", s.DirectChildren, Color.FromArgb(37, 97, 148)),
            ("命中 KMFX 模型数", s.MatchedCandidates, Color.FromArgb(94, 77, 145)),
            ("排除“中间件”", s.ExcludedMiddle, Color.FromArgb(160, 103, 29)),
            ("最终目标模型数", s.FinalTargets, Color.FromArgb(37, 97, 148)),
            ("待改名数（计划）", s.Modified, Color.FromArgb(37, 97, 148)),
            ("名称已符合数", s.AlreadyConforming, Color.FromArgb(80, 104, 122))
        };

        for (int i = 0; i < metrics.Length; i++)
        {
            var m = metrics[i];
            var card = new RoundedPanel
            {
                Dock = DockStyle.Fill,
                BackColor = UiTheme.Surface,
                Margin = new Padding(4, 0, 4, 0),
                AccessibleName = m.Caption + "：" + m.Value,
                BorderColor = Color.FromArgb(221, 230, 238),
                BorderWidth = 1f,
                CornerRadius = 12
            };
            var stripe = new Panel { Dock = DockStyle.Left, Width = 4, BackColor = m.Accent };
            var value = new Label
            {
                AutoSize = true,
                Text = m.Value.ToString(),
                Font = UiTheme.Ui(19f, FontStyle.Bold),
                ForeColor = m.Accent,
                BackColor = Color.Transparent,
                Location = new Point(14, 12)
            };
            var caption = new Label
            {
                AutoSize = true,
                Text = m.Caption,
                Font = UiTheme.Ui(8.8f),
                ForeColor = UiTheme.Muted,
                BackColor = Color.Transparent,
                Location = new Point(14, 57)
            };
            card.Controls.Add(caption);
            card.Controls.Add(value);
            card.Controls.Add(stripe);
            table.Controls.Add(card, i, 0);
        }
        outer.Controls.Add(table);
        return outer;
    }

    private static TabPage BuildTargetsTab(ScreeningResult result)
    {
        var page = new TabPage("目标门板（" + result.Targets.Count + "）") { BackColor = UiTheme.Surface, Padding = new Padding(10, 8, 10, 10) };
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, BackColor = UiTheme.Surface, Margin = Padding.Empty };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        var note = new Label
        {
            AutoSize = true,
            Text = "只读筛选结果：按稳定遍历顺序编号。计划新 modelName 尚未修改、尚未写入；点击“确认修改”只在内存中生成并复核结果，仍不落盘。",
            Font = UiTheme.Ui(8.8f),
            ForeColor = UiTheme.Muted,
            BackColor = UiTheme.Surface,
            Margin = new Padding(2, 0, 0, 6)
        };
        layout.Controls.Add(note, 0, 0);

        var grid = new DataGridView { Dock = DockStyle.Fill, Name = "gridScreeningTargets", AccessibleName = "筛选目标门板明细表", AutoGenerateColumns = false };
        UiTheme.StyleGrid(grid);
        grid.Columns.AddRange(
            UiTheme.Column("seq", "序号", 48, DataGridViewContentAlignment.MiddleCenter),
            UiTheme.Column("status", "预检状态", 108),
            UiTheme.Column("childName", "子部件名称", 164),
            UiTheme.Column("originalName", "原 modelName", 156),
            UiTheme.Column("newName", "计划新 modelName", 142),
            UiTheme.Column("kmfRaw", "KMFX 原值", 92, DataGridViewContentAlignment.MiddleCenter),
            UiTheme.Column("kmfInt", "KMFX 整数值", 82, DataGridViewContentAlignment.MiddleCenter),
            UiTheme.Column("kmfSource", "KMFX 位置", 174),
            UiTheme.Column("parentName", "父模型名称", 132),
            UiTheme.Column("parentPath", "父模型路径", 230),
            UiTheme.Column("parentId", "父模型 id", 252),
            UiTheme.Column("childPath", "子部件路径", 232),
            UiTheme.Column("childId", "子部件 id", 252)
        );
        grid.Rows.Clear();
        foreach (var t in result.Targets)
        {
            int index = grid.Rows.Add(
                t.Sequence.ToString(),
                t.PendingStatus,
                t.ChildName,
                t.OriginalModelName,
                t.NewModelName,
                "\"" + t.KmfRawValue + "\"",
                t.KmfIntegerValue.ToString(),
                t.KmfSource,
                t.ParentName,
                t.ParentPath,
                t.ParentId,
                t.ChildPath,
                t.ChildId);
            var row = grid.Rows[index];
            var plannedColor = t.Changed ? Color.FromArgb(37, 97, 148) : UiTheme.Muted;
            row.Cells["status"].Style.ForeColor = plannedColor;
            row.Cells["status"].Style.Font = UiTheme.Ui(9f, FontStyle.Bold);
            row.Cells["newName"].Style.ForeColor = t.Changed ? Color.FromArgb(37, 97, 148) : UiTheme.Ink;
            row.Cells["newName"].Style.Font = UiTheme.Ui(9f, FontStyle.Bold);
        }
        layout.Controls.Add(grid, 0, 1);
        page.Controls.Add(layout);
        return page;
    }

    private static TabPage BuildExcludedTab(ScreeningResult result)
    {
        var page = new TabPage("排除项（" + result.Excluded.Count + "）") { BackColor = UiTheme.Surface, Padding = new Padding(10, 8, 10, 10) };
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, BackColor = UiTheme.Surface, Margin = Padding.Empty };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        var note = new Label
        {
            AutoSize = true,
            Text = "以下对象命中 KMFX，但 modelName 含“中间件”，按规则只排除、不改名；其 KMFX 值不参与目标校验。",
            Font = UiTheme.Ui(8.8f),
            ForeColor = UiTheme.Muted,
            BackColor = UiTheme.Surface,
            Margin = new Padding(2, 0, 0, 6)
        };
        layout.Controls.Add(note, 0, 0);

        var grid = new DataGridView { Dock = DockStyle.Fill, Name = "gridScreeningExcluded", AccessibleName = "筛选排除项明细表", AutoGenerateColumns = false };
        UiTheme.StyleGrid(grid);
        grid.Columns.AddRange(
            UiTheme.Column("seq", "序号", 48, DataGridViewContentAlignment.MiddleCenter),
            UiTheme.Column("childName", "子部件名称", 186),
            UiTheme.Column("reason", "排除原因", 172),
            UiTheme.Column("parentName", "父模型名称", 138),
            UiTheme.Column("childPath", "子部件路径", 260),
            UiTheme.Column("childId", "子部件 id", 260),
            UiTheme.Column("parentPath", "父模型路径", 260),
            UiTheme.Column("parentId", "父模型 id", 260)
        );
        grid.Rows.Clear();
        foreach (var e in result.Excluded)
        {
            grid.Rows.Add(e.Sequence.ToString(), e.ChildName, e.Reason, e.ParentName, e.ChildPath, e.ChildId, e.ParentPath, e.ParentId);
        }
        layout.Controls.Add(grid, 0, 1);
        page.Controls.Add(layout);
        return page;
    }
}
