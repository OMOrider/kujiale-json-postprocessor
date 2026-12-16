using System.Drawing;
using System.Windows.Forms;
using KujialeJsonPostProcessor.Core;

namespace KujialeJsonPostProcessor.App;

public sealed class MainForm : Form
{
    private readonly TextBox _inputBox;
    private readonly TextBox _outputBox;
    private readonly Button _selectButton;
    private readonly Button _screenButton;
    private readonly Button _renameButton;
    private readonly Button _exitButton;
    private readonly Label _hintLabel;
    private readonly Panel _statusPanel;
    private readonly Label _statusDot;
    private readonly Label _statusLabel;
    private readonly ProgressBar _progressBar;
    private readonly ToolTip _tips;

    private string? _inputPath;
    private string? _outputPath;
    private ScreeningResult? _screening;
    private bool _busy;

    private enum BusyAction { None, Screening, Modifying }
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
            Text = "拖入或选择 JSON → ① 筛选门板 → ② 修改门板名称 · 原文件不改动",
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

        var inputLabel = UiTheme.TextLabel("1. 选择或拖入待处理的 JSON 文件", UiTheme.Ui(10f, FontStyle.Bold), UiTheme.Ink, 6);
        content.Controls.Add(inputLabel, 0, 0);

        _inputBox = CreatePathBox("输入文件路径");
        _inputBox.Name = "txtInputPath";
        _inputBox.PlaceholderText = "可直接把 .json 文件拖到此栏，或点击右侧“选择文件…”";
        _inputBox.AccessibleDescription = "可直接把 .json 文件拖到此栏；只读，可拖动选择文本并按 Ctrl+C 复制";
        _inputBox.AllowDrop = true;
        _inputBox.DragEnter += OnFileDragEnter;
        _inputBox.DragLeave += OnFileDragLeave;
        _inputBox.DragDrop += OnFileDragDrop;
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

