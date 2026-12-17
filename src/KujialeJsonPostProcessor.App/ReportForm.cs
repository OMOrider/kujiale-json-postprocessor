using System.Drawing;
using System.Windows.Forms;
using KujialeJsonPostProcessor.Core;

namespace KujialeJsonPostProcessor.App;

public sealed class ReportForm : Form
{
    private readonly PreparedModification _result;
    private readonly Button _copyButton;

    public ReportForm(PreparedModification result)
    {
        _result = result;
        Text = "修改报告 — 已完成，尚未导出";
        Icon = SystemIcons.Application;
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

        // 成功横幅
        var header = new GradientPanel
        {
            Dock = DockStyle.Fill,
            GradientStart = Color.FromArgb(11, 82, 63),
            GradientEnd = Color.FromArgb(14, 132, 107),
            Margin = Padding.Empty
        };
        UiTheme.PaintHeaderArt(header, Color.FromArgb(120, 228, 180));
        var title = new Label
        {
            AutoSize = true,
            Text = "✓ 修改完成（尚未导出）",
            Font = UiTheme.Ui(20f, FontStyle.Bold),
            ForeColor = Color.White,
            BackColor = Color.Transparent,
            Location = new Point(26, 11)
        };
        var subtitle = new Label
        {
            AutoSize = true,
            Text = "门板名称已在内存中修改并复核；尚未写入磁盘。请点击“退出”，再导出后处理文件。",
            Font = UiTheme.Ui(9.5f),
            ForeColor = Color.FromArgb(207, 235, 221),
            BackColor = Color.Transparent,
            Location = new Point(29, 49)
        };
        header.Controls.Add(title);
        header.Controls.Add(subtitle);
        root.Controls.Add(header, 0, 0);

        // 运行信息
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

        AddInfoRow(info, 0, "输入文件：", MakeInfoTextBox(result.InputPath, "报告输入路径"));
        AddInfoRow(info, 1, "默认导出位置：", MakeInfoTextBox(result.DefaultOutputPath, "修改报告默认导出路径"));
        AddInfoRow(info, 2, "修改完成时间：", MakeInfoLabel(result.PreparedAtText + "        已写入文件：否", UiTheme.Ink));
        AddInfoRow(info, 3, "结果状态：", MakeInfoLabel("修改完成（待导出，尚未写入磁盘；原输入文件未被修改）", UiTheme.Success, bold: true));
        infoPanel.Controls.Add(info);
        root.Controls.Add(infoPanel, 0, 1);

        // 动态汇总：八个指标全部来自本次 result，不使用固定样本常数。
        root.Controls.Add(BuildSummaryPanel(result.Summary), 0, 2);

        // 明细页签
        var tabs = new TabControl
        {
            Dock = DockStyle.Fill,
            Font = UiTheme.Ui(9.5f, FontStyle.Bold),
            Padding = new Point(18, 7),
            Margin = new Padding(20, 0, 20, 0),
            AccessibleName = "修改报告明细页签"
        };
        tabs.TabPages.Add(BuildTargetsTab(result));
        tabs.TabPages.Add(BuildExcludedTab(result));
        root.Controls.Add(tabs, 0, 3);

        // 底部按钮
        var footer = new Panel { Dock = DockStyle.Fill, BackColor = UiTheme.Background, Margin = Padding.Empty };
        var footerLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 1,
            Padding = new Padding(24, 8, 24, 16),
            BackColor = Color.Transparent,
            Margin = Padding.Empty
        };
        footerLayout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        footerLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        footerLayout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        footerLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

