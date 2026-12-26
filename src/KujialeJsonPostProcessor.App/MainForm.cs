using System.Drawing;
using System.Windows.Forms;
using KujialeJsonPostProcessor.Core;

namespace KujialeJsonPostProcessor.App;

public sealed class MainForm : Form
{
    private readonly TextBox _inputBox;
    private readonly TextBox _outputBox;
    private readonly RoundedPanel _inputShell;
    private readonly Button _selectButton;
    private readonly Button _renameButton;
    private readonly Button _exportButton;
    private readonly Button _exitButton;
    private readonly Label _hintLabel;
    private readonly Panel _statusPanel;
    private readonly Label _statusDot;
    private readonly Label _statusLabel;
    private readonly ProgressBar _progressBar;
    private readonly ToolTip _tips;
    private readonly LinkLabel _textBatchLink;

    private string? _inputPath;
    private string? _outputPath;
    private PreparedModification? _prepared;
    private string? _lastExportPath;
    private bool _busy;

    private enum BusyAction { None, Modifying, Exporting }
    private BusyAction _busyAction = BusyAction.None;

    public MainForm()
    {
        Text = "酷家乐JSON后处理";
        Icon = SystemIcons.Application;
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96F, 96F);
        Font = UiTheme.Ui();
        BackColor = UiTheme.Background;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(1000, 650);
        MinimumSize = new Size(860, 610);
        KeyPreview = true;
        DoubleBuffered = true;