        var outputLabel = UiTheme.TextLabel("输出副本（修改门板名称时自动生成）", UiTheme.Ui(10f, FontStyle.Bold), UiTheme.Ink, 6);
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
            Text = "请选择或拖入 JSON 文件",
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
            ColumnCount = 4,
            RowCount = 1,
            Padding = new Padding(26, 8, 26, 16),
            BackColor = Color.Transparent,
            Margin = Padding.Empty
        };
        footerLayout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        footerLayout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        footerLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        footerLayout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        footerLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

        _screenButton = UiTheme.PrimaryButton("筛选门板");
        _screenButton.Name = "btnScreenDoors";
        _screenButton.AccessibleName = "筛选门板";
        _screenButton.Width = 128;
        _screenButton.Height = 40;
        _screenButton.Margin = new Padding(0, 0, 0, 0);
        _screenButton.Click += async (_, _) => await ScreenDoorsAsync();

        _renameButton = UiTheme.PrimaryButton("修改门板名称");
        _renameButton.Name = "btnRenameDoors";
        _renameButton.AccessibleName = "修改门板名称";
        _renameButton.Width = 170;
        _renameButton.Height = 40;
        _renameButton.Margin = new Padding(8, 0, 0, 0);
        _renameButton.Click += async (_, _) => await ModifyNamesAsync();

        var footerNote = new Label
        {
            AutoSize = true,
            Text = "① 筛选门板（只读预览） → ② 修改门板名称（写入副本）；失败即停止。",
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
        footerLayout.Controls.Add(_screenButton, 0, 0);
        footerLayout.Controls.Add(_renameButton, 1, 0);
        footerLayout.Controls.Add(footerNote, 2, 0);
        footerLayout.Controls.Add(_exitButton, 3, 0);
        footer.Controls.Add(footerLayout);
        root.Controls.Add(footer, 0, 3);

        Controls.Add(root);
        AllowDrop = true;
        DragEnter += OnFileDragEnter;
        DragLeave += OnFileDragLeave;
        DragDrop += OnFileDragDrop;
        AcceptButton = _screenButton;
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

    private void OnFileDragEnter(object? sender, DragEventArgs e)
    {
        if (_busy || e.Data?.GetDataPresent(DataFormats.FileDrop) != true)
        {
            e.Effect = DragDropEffects.None;
            return;
        }
        e.Effect = DragDropEffects.Copy;
        _inputBox.BackColor = UiTheme.InfoBg;
    }

    private void OnFileDragLeave(object? sender, EventArgs e)
    {
        _inputBox.BackColor = UiTheme.Surface;
    }

    private void OnFileDragDrop(object? sender, DragEventArgs e)
    {
        _inputBox.BackColor = UiTheme.Surface;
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
        try
        {
            string full = Path.GetFullPath(path);
            if (!File.Exists(full)) throw new FileNotFoundException("文件不存在。");
            if (!string.Equals(Path.GetExtension(full), ".json", StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("仅支持 .json 文件。");
            string output = JsonPostProcessor.BuildOutputPath(full);
            _screening = null;
            _inputPath = full;
            _outputPath = output;
            _inputBox.Text = full;
            _outputBox.Text = output;
            _tips.SetToolTip(_inputBox, full);
            _tips.SetToolTip(_outputBox, output);
            RefreshOverwriteHint();
            UpdateInteractiveState();
            SetStatus("已载入文件：请先点击“筛选门板”查看目标门板。", UiTheme.Accent, UiTheme.InfoBg);
            _screenButton.Focus();
        }
        catch (Exception ex)
        {
            _screening = null;
            _inputPath = null;
            _outputPath = null;
            _inputBox.Text = string.Empty;
            _outputBox.Text = string.Empty;
            _tips.SetToolTip(_inputBox, string.Empty);
            _tips.SetToolTip(_outputBox, string.Empty);
            RefreshOverwriteHint();
            UpdateInteractiveState();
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
            _hintLabel.Text = "⚠ 目标文件已存在：修改成功后覆盖。";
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

    private async Task ScreenDoorsAsync()
    {
        if (_busy || string.IsNullOrEmpty(_inputPath)) return;
        string inputPath = _inputPath;
        _screening = null;
        _busy = true;
        _busyAction = BusyAction.Screening;
        UpdateInteractiveState();
        SetStatus("正在筛选门板（只读，不写入文件）…", UiTheme.Accent, UiTheme.InfoBg);

        ScreeningResult? screening = null;
        ProcessingException? error = null;
        try
        {
            screening = await Task.Run(() => JsonPostProcessor.ScreenFile(inputPath));
        }
        catch (ProcessingException ex)
        {
            error = ex;
        }
        catch (Exception ex)
        {
            error = new ProcessingException("程序异常", "发生未预期错误，筛选已停止，未写入任何文件。\r\n" + ex.Message,
                filePath: inputPath, innerException: ex);
        }

        if (screening is not null)
        {
            _screening = screening;
            SetStatus("筛选完成：正在显示筛选报告（尚未写入文件）。", UiTheme.Accent, UiTheme.InfoBg);
            try
            {
                using var preview = new ScreeningReportForm(screening);
                preview.ShowDialog(this);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "筛选已完成，但筛选报告窗口显示异常：\r\n" + ex.Message,
                    "筛选报告显示异常", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            finally
            {
                _busy = false;
                _busyAction = BusyAction.None;
                UpdateInteractiveState();
                if (ReferenceEquals(_screening, screening))
                    SetStatus("筛选完成：" + screening.Summary.FinalTargets + " 个目标门板（待改名 " + screening.Summary.Modified +
                        "，名称已符合 " + screening.Summary.AlreadyConforming + "）。核对预览后请点击“修改门板名称”。",
                        UiTheme.Accent, UiTheme.InfoBg);
                _renameButton.Focus();
            }
        }
        else
        {
            ProcessingException failure = error ?? new ProcessingException("程序异常", "发生未预期错误，筛选已停止，未写入任何文件。", filePath: inputPath);
            _screening = null;
            SetStatus("筛选已停止", UiTheme.Error, UiTheme.ErrorBg);
            try
            {
                using var dialog = new ErrorDialog(failure, inputPath, _outputPath);
                dialog.ShowDialog(this);
            }
            finally
            {
                _busy = false;
                _busyAction = BusyAction.None;
                UpdateInteractiveState();
                RefreshOverwriteHint();
                SetStatus("筛选已停止：未写入任何文件。可检查文件后重新筛选。", UiTheme.Ink, UiTheme.InfoBg);
                _screenButton.Focus();
            }
        }
    }

    private async Task ModifyNamesAsync()
    {
        if (_busy || string.IsNullOrEmpty(_inputPath) || _screening is null) return;
        ScreeningResult screening = _screening;
        if (!string.Equals(screening.InputPath, _inputPath, StringComparison.OrdinalIgnoreCase))
        {
            _screening = null;
            UpdateInteractiveState();
            SetStatus("筛选结果与当前文件不匹配，请重新点击“筛选门板”。", UiTheme.Warning, UiTheme.WarningBg);
            return;
        }

        string inputPath = _inputPath;
        _busy = true;
        _busyAction = BusyAction.Modifying;
        UpdateInteractiveState();
        SetStatus("正在修改门板名称并生成后处理副本…", UiTheme.Accent, UiTheme.InfoBg);

        ProcessingResult? result = null;
        ProcessingException? error = null;
        try
        {
            result = await Task.Run(() => JsonPostProcessor.ProcessFile(inputPath, expectedInputSha256: screening.InputSha256));
        }
        catch (ProcessingException ex)
        {
            error = ex;
        }
        catch (Exception ex)
        {
            error = new ProcessingException("程序异常", "发生未预期错误，修改已停止，未修改任何文件。\r\n" + ex.Message,
                filePath: inputPath, innerException: ex);
        }

        if (result is not null)
        {
            _screening = null;
            RefreshOverwriteHint();
            SetStatus("修改成功：副本已提交，正在显示处理报告。", UiTheme.Success, UiTheme.SuccessBg);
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
                _busyAction = BusyAction.None;
                UpdateInteractiveState();
                SetStatus("就绪：可重新筛选并继续处理，或选择其他文件。", UiTheme.Success, UiTheme.InfoBg);
                _screenButton.Focus();
            }
        }
        else
        {
            _screening = null;
            ProcessingException failure = error ?? new ProcessingException("程序异常", "发生未预期错误，修改已停止，未修改任何文件。", filePath: inputPath);
            SetStatus("修改已停止", UiTheme.Error, UiTheme.ErrorBg);
            try
            {
                using var dialog = new ErrorDialog(failure, inputPath, _outputPath);
                dialog.ShowDialog(this);
            }
            finally
            {
                _busy = false;
                _busyAction = BusyAction.None;
                UpdateInteractiveState();
                RefreshOverwriteHint();
                SetStatus("修改已停止：筛选结果已清除，请重新点击“筛选门板”后再试。", UiTheme.Ink, UiTheme.InfoBg);
                _screenButton.Focus();
            }
        }
    }

    private void UpdateInteractiveState()
    {
        bool hasFile = !string.IsNullOrEmpty(_inputPath);
        _selectButton.Enabled = !_busy;
        _exitButton.Enabled = !_busy;
        bool screenEnabled = !_busy && hasFile;
        bool renameEnabled = !_busy && hasFile && _screening is not null;
        _screenButton.Enabled = screenEnabled;
        _renameButton.Enabled = renameEnabled;
        UiTheme.SetPrimaryAvailable(_screenButton, screenEnabled);
        UiTheme.SetPrimaryAvailable(_renameButton, renameEnabled);
        _screenButton.Text = _busy && _busyAction == BusyAction.Screening ? "筛选中…" : "筛选门板";
        _renameButton.Text = _busy && _busyAction == BusyAction.Modifying ? "修改中…" : "修改门板名称";
        _progressBar.Visible = _busy;
        AcceptButton = _renameButton.Enabled ? _renameButton : _screenButton.Enabled ? _screenButton : null;
    }
}