        _copyButton = UiTheme.SecondaryButton("复制报告");
        _copyButton.Name = "btnCopyReport";
        _copyButton.AccessibleName = "复制报告";
        _copyButton.Width = 116;
        _copyButton.Height = 40;
        _copyButton.Margin = new Padding(0);
        _copyButton.Click += async (_, _) =>
        {
            try
            {
                Clipboard.SetDataObject(ReportTextFormatter.ToPreparedText(_result), true);
                _copyButton.Text = "已复制";
                await Task.Delay(1600);
                if (!IsDisposed && !_copyButton.IsDisposed) _copyButton.Text = "复制报告";
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "无法写入剪贴板：" + ex.Message, "复制报告", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        };

        var footnote = new Label
        {
            AutoSize = true,
            Text = "修改已完成但尚未写入磁盘；点击“退出”回主窗口，再点“导出后处理文件”。",
            Font = UiTheme.Ui(9f),
            ForeColor = UiTheme.Muted,
            BackColor = Color.Transparent,
            Anchor = AnchorStyles.Left,
            Margin = new Padding(18, 0, 10, 0)
        };

        var closeButton = UiTheme.PrimaryButton("退出");
        closeButton.Name = "btnExitReport";
        closeButton.AccessibleName = "退出修改报告";
        closeButton.Width = 104;
        closeButton.Height = 40;
        closeButton.Margin = new Padding(0);
        closeButton.DialogResult = DialogResult.OK;

        footerLayout.Controls.Add(_copyButton, 0, 0);
        footerLayout.Controls.Add(footnote, 1, 0);
        footerLayout.Controls.Add(closeButton, 2, 0);
        footer.Controls.Add(footerLayout);
        root.Controls.Add(footer, 0, 4);

        Controls.Add(root);
        AcceptButton = closeButton;
        CancelButton = closeButton;
        Shown += (_, _) => closeButton.Focus();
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
            ("最终目标模型数", s.FinalTargets, Color.FromArgb(22, 105, 84)),
            ("实际改名数", s.Modified, Color.FromArgb(22, 105, 84)),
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

    private static TabPage BuildTargetsTab(PreparedModification result)
    {
        var page = new TabPage("目标明细（" + result.Targets.Count + "）") { BackColor = UiTheme.Surface, Padding = new Padding(10, 8, 10, 10) };
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, BackColor = UiTheme.Surface, Margin = Padding.Empty };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        var note = new Label
        {
            AutoSize = true,
            Text = "按稳定遍历顺序编号。修改已在内存中完成，尚未导出文件；下表展示目标的新 modelName 和状态。表格可横向、纵向滚动。",
            Font = UiTheme.Ui(8.8f),
            ForeColor = UiTheme.Muted,
            BackColor = UiTheme.Surface,
            Margin = new Padding(2, 0, 0, 6)
        };
        layout.Controls.Add(note, 0, 0);

        var grid = new DataGridView { Dock = DockStyle.Fill, Name = "gridTargets", AccessibleName = "最终目标明细表", AutoGenerateColumns = false };
        UiTheme.StyleGrid(grid);
        grid.Columns.AddRange(
            UiTheme.Column("seq", "序号", 48, DataGridViewContentAlignment.MiddleCenter),
            UiTheme.Column("status", "状态", 104),
            UiTheme.Column("childName", "子部件名称", 164),
            UiTheme.Column("originalName", "原 modelName", 156),
            UiTheme.Column("newName", "新 modelName", 122),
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
                t.Status,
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
            row.Cells["status"].Style.ForeColor = t.Changed ? UiTheme.Success : UiTheme.Muted;
            row.Cells["status"].Style.Font = UiTheme.Ui(9f, FontStyle.Bold);
            row.Cells["newName"].Style.ForeColor = t.Changed ? UiTheme.Success : UiTheme.Ink;
            row.Cells["newName"].Style.Font = UiTheme.Ui(9f, FontStyle.Bold);
        }
        layout.Controls.Add(grid, 0, 1);
        page.Controls.Add(layout);
        return page;
    }

    private static TabPage BuildExcludedTab(PreparedModification result)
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

        var grid = new DataGridView { Dock = DockStyle.Fill, Name = "gridExcluded", AccessibleName = "排除项明细表", AutoGenerateColumns = false };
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