        _tips = new ToolTip { AutoPopDelay = 30000, InitialDelay = 300, ReshowDelay = 100, ShowAlways = true };

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 4,
            Margin = Padding.Empty,
            Padding = Padding.Empty,
            BackColor = UiTheme.Background
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 108F));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 56F));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 86F));

        // 渐变标题区：品牌徽记 + 标题 + 简短价值说明。
        var header = new GradientPanel
        {
            Dock = DockStyle.Fill,
            GradientStart = UiTheme.Header,
            GradientEnd = UiTheme.HeaderEnd,
            Margin = Padding.Empty
        };
        UiTheme.PaintHeaderArt(header, Color.FromArgb(52, 190, 190));
        var brand = new RoundedPanel
        {
            Location = new Point(28, 26),
            Size = new Size(54, 54),
            BackColor = Color.FromArgb(31, 143, 137),
            BorderColor = Color.FromArgb(151, 228, 218),
            BorderWidth = 1.4f,
            CornerRadius = 16
        };
        brand.Controls.Add(new Label
        {
            Dock = DockStyle.Fill,
            Text = "K",
            Font = UiTheme.Ui(22f, FontStyle.Bold),
            ForeColor = Color.White,
            BackColor = Color.Transparent,
            TextAlign = ContentAlignment.MiddleCenter,
            UseMnemonic = false
        });
        var title = new Label
        {
            AutoSize = true,
            Text = "酷家乐JSON后处理",
            Font = UiTheme.Ui(21f, FontStyle.Bold),
            ForeColor = Color.White,
            BackColor = Color.Transparent,
            Location = new Point(99, 18),
            UseMnemonic = false
        };
        var subtitle = new Label
        {
            AutoSize = true,
            Text = "门板 KMFX 规则化重命名 · 原文件只读 · 本地处理",
            Font = UiTheme.Ui(9.5f),
            ForeColor = UiTheme.HeaderSubtle,
            BackColor = Color.Transparent,
            Location = new Point(101, 55),
            UseMnemonic = false
        };
        var tag = new RoundedPanel
        {
            Size = new Size(190, 30),
            BackColor = Color.FromArgb(23, 93, 108),
            BorderColor = Color.FromArgb(101, 180, 184),
            BorderWidth = 1f,
            CornerRadius = 15,
            Margin = Padding.Empty
        };
        tag.Controls.Add(new Label
        {
            Dock = DockStyle.Fill,
            Text = "KMFX · 门板方向",
            TextAlign = ContentAlignment.MiddleCenter,
            Font = UiTheme.Ui(9f, FontStyle.Bold),
            ForeColor = Color.FromArgb(205, 238, 236),
            BackColor = Color.FromArgb(23, 93, 108),
            UseMnemonic = false
        });
        header.Controls.Add(brand);
        header.Controls.Add(title);
        header.Controls.Add(subtitle);
        header.Controls.Add(tag);
        header.Resize += (_, _) => tag.Location = new Point(Math.Max(100, header.ClientSize.Width - tag.Width - 26), 29);
        root.Controls.Add(header, 0, 0);

        // 中央白色圆角卡片：流程条、文件选择、默认导出位置和轻提示。
        var contentHost = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = UiTheme.Background,
            Padding = new Padding(26, 18, 26, 10),
            Margin = Padding.Empty
        };
        var card = new RoundedPanel
        {
            Dock = DockStyle.Fill,
            BackColor = UiTheme.Surface,
            BorderColor = UiTheme.CardBorder,
            BorderWidth = 1f,
            CornerRadius = 22,
            Padding = new Padding(30, 22, 30, 20),
            Margin = Padding.Empty
        };
        var contentLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 8,
            Padding = Padding.Empty,
            Margin = Padding.Empty,
            BackColor = UiTheme.Surface
        };
        contentLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        contentLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 62F));
        contentLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        contentLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        contentLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        contentLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        contentLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        contentLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        contentLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var flowHint = new Label
        {
            Dock = DockStyle.Fill,
            AutoSize = false,
            Text = "① 选择 JSON   →   ② 修改门板名称 · 确认修改   →   ③ 退出修改报告   →   ④ 导出后处理文件",
            Font = UiTheme.Ui(9f, FontStyle.Bold),
            ForeColor = Color.FromArgb(34, 85, 104),
            BackColor = UiTheme.BadgeBack,
            TextAlign = ContentAlignment.MiddleCenter,
            Padding = new Padding(10, 0, 10, 0),
            Margin = new Padding(0, 0, 0, 18),
            AutoEllipsis = true,
            UseMnemonic = false
        };
        UiTheme.RoundControl(flowHint, 14);
        contentLayout.Controls.Add(flowHint, 0, 0);

        var inputLabel = UiTheme.TextLabel("1. 选择或拖入待处理的 JSON 文件", UiTheme.Ui(10.5f, FontStyle.Bold), UiTheme.Ink, 6);
        contentLayout.Controls.Add(inputLabel, 0, 1);

        _inputBox = CreatePathBox("输入文件路径");
        _inputBox.Name = "txtInputPath";
        _inputBox.PlaceholderText = "可直接把 .json 文件拖到此栏，或点击右侧“选择文件…”";
        _inputBox.AccessibleDescription = "可直接把 .json 文件拖到此栏；只读，可拖动选择文本并按 Ctrl+C 复制";
        _inputBox.BackColor = UiTheme.SurfaceSoft;
        _inputBox.AllowDrop = true;
        _inputBox.DragEnter += OnFileDragEnter;
        _inputBox.DragLeave += OnFileDragLeave;
        _inputBox.DragDrop += OnFileDragDrop;
        _inputShell = new RoundedPanel
        {
            Dock = DockStyle.Fill,
            Height = 42,
            BackColor = UiTheme.SurfaceSoft,
            BorderColor = UiTheme.Border,
            BorderWidth = 1f,
            CornerRadius = 12,
            Padding = new Padding(12, 8, 12, 5),
            Margin = new Padding(0, 0, 0, 0)
        };
        _inputShell.Controls.Add(_inputBox);
        _selectButton = UiTheme.SecondaryButton("选择文件…");
        _selectButton.Name = "btnSelectFile";
        _selectButton.AccessibleName = "选择文件";
        _selectButton.ForeColor = Color.FromArgb(23, 83, 108);
        _selectButton.Font = UiTheme.Ui(10f, FontStyle.Bold);
        _selectButton.Width = 122;
        _selectButton.Height = 40;
        _selectButton.Dock = DockStyle.Fill;
        _selectButton.Margin = new Padding(10, 0, 0, 0);
        _selectButton.Click += (_, _) => ChooseFile();

        var inputRow = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            ColumnCount = 2,
            RowCount = 1,
            Margin = new Padding(0, 0, 0, 0),
            Padding = Padding.Empty,
            BackColor = Color.Transparent
        };
        inputRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        inputRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        inputRow.Controls.Add(_inputShell, 0, 0);
        inputRow.Controls.Add(_selectButton, 1, 0);
        contentLayout.Controls.Add(inputRow, 0, 2);

        var outputLabel = UiTheme.TextLabel("2. 默认导出位置（导出时可更改保存路径）", UiTheme.Ui(10.5f, FontStyle.Bold), UiTheme.Ink, 6);
        outputLabel.Margin = new Padding(0, 18, 0, 6);
        contentLayout.Controls.Add(outputLabel, 0, 3);

        _outputBox = CreatePathBox("输出文件路径");
        _outputBox.Name = "txtOutputPath";
        _outputBox.BackColor = UiTheme.SurfaceSoft;
        var outputShell = new RoundedPanel
        {
            Dock = DockStyle.Fill,
            Height = 42,
            BackColor = UiTheme.SurfaceSoft,
            BorderColor = UiTheme.Border,
            BorderWidth = 1f,
            CornerRadius = 12,
            Padding = new Padding(12, 8, 12, 5),
            Margin = new Padding(0, 0, 0, 0)
        };
        outputShell.Controls.Add(_outputBox);
        contentLayout.Controls.Add(outputShell, 0, 4);

        _hintLabel = new Label
        {
            AutoSize = false,
            Dock = DockStyle.Fill,
            Height = 30,
            Visible = false,
            Margin = new Padding(0, 9, 0, 0),
            Padding = new Padding(12, 0, 0, 0),
            Font = UiTheme.Ui(9f, FontStyle.Bold),
            BackColor = UiTheme.SuccessBg,
            ForeColor = UiTheme.Success,
            TextAlign = ContentAlignment.MiddleLeft,
            AutoEllipsis = true,
            UseMnemonic = false
        };
        _hintLabel.Name = "lblOutputHint";
        UiTheme.RoundControl(_hintLabel, 10);
        contentLayout.Controls.Add(_hintLabel, 0, 5);

        var gentleTip = new Label
        {
            Dock = DockStyle.Fill,
            AutoSize = false,
            Height = 38,
            Text = "温馨提示：确认修改只在内存中完成，不会写盘；退出修改报告后点击“导出后处理文件”才会保存副本。",
            Font = UiTheme.Ui(8.8f),
            ForeColor = UiTheme.Muted,
            BackColor = UiTheme.SurfaceSoft,
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = new Padding(14, 0, 10, 0),
            Margin = new Padding(0, 12, 0, 0),
            AutoEllipsis = true,
            UseMnemonic = false
        };
        UiTheme.RoundControl(gentleTip, 12);
        contentLayout.Controls.Add(gentleTip, 0, 7);

        // 原有文件流程的独立文本模式入口：占用 contentLayout 原本空白的第 6 行，不动 footer。
        _textBatchLink = new LinkLabel
        {
            Name = "linkTextBatchMode",
            AccessibleName = "打开粘贴 JSON 材质字段修正",
            Text = "粘贴 JSON：修正材质字段 →",
            Dock = DockStyle.Fill,
            AutoSize = false,
            TextAlign = ContentAlignment.MiddleLeft,
            Font = UiTheme.Ui(9.5f, FontStyle.Bold),
            LinkColor = UiTheme.Accent,
            ActiveLinkColor = UiTheme.AccentDown,
            VisitedLinkColor = UiTheme.Accent,
            LinkBehavior = LinkBehavior.HoverUnderline,
            BackColor = Color.Transparent,
            Padding = new Padding(4, 0, 0, 0),
            Margin = new Padding(0, 2, 0, 0),
            UseMnemonic = false
        };
        _textBatchLink.LinkClicked += (_, _) => OpenTextBatch();
        contentLayout.Controls.Add(_textBatchLink, 0, 6);
        card.Controls.Add(contentLayout);
        contentHost.Controls.Add(card);
        root.Controls.Add(contentHost, 0, 1);

        // 圆角状态条：图标、状态文案与进度条。
        var statusHost = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = UiTheme.Background,
            Padding = new Padding(26, 0, 26, 8),
            Margin = Padding.Empty
        };
        _statusPanel = new RoundedPanel
        {
            Dock = DockStyle.Fill,
            BackColor = UiTheme.InfoBg,
            BorderColor = Color.FromArgb(206, 224, 236),
            BorderWidth = 1f,
            CornerRadius = 14,
            Margin = Padding.Empty
        };
        var statusLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 1,
            Padding = new Padding(18, 0, 18, 0),
            BackColor = Color.Transparent,
            Margin = Padding.Empty
        };
        statusLayout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        statusLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        statusLayout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        statusLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        _statusDot = new Label
        {
            AutoSize = true,
            Text = "●",
            Font = UiTheme.Ui(10.5f),
            ForeColor = UiTheme.Muted,
            BackColor = Color.Transparent,
            Anchor = AnchorStyles.None,
            Margin = new Padding(0, 0, 10, 0)
        };
        _statusLabel = new Label
        {
            AutoSize = true,
            Text = "请选择或拖入 JSON 文件",
            Font = UiTheme.Ui(9.5f, FontStyle.Bold),
            ForeColor = UiTheme.Ink,
            BackColor = Color.Transparent,
            Anchor = AnchorStyles.Left,
            UseMnemonic = false
        };
        _statusLabel.Name = "lblStatus";
        _statusLabel.AccessibleName = "处理状态";
        _progressBar = new ProgressBar
        {
            Style = ProgressBarStyle.Marquee,
            MarqueeAnimationSpeed = 28,
            Width = 132,
            Height = 14,
            Visible = false,
            Anchor = AnchorStyles.Right
        };
        statusLayout.Controls.Add(_statusDot, 0, 0);
        statusLayout.Controls.Add(_statusLabel, 1, 0);
        statusLayout.Controls.Add(_progressBar, 2, 0);
        _statusPanel.Controls.Add(statusLayout);
        statusHost.Controls.Add(_statusPanel);
        root.Controls.Add(statusHost, 0, 2);

        // 底部操作条：左侧是修改，右侧“导出后处理文件”紧邻“退出”。
        var footer = new Panel { Dock = DockStyle.Fill, BackColor = UiTheme.Surface, Margin = Padding.Empty };
        footer.Paint += (_, e) =>
        {
            using var pen = new Pen(UiTheme.CardBorder, 1f);
            e.Graphics.DrawLine(pen, 0, 0, footer.ClientSize.Width, 0);
        };
        var footerLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 4,
            RowCount = 1,
            Padding = new Padding(26, 16, 26, 16),
            BackColor = Color.Transparent,
            Margin = Padding.Empty
        };
        footerLayout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        footerLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        footerLayout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        footerLayout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        footerLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

        _renameButton = UiTheme.PrimaryButton("修改门板名称");
        _renameButton.Name = "btnRenameDoors";
        _renameButton.AccessibleName = "修改门板名称";
        _renameButton.Width = 174;
        _renameButton.Height = 44;
        _renameButton.Margin = new Padding(0);
        _renameButton.Click += async (_, _) => await ModifyNamesAsync();

        var footerNote = new Label
        {
            AutoSize = true,
            Text = "确认修改不落盘；导出后处理文件才写入副本。",
            Font = UiTheme.Ui(9f),
            ForeColor = UiTheme.Muted,
            BackColor = Color.Transparent,
            Anchor = AnchorStyles.Left,
            Margin = new Padding(20, 0, 12, 0),
            UseMnemonic = false
        };

        _exportButton = UiTheme.PrimaryButton("导出后处理文件");
        _exportButton.Name = "btnExportFile";
        _exportButton.AccessibleName = "导出后处理文件";
        _exportButton.Width = 190;
        _exportButton.Height = 44;
        _exportButton.Margin = new Padding(0);
        _exportButton.Click += async (_, _) => await ExportAsync();

        _exitButton = UiTheme.SecondaryButton("退出");
        _exitButton.Name = "btnExit";
        _exitButton.AccessibleName = "退出";
        _exitButton.Width = 92;
        _exitButton.Height = 44;
        _exitButton.Margin = new Padding(10, 0, 0, 0);
        _exitButton.Click += (_, _) => Close();

        footerLayout.Controls.Add(_renameButton, 0, 0);
        footerLayout.Controls.Add(footerNote, 1, 0);
        footerLayout.Controls.Add(_exportButton, 2, 0);
        footerLayout.Controls.Add(_exitButton, 3, 0);
        footer.Controls.Add(footerLayout);
        root.Controls.Add(footer, 0, 3);

        Controls.Add(root);
        AllowDrop = true;
        DragEnter += OnFileDragEnter;
        DragLeave += OnFileDragLeave;
        DragDrop += OnFileDragDrop;
        AcceptButton = _renameButton;
        CancelButton = _exitButton;
        Shown += (_, _) => _selectButton.Focus();
        FormClosing += OnFormClosing;
        UpdateInteractiveState();
    }

    private static TextBox CreatePathBox(string accessibleName) => new()
    {
        ReadOnly = true,
        BackColor = UiTheme.Surface,
        ForeColor = UiTheme.Ink,
        Font = UiTheme.Ui(10f),
        BorderStyle = BorderStyle.None,
        AutoSize = false,
        Dock = DockStyle.Fill,
        Margin = new Padding(0, 0, 0, 0),
        ShortcutsEnabled = true,
        TabStop = true,
        AccessibleName = accessibleName,
        AccessibleDescription = "只读；可拖动选择文本并按 Ctrl+C 复制"
    };

    private void OnFormClosing(object? sender, FormClosingEventArgs e)
    {
        if (_busy)
        {
            e.Cancel = true;
            if (!_progressBar.Visible)
                SetStatus("正在处理，完成当前操作后才能退出。", UiTheme.Warning, UiTheme.WarningBg);
        }
    }

    private void OpenTextBatch()
    {
        if (_busy) return;
        using var dialog = new TextBatchForm();
        dialog.ShowDialog(this);
    }

    private void OnFileDragEnter(object? sender, DragEventArgs e)
    {
        if (_busy || e.Data?.GetDataPresent(DataFormats.FileDrop) != true)
        {
            e.Effect = DragDropEffects.None;
            return;
        }
        e.Effect = DragDropEffects.Copy;
        SetInputHighlight(true);
    }

    private void OnFileDragLeave(object? sender, EventArgs e)
    {
        SetInputHighlight(false);
    }

    private void SetInputHighlight(bool active)
    {
        var back = active ? UiTheme.InfoBg : UiTheme.SurfaceSoft;
        _inputBox.BackColor = back;
        _inputShell.BackColor = back;
        _inputShell.BorderColor = active ? Color.FromArgb(112, 174, 192) : UiTheme.Border;
        _inputShell.Invalidate();
    }

    private void OnFileDragDrop(object? sender, DragEventArgs e)
    {
        SetInputHighlight(false);
        if (_busy)
        {
            e.Effect = DragDropEffects.None;
            return;
        }
        string[]? files = e.Data?.GetData(DataFormats.FileDrop) as string[];
        if (files is null || files.Length == 0)
        {
            e.Effect = DragDropEffects.None;
            SetStatus("未检测到可读取的文件。请拖入一个 .json 文件；当前选择未改变。", UiTheme.Warning, UiTheme.WarningBg);
            return;
        }
        if (files.Length != 1)
        {
            e.Effect = DragDropEffects.None;
            SetStatus("一次只能拖入一个 JSON 文件；当前选择未改变。", UiTheme.Warning, UiTheme.WarningBg);
            return;
        }
        string file = files[0];
        if (!File.Exists(file))
        {
            e.Effect = DragDropEffects.None;
            SetStatus("拖入的项目不是存在的文件（不接受文件夹）。请拖入一个 .json 文件；当前选择未改变。", UiTheme.Warning, UiTheme.WarningBg);
            return;
        }
        if (!string.Equals(Path.GetExtension(file), ".json", StringComparison.OrdinalIgnoreCase))
        {
            e.Effect = DragDropEffects.None;
            SetStatus("仅支持拖入 .json 文件；当前选择未改变。", UiTheme.Warning, UiTheme.WarningBg);
            return;
        }
        e.Effect = DragDropEffects.Copy;
        SelectFile(file);
    }

    private void ChooseFile()
    {
        if (_busy) return;
        using var dialog = new OpenFileDialog
        {
            Title = "选择待处理的 JSON 文件",
            Filter = "JSON 文件 (*.json)|*.json",
            CheckFileExists = true,
            CheckPathExists = true,
            Multiselect = false,
            RestoreDirectory = true,
            DereferenceLinks = false
        };
        if (!string.IsNullOrEmpty(_inputPath))
        {
            try
            {
                string? dir = Path.GetDirectoryName(_inputPath);
                if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir)) dialog.InitialDirectory = dir;
                string? name = Path.GetFileName(_inputPath);
                if (!string.IsNullOrEmpty(name)) dialog.FileName = name;
            }
            catch { /* 起始目录只是便利，不影响选择。 */ }
        }
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        SelectFile(dialog.FileName);
    }

    private void SelectFile(string path)
    {
        string full;
        string output;
        try
        {
            full = Path.GetFullPath(path);
            if (!File.Exists(full)) throw new FileNotFoundException("文件不存在。");
            if (!string.Equals(Path.GetExtension(full), ".json", StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("仅支持 .json 文件。");
            output = JsonPostProcessor.BuildOutputPath(full);
        }
        catch (Exception ex)
        {
            SetStatus("无法使用所选路径：" + ex.Message, UiTheme.Error, UiTheme.ErrorBg);
            return;
        }

        _prepared = null;
        _lastExportPath = null;
        _inputPath = full;
        _outputPath = output;
        _inputBox.Text = full;
        _outputBox.Text = output;
        _tips.SetToolTip(_inputBox, full);
        _tips.SetToolTip(_outputBox, output);
        RefreshOverwriteHint();
        UpdateInteractiveState();
        SetStatus("已载入文件：请点击“修改门板名称”查看筛选结果并确认。", UiTheme.Accent, UiTheme.InfoBg);
        _renameButton.Focus();
    }

    private void RefreshOverwriteHint()
    {
        if (string.IsNullOrEmpty(_outputPath))
        {
            _hintLabel.Visible = false;
            _hintLabel.Text = string.Empty;
            return;
        }
        bool exists = false;
        try { exists = File.Exists(_outputPath); } catch { }
        _hintLabel.Visible = true;
        if (exists)
        {
            _hintLabel.Text = "⚠ 默认导出位置已有同名文件：导出时将确认是否覆盖。";
            _hintLabel.ForeColor = UiTheme.Warning;
            _hintLabel.BackColor = UiTheme.WarningBg;
        }
        else
        {
            _hintLabel.Text = "默认导出到此处；导出时可选择其他保存位置。";
            _hintLabel.ForeColor = UiTheme.Success;
            _hintLabel.BackColor = UiTheme.SuccessBg;
        }
    }

    private void SetStatus(string text, Color foreground, Color background)
    {
        _statusLabel.Text = text;
        _statusLabel.ForeColor = foreground;
        _statusDot.ForeColor = foreground;
        _statusPanel.BackColor = background;
    }

    private async Task ModifyNamesAsync()
    {
        if (_busy || string.IsNullOrEmpty(_inputPath)) return;
        string inputPath = _inputPath;

        // 点击“修改门板名称”后直接只读筛选，随后弹确认报告。
        _busy = true;
        _busyAction = BusyAction.Modifying;
        UpdateInteractiveState();
        SetStatus("正在筛选门板（只读，不写文件）…", UiTheme.Accent, UiTheme.InfoBg);

        ScreeningResult? screening = null;
        ProcessingException? screenError = null;
        try
        {
            screening = await Task.Run(() => JsonPostProcessor.ScreenFile(inputPath));
        }
        catch (ProcessingException ex) { screenError = ex; }
        catch (Exception ex)
        {
            screenError = new ProcessingException("程序异常", "发生未预期错误，筛选已停止，未修改、未写入任何文件。\r\n" + ex.Message,
                filePath: inputPath, innerException: ex);
        }

        if (screening is null)
        {
            ProcessingException failure = screenError ?? new ProcessingException("程序异常", "发生未预期错误，筛选已停止，未修改、未写入任何文件。", filePath: inputPath);
            SetStatus("筛选已停止", UiTheme.Error, UiTheme.ErrorBg);
            try
            {
                using var err = new ErrorDialog(failure, inputPath, _outputPath);
                err.ShowDialog(this);
            }
            finally
            {
                _busy = false;
                _busyAction = BusyAction.None;
                UpdateInteractiveState();
                RefreshOverwriteHint();
                SetStatus(_prepared is not null
                    ? "筛选已停止：未修改、未写入任何文件。之前完成的待导出结果仍保留。"
                    : "筛选已停止：未修改、未写入任何文件。可检查文件后重新点击“修改门板名称”。",
                    UiTheme.Ink, UiTheme.InfoBg);
                if (_exportButton.Enabled) _exportButton.Focus(); else _renameButton.Focus();
            }
            return;
        }

        // 只读筛选完成：先弹“筛选报告 — 待确认修改”，用户点“确认修改”才继续。
        SetStatus("筛选完成：请核对筛选报告并点击“确认修改”。", UiTheme.Accent, UiTheme.InfoBg);
        bool confirmed = false;
        try
        {
            using var preview = new ScreeningReportForm(screening);
            confirmed = preview.ShowDialog(this) == DialogResult.OK;
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "筛选已完成，但筛选报告窗口显示异常：\r\n" + ex.Message,
                "筛选报告显示异常", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            confirmed = false;
        }

        if (!confirmed)
        {
            _busy = false;
            _busyAction = BusyAction.None;
            UpdateInteractiveState();
            if (_prepared is not null)
            {
                SetStatus("已取消本次修改：之前完成的待导出结果仍保留，可继续点击“导出后处理文件”。", UiTheme.Accent, UiTheme.InfoBg);
                _exportButton.Focus();
            }
            else
            {
                SetStatus("已取消修改：未修改、未写入任何文件。", UiTheme.Ink, UiTheme.InfoBg);
                _renameButton.Focus();
            }
            return;
        }

        // 已确认：旧待导出结果被新的修改替代；本步只在内存生成并复核，不写盘。
        _prepared = null;
        _lastExportPath = null;
        UpdateInteractiveState();
        SetStatus("正在确认并修改门板名称（在内存中生成、复核，不写入文件）…", UiTheme.Accent, UiTheme.InfoBg);

        PreparedModification? prepared = null;
        ProcessingException? prepareError = null;
        try
        {
            prepared = await Task.Run(() => JsonPostProcessor.PrepareModification(inputPath, expectedInputSha256: screening.InputSha256));
        }
        catch (ProcessingException ex) { prepareError = ex; }
        catch (Exception ex)
        {
            prepareError = new ProcessingException("程序异常", "发生未预期错误，修改已停止，未修改、未写入任何文件。\r\n" + ex.Message,
                filePath: inputPath, innerException: ex);
        }

        if (prepared is not null)
        {
            _prepared = prepared;
            _outputPath = prepared.DefaultOutputPath;
            _outputBox.Text = _outputPath;
            _tips.SetToolTip(_outputBox, _outputPath);
            RefreshOverwriteHint();
            SetStatus("修改完成（尚未导出）：正在显示修改报告。", UiTheme.Success, UiTheme.SuccessBg);
            try
            {
                using var report = new ReportForm(prepared);
                report.ShowDialog(this);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "修改已完成，但修改报告窗口显示异常：\r\n" + ex.Message,
                    "修改报告显示异常", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            finally
            {
                _busy = false;
                _busyAction = BusyAction.None;
                UpdateInteractiveState();
                RefreshOverwriteHint();
                if (ReferenceEquals(_prepared, prepared))
                    SetStatus("修改完成（尚未导出）：请点击“导出后处理文件”选择保存位置。", UiTheme.Success, UiTheme.SuccessBg);
                if (_exportButton.Enabled) _exportButton.Focus(); else _renameButton.Focus();
            }
        }
        else
        {
            _prepared = null;
            ProcessingException failure = prepareError ?? new ProcessingException("程序异常", "发生未预期错误，修改已停止，未修改、未写入任何文件。", filePath: inputPath);
            SetStatus("修改已停止", UiTheme.Error, UiTheme.ErrorBg);
            try
            {
                using var err = new ErrorDialog(failure, inputPath, _outputPath);
                err.ShowDialog(this);
            }
            finally
            {
                _busy = false;
                _busyAction = BusyAction.None;
                UpdateInteractiveState();
                RefreshOverwriteHint();
                SetStatus("修改已停止：未修改、未写入任何文件。可检查输入后重新点击“修改门板名称”。", UiTheme.Ink, UiTheme.InfoBg);
                _renameButton.Focus();
            }
        }
    }

    private async Task ExportAsync()
    {
        if (_busy || _prepared is null || string.IsNullOrEmpty(_inputPath)) return;
        PreparedModification prepared = _prepared;
        if (!string.Equals(prepared.InputPath, _inputPath, StringComparison.OrdinalIgnoreCase))
        {
            _prepared = null;
            UpdateInteractiveState();
            SetStatus("待导出结果与当前文件不匹配，请重新点击“修改门板名称”。", UiTheme.Warning, UiTheme.WarningBg);
            return;
        }

        string seed = _lastExportPath ?? prepared.DefaultOutputPath;
        using var dialog = new SaveFileDialog
        {
            Title = "导出后处理文件",
            Filter = "JSON 文件 (*.json)|*.json",
            FilterIndex = 1,
            DefaultExt = "json",
            AddExtension = true,
            OverwritePrompt = false, // 先拦截输入原文件选择，再自行确认是否覆盖已有目标。
            CheckPathExists = true,
            RestoreDirectory = true,
            DereferenceLinks = false
        };
        try
        {
            string? dir = Path.GetDirectoryName(seed);
            if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir)) dialog.InitialDirectory = dir;
            string? name = Path.GetFileName(seed);
            if (!string.IsNullOrEmpty(name)) dialog.FileName = name;
        }
        catch { /* 起始目录只是便利，仍可另选路径。 */ }

        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        string fullOutput;
        try { fullOutput = Path.GetFullPath(dialog.FileName); }
        catch (Exception ex)
        {
            MessageBox.Show(this, "导出路径无效：\r\n" + ex.Message, "无法导出", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        if (string.Equals(fullOutput, Path.GetFullPath(prepared.InputPath), StringComparison.OrdinalIgnoreCase))
        {
            MessageBox.Show(this, "导出路径不能是输入的原文件。原文件绝不被修改，请另选文件名或目录。",
                "不能覆盖原文件", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        bool targetExists = File.Exists(fullOutput);
        if (targetExists)
        {
            var answer = MessageBox.Show(this,
                "目标文件已存在，导出将覆盖它：\r\n" + fullOutput + "\r\n\r\n是否继续？",
                "确认覆盖导出文件", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2);
            if (answer != DialogResult.Yes)
            {
                SetStatus("已取消导出：待导出结果仍保留。", UiTheme.Ink, UiTheme.InfoBg);
                _exportButton.Focus();
                return;
            }
        }

        _busy = true;
        _busyAction = BusyAction.Exporting;
        UpdateInteractiveState();
        SetStatus("正在导出后处理文件（写入所选路径）…", UiTheme.Accent, UiTheme.InfoBg);

        ProcessingResult? result = null;
        ProcessingException? exportError = null;
        try
        {
            result = await Task.Run(() => JsonPostProcessor.ExportPrepared(prepared, fullOutput, allowOverwrite: targetExists));
        }
        catch (ProcessingException ex) { exportError = ex; }
        catch (Exception ex)
        {
            exportError = new ProcessingException("程序异常", "发生未预期错误，导出已停止；请核对目标文件的提交状态。\r\n" + ex.Message,
                filePath: fullOutput, innerException: ex, commitStateUnknown: true);
        }

        _busy = false;
        _busyAction = BusyAction.None;
        UpdateInteractiveState();

        if (result is not null)
        {
            _lastExportPath = result.OutputPath;
            RefreshOverwriteHint();
            SetStatus("导出成功：" + result.OutputPath + "。可再次导出，或重新修改。", UiTheme.Success, UiTheme.SuccessBg);
            MessageBox.Show(this,
                "后处理文件已导出：\r\n" + result.OutputPath + "\r\n\r\n文件大小：" + prepared.OutputSize + " 字节\r\n" +
                (result.OverwroteExisting ? "已覆盖已有文件。" : "已新建文件。") +
                "\r\n\r\n待导出结果仍保留，可再次点击“导出后处理文件”。",
                "导出成功", MessageBoxButtons.OK, MessageBoxIcon.Information);
            _exportButton.Focus();
        }
        else
        {
            ProcessingException failure = exportError ?? new ProcessingException("导出后处理文件", "发生未预期错误，导出已停止。",
                filePath: fullOutput, commitStateUnknown: true);
            SetStatus("导出未完成", UiTheme.Error, UiTheme.ErrorBg);
            try
            {
                using var err = new ErrorDialog(failure, prepared.InputPath, fullOutput);
                err.ShowDialog(this);
            }
            finally
            {
                RefreshOverwriteHint();
                UpdateInteractiveState();
                SetStatus("导出未完成：已确认的修改结果仍保留，可更换保存位置后再次导出。", UiTheme.Ink, UiTheme.InfoBg);
                _exportButton.Focus();
            }
        }
    }

    private void UpdateInteractiveState()
    {
        bool hasFile = !string.IsNullOrEmpty(_inputPath);
        _selectButton.Enabled = !_busy;
        _exitButton.Enabled = !_busy;
        _textBatchLink.Enabled = !_busy;
        bool renameEnabled = !_busy && hasFile;
        bool exportEnabled = !_busy && hasFile && _prepared is not null;
        _renameButton.Enabled = renameEnabled;
        _exportButton.Enabled = exportEnabled;
        UiTheme.SetPrimaryAvailable(_renameButton, renameEnabled);
        UiTheme.SetPrimaryAvailable(_exportButton, exportEnabled);
        _renameButton.Text = _busy && _busyAction == BusyAction.Modifying ? "修改中…" : "修改门板名称";
        _exportButton.Text = _busy && _busyAction == BusyAction.Exporting ? "导出中…" : "导出后处理文件";
        _progressBar.Visible = _busy;
        AcceptButton = exportEnabled ? _exportButton : renameEnabled ? _renameButton : null;
    }
}
