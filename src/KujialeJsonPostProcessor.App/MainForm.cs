using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;
using KujialeJsonPostProcessor.Core;

namespace KujialeJsonPostProcessor.App;

public sealed class MainForm : Form
{
    private readonly TextBox _inputBox;
    private readonly TextBox _outputBox;
    private readonly Button _selectButton;
    private readonly Button _startButton;
    private readonly Button _exitButton;
    private readonly Label _hintLabel;
    private readonly Panel _statusPanel;
    private readonly Label _statusDot;
    private readonly Label _statusLabel;
    private readonly ProgressBar _progressBar;
    private readonly ToolTip _tips;

    private string? _inputPath;
    private string? _outputPath;
    private bool _busy;

    public MainForm()
    {
        Text = "酷家乐JSON后处理";
        Icon = SystemIcons.Application;
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96F, 96F);
        Font = UiTheme.Ui();
        BackColor = UiTheme.Background;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(960, 560);
        MinimumSize = new Size(820, 520);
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
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 80F));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 54F));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 70F));

        // 标题区
        var header = new Panel { Dock = DockStyle.Fill, BackColor = UiTheme.Header, Margin = Padding.Empty };
        var title = new Label
        {
            AutoSize = true,
            Text = "酷家乐JSON后处理",
            Font = UiTheme.Ui(18f, FontStyle.Bold),
            ForeColor = Color.White,
            BackColor = Color.Transparent,
            Location = new Point(28, 12)
        };
        var subtitle = new Label
        {
            AutoSize = true,
            Text = "按 KMFX 开门方向生成同目录后处理副本 · 原文件不改动",
            Font = UiTheme.Ui(9.5f),
            ForeColor = UiTheme.HeaderSubtle,
            BackColor = Color.Transparent,
            Location = new Point(30, 48)
        };
        header.Controls.Add(title);
        header.Controls.Add(subtitle);
        root.Controls.Add(header, 0, 0);

        // 表单内容
        var content = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 6,
            Padding = new Padding(28, 20, 28, 10),
            BackColor = UiTheme.Background,
            Margin = Padding.Empty,
            AutoScroll = true
        };
        content.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        content.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        content.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        content.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        content.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        content.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        content.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

        var inputLabel = UiTheme.TextLabel("1. 选择待处理的 JSON 文件", UiTheme.Ui(10f, FontStyle.Bold), UiTheme.Ink, 6);
        content.Controls.Add(inputLabel, 0, 0);

        _inputBox = CreatePathBox("输入文件路径");
        _inputBox.Name = "txtInputPath";
        _selectButton = UiTheme.SecondaryButton("选择文件…");
        _selectButton.Name = "btnSelectFile";
        _selectButton.AccessibleName = "选择文件";
        _selectButton.Width = 112;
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
        inputRow.Controls.Add(_inputBox, 0, 0);
        inputRow.Controls.Add(_selectButton, 1, 0);
        content.Controls.Add(inputRow, 0, 1);

        var outputLabel = UiTheme.TextLabel("2. 输出副本（自动生成）", UiTheme.Ui(10f, FontStyle.Bold), UiTheme.Ink, 6);
        outputLabel.Margin = new Padding(0, 18, 0, 6);
        content.Controls.Add(outputLabel, 0, 2);

        _outputBox = CreatePathBox("输出文件路径");
        _outputBox.Name = "txtOutputPath";
        content.Controls.Add(_outputBox, 0, 3);

        _hintLabel = new Label
        {
            AutoSize = true,
            Visible = false,
            Margin = new Padding(0, 8, 0, 0),
            Padding = new Padding(6, 3, 6, 3),
            Font = UiTheme.Ui(9.5f, FontStyle.Bold),
            BackColor = UiTheme.SuccessBg,
            ForeColor = UiTheme.Success
        };
        _hintLabel.Name = "lblOutputHint";
        content.Controls.Add(_hintLabel, 0, 4);
        root.Controls.Add(content, 0, 1);

        // 状态区
        _statusPanel = new Panel { Dock = DockStyle.Fill, BackColor = UiTheme.InfoBg, Margin = Padding.Empty };
        var statusLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 1,
            Padding = new Padding(24, 0, 24, 0),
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
            Font = UiTheme.Ui(11f),
            ForeColor = UiTheme.Muted,
            BackColor = Color.Transparent,
            Anchor = AnchorStyles.None,
            Margin = new Padding(0, 0, 8, 0)
        };
        _statusLabel = new Label
        {
            AutoSize = true,
            Text = "请选择 JSON 文件",
            Font = UiTheme.Ui(9.5f, FontStyle.Bold),
            ForeColor = UiTheme.Ink,
            BackColor = Color.Transparent,
            Anchor = AnchorStyles.Left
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
        root.Controls.Add(_statusPanel, 0, 2);

        // 操作区
        var footer = new Panel { Dock = DockStyle.Fill, BackColor = UiTheme.Background, Margin = Padding.Empty };
        var footerLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 1,
            Padding = new Padding(26, 8, 26, 16),
            BackColor = Color.Transparent,
            Margin = Padding.Empty
        };
        footerLayout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        footerLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        footerLayout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        footerLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

        _startButton = UiTheme.PrimaryButton("开始处理");
        _startButton.Name = "btnStart";
        _startButton.AccessibleName = "开始处理";
        _startButton.Width = 136;
        _startButton.Height = 40;
        _startButton.Margin = new Padding(0, 0, 0, 0);
        _startButton.Click += async (_, _) => await StartProcessingAsync();

        var footerNote = new Label
        {
            AutoSize = true,
            Text = "只修改命中子部件的 modelName；失败即停止，不产生半成品。",
            Font = UiTheme.Ui(9f),
            ForeColor = UiTheme.Muted,
            BackColor = UiTheme.Background,
            Anchor = AnchorStyles.Left,
            Margin = new Padding(18, 0, 10, 0)
        };

        _exitButton = UiTheme.SecondaryButton("退出");
        _exitButton.Name = "btnExit";
        _exitButton.AccessibleName = "退出";
        _exitButton.Width = 88;
        _exitButton.Height = 40;
        _exitButton.Margin = new Padding(0, 0, 0, 0);
        _exitButton.Click += (_, _) => Close();
        footerLayout.Controls.Add(_startButton, 0, 0);
        footerLayout.Controls.Add(footerNote, 1, 0);
        footerLayout.Controls.Add(_exitButton, 2, 0);
        footer.Controls.Add(footerLayout);
        root.Controls.Add(footer, 0, 3);

        Controls.Add(root);
        AcceptButton = _startButton;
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
        BorderStyle = BorderStyle.FixedSingle,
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
        try
        {
            string full = Path.GetFullPath(path);
            string output = JsonPostProcessor.BuildOutputPath(full);
            _inputPath = full;
            _outputPath = output;
            _inputBox.Text = full;
            _outputBox.Text = output;
            _tips.SetToolTip(_inputBox, full);
            _tips.SetToolTip(_outputBox, output);
            RefreshOverwriteHint();
            _statusLabel.Text = "已选择文件，可以开始处理";
            _statusDot.ForeColor = UiTheme.Accent;
            _statusLabel.ForeColor = UiTheme.Ink;
            _statusPanel.BackColor = UiTheme.InfoBg;
            _startButton.Enabled = true;
            _startButton.Focus();
        }
        catch (Exception ex)
        {
            _inputPath = null;
            _outputPath = null;
            _inputBox.Text = string.Empty;
            _outputBox.Text = string.Empty;
            _tips.SetToolTip(_inputBox, string.Empty);
            _tips.SetToolTip(_outputBox, string.Empty);
            RefreshOverwriteHint();
            SetStatus("无法使用所选路径：" + ex.Message, UiTheme.Error, UiTheme.ErrorBg);
        }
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
            _hintLabel.Text = "⚠ 目标文件已存在：处理成功后覆盖。";
            _hintLabel.ForeColor = UiTheme.Warning;
            _hintLabel.BackColor = UiTheme.WarningBg;
        }
        else
        {
            _hintLabel.Text = "将新建输出文件";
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

    private async Task StartProcessingAsync()
    {
        if (_busy || string.IsNullOrEmpty(_inputPath)) return;
        string inputPath = _inputPath;
        _busy = true;
        _selectButton.Enabled = false;
        _exitButton.Enabled = false;
        _startButton.Enabled = false;
        _startButton.Text = "处理中…";
        _progressBar.Visible = true;
        SetStatus("正在校验并生成副本…", UiTheme.Accent, UiTheme.InfoBg);

        ProcessingResult? result = null;
        ProcessingException? error = null;
        var stopwatch = Stopwatch.StartNew();
        try
        {
            result = await Task.Run(() => JsonPostProcessor.ProcessFile(inputPath));
        }
        catch (ProcessingException ex)
        {
            error = ex;
        }
        catch (Exception ex)
        {
            error = new ProcessingException("程序异常", "发生未预期错误，处理已停止，未修改任何文件。\r\n" + ex.Message,
                filePath: inputPath, innerException: ex);
        }

        _progressBar.Visible = false;
        if (result is not null)
        {
            RefreshOverwriteHint();
            SetStatus("处理成功：副本已提交，正在显示处理报告。", UiTheme.Success, UiTheme.SuccessBg);
            try
            {
                using var report = new ReportForm(result);
                report.ShowDialog(this);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "副本已成功生成，但处理报告窗口显示异常：\r\n" + ex.Message,
                    "处理报告显示异常", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            finally
            {
                _busy = false;
                UpdateInteractiveState();
                SetStatus("就绪，可继续处理或选择其他文件。", UiTheme.Success, UiTheme.InfoBg);
                _startButton.Focus();
            }
        }
        else
        {
            ProcessingException failure = error ?? new ProcessingException("程序异常", "发生未预期错误，处理已停止，未修改任何文件。", filePath: inputPath);
            SetStatus("处理已停止", UiTheme.Error, UiTheme.ErrorBg);
            try
            {
                using var dialog = new ErrorDialog(failure, inputPath, _outputPath);
                dialog.ShowDialog(this);
            }
            finally
            {
                _busy = false;
                UpdateInteractiveState();
                RefreshOverwriteHint();
                SetStatus("就绪：上次处理已停止，可重新选择文件后再次处理。", UiTheme.Ink, UiTheme.InfoBg);
            }
        }
        stopwatch.Stop();
    }

    private void UpdateInteractiveState()
    {
        _selectButton.Enabled = !_busy;
        _exitButton.Enabled = !_busy;
        _startButton.Enabled = !_busy && !string.IsNullOrEmpty(_inputPath);
        _startButton.Text = _busy ? "处理中…" : "开始处理";
        _progressBar.Visible = _busy;
    }
}