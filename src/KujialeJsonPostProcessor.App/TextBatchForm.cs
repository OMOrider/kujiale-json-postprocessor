using System.Drawing;
using System.Windows.Forms;
using KujialeJsonPostProcessor.Core;

namespace KujialeJsonPostProcessor.App;

/// <summary>独立于文件门板流程的粘贴 JSON 文本材质修正窗口；结果只驻留内存。</summary>
public sealed class TextBatchForm : Form
{
    private readonly TextBox _inputBox;
    private readonly TextBox _outputBox;
    private readonly Button _processButton;
    private readonly Button _copyButton;
    private readonly Button _closeButton;
    private readonly Label _statusLabel;
    private readonly RoundedPanel _statusPanel;
    private readonly Func<string, MaterialTextProcessResult> _processor;
    private readonly Action<string> _copyText;
    private string? _resultText;
    private bool _busy;
    private int _inputVersion;

    public TextBatchForm()
        : this(MaterialTextProcessor.Process, text => Clipboard.SetText(text, TextDataFormat.UnicodeText))
    {
    }

    internal TextBatchForm(Func<string, MaterialTextProcessResult> processor, Action<string> copyText)
    {
        ArgumentNullException.ThrowIfNull(processor);
        ArgumentNullException.ThrowIfNull(copyText);
        _processor = processor;
        _copyText = copyText;

        Text = "粘贴 JSON · 修正材质字段";
        Icon = SystemIcons.Application;
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96F, 96F);
        Font = UiTheme.Ui();
        BackColor = UiTheme.Background;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(1100, 780);
        MinimumSize = new Size(900, 620);
        ShowInTaskbar = false;
        MinimizeBox = false;
        KeyPreview = true;
        DoubleBuffered = true;

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            Margin = Padding.Empty,
            Padding = Padding.Empty,
            BackColor = UiTheme.Background
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 88F));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 78F));

        var header = new GradientPanel
        {
            Dock = DockStyle.Fill,
            GradientStart = UiTheme.Header,
            GradientEnd = UiTheme.HeaderEnd,
            Margin = Padding.Empty
        };
        UiTheme.PaintHeaderArt(header, Color.FromArgb(52, 190, 190));
        header.Controls.Add(new Label
        {
            AutoSize = true,
            Text = "粘贴 JSON · 修正材质字段",
            Font = UiTheme.Ui(20f, FontStyle.Bold),
            ForeColor = Color.White,
            BackColor = Color.Transparent,
            Location = new Point(27, 12),
            UseMnemonic = false
        });
        header.Controls.Add(new Label
        {
            AutoSize = true,
            Text = "仅在内存中替换材质三元组 · 其余原文保持不变 · 不写文件",
            Font = UiTheme.Ui(9.5f),
            ForeColor = UiTheme.HeaderSubtle,
            BackColor = Color.Transparent,
            Location = new Point(30, 54),
            UseMnemonic = false
        });
        root.Controls.Add(header, 0, 0);

        var body = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = UiTheme.Background,
            Padding = new Padding(24, 14, 24, 10),
            Margin = Padding.Empty
        };
        var content = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 5,
            Margin = Padding.Empty,
            Padding = Padding.Empty,
            BackColor = UiTheme.Background
        };
        content.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        content.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        content.RowStyles.Add(new RowStyle(SizeType.Percent, 50F));
        content.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        content.RowStyles.Add(new RowStyle(SizeType.Percent, 50F));
        content.RowStyles.Add(new RowStyle(SizeType.Absolute, 64F));

        var inputLabel = UiTheme.TextLabel("1. 粘贴处理前的 JSON 文本（可编辑）", UiTheme.Ui(10.5f, FontStyle.Bold), UiTheme.Ink, 6);
        inputLabel.Name = "lblMaterialInput";
        content.Controls.Add(inputLabel, 0, 0);

        _inputBox = new TextBox
        {
            Name = "txtMaterialInput",
            AccessibleName = "待处理的 JSON 文本",
            AccessibleDescription = "多行 JSON 文本；可粘贴、编辑；处理仅在本软件内存中进行",
            Multiline = true,
            WordWrap = false,
            ScrollBars = ScrollBars.Both,
            AcceptsReturn = true,
            AcceptsTab = true,
            MaxLength = 0,
            BorderStyle = BorderStyle.None,
            Dock = DockStyle.Fill,
            Font = new Font(FontFamily.GenericMonospace, 9.5f),
            BackColor = UiTheme.Surface,
            ForeColor = UiTheme.Ink,
            ShortcutsEnabled = true,
            PlaceholderText = "在这里粘贴处理前的 JSON 文本（Ctrl+V）",
            Margin = Padding.Empty
        };
        _inputBox.TextChanged += OnInputTextChanged;
        var inputShell = MakeTextShell();
        inputShell.Controls.Add(_inputBox);
        content.Controls.Add(inputShell, 0, 1);

        var outputLabel = UiTheme.TextLabel("2. 修正结果（只读）", UiTheme.Ui(10.5f, FontStyle.Bold), UiTheme.Ink, 6);
        outputLabel.Margin = new Padding(0, 12, 0, 6);
        outputLabel.Name = "lblMaterialOutput";
        content.Controls.Add(outputLabel, 0, 2);

        _outputBox = new TextBox
        {
            Name = "txtMaterialOutput",
            AccessibleName = "材质修正结果",
            AccessibleDescription = "只读结果文本；点击“复制结果”后才会写入系统剪贴板",
            Multiline = true,
            WordWrap = false,
            ScrollBars = ScrollBars.Both,
            AcceptsReturn = true,
            AcceptsTab = true,
            MaxLength = 0,
            ReadOnly = true,
            BorderStyle = BorderStyle.None,
            Dock = DockStyle.Fill,
            Font = new Font(FontFamily.GenericMonospace, 9.5f),
            BackColor = UiTheme.SurfaceSoft,
            ForeColor = UiTheme.Ink,
            ShortcutsEnabled = true,
            TabStop = true,
            PlaceholderText = "点击“修正材质字段”后，结果会显示在这里。",
            Margin = Padding.Empty
        };
        var outputShell = MakeTextShell();
        outputShell.Controls.Add(_outputBox);
        content.Controls.Add(outputShell, 0, 3);

        _statusPanel = new RoundedPanel
        {
            Name = "panelMaterialStatus",
            Dock = DockStyle.Fill,
            BackColor = UiTheme.InfoBg,
            BorderColor = Color.FromArgb(206, 224, 236),
            BorderWidth = 1f,
            CornerRadius = 12,
            Margin = new Padding(0, 10, 0, 0)
        };
        _statusLabel = new Label
        {
            Name = "lblMaterialStatus",
            AccessibleName = "材质修正状态",
            Dock = DockStyle.Fill,
            AutoSize = false,
            TextAlign = ContentAlignment.MiddleLeft,
            Font = UiTheme.Ui(9.25f, FontStyle.Bold),
            ForeColor = UiTheme.Ink,
            BackColor = UiTheme.InfoBg,
            Padding = new Padding(14, 0, 12, 0),
            UseMnemonic = false
        };
        _statusPanel.Controls.Add(_statusLabel);
        content.Controls.Add(_statusPanel, 0, 4);
        body.Controls.Add(content);
        root.Controls.Add(body, 0, 1);

        var footer = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = UiTheme.Surface,
            Margin = Padding.Empty
        };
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
            Padding = new Padding(24, 15, 24, 15),
            BackColor = Color.Transparent,
            Margin = Padding.Empty
        };
        footerLayout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        footerLayout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        footerLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        footerLayout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        footerLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

        _processButton = UiTheme.PrimaryButton("修正材质字段");
        _processButton.Name = "btnProcessMaterialText";
        _processButton.AccessibleName = "修正材质字段";
        _processButton.Width = 168;
        _processButton.Height = 44;
        _processButton.Margin = Padding.Empty;
        _processButton.Click += async (_, _) => await ProcessMaterialAsync();

        _copyButton = UiTheme.SecondaryButton("复制结果");
        _copyButton.Name = "btnCopyMaterialResult";
        _copyButton.AccessibleName = "复制结果";
        _copyButton.Width = 120;
        _copyButton.Height = 44;
        _copyButton.Margin = new Padding(10, 0, 0, 0);
        _copyButton.Click += (_, _) => CopyResult();

        var footerNote = new Label
        {
            AutoSize = true,
            Text = "仅内存处理；只有点击“复制结果”才会写入剪贴板。",
            Font = UiTheme.Ui(9f),
            ForeColor = UiTheme.Muted,
            BackColor = Color.Transparent,
            Anchor = AnchorStyles.Left,
            Margin = new Padding(18, 0, 12, 0),
            UseMnemonic = false
        };

        _closeButton = UiTheme.SecondaryButton("关闭");
        _closeButton.Name = "btnCloseTextBatch";
        _closeButton.AccessibleName = "关闭文本材质修正";
        _closeButton.Width = 88;
        _closeButton.Height = 44;
        _closeButton.Margin = new Padding(10, 0, 0, 0);
        _closeButton.Click += (_, _) => Close();

        footerLayout.Controls.Add(_processButton, 0, 0);
        footerLayout.Controls.Add(_copyButton, 1, 0);
        footerLayout.Controls.Add(footerNote, 2, 0);
        footerLayout.Controls.Add(_closeButton, 3, 0);
        footer.Controls.Add(footerLayout);
        root.Controls.Add(footer, 0, 2);

        Controls.Add(root);
        AcceptButton = _processButton;
        CancelButton = _closeButton;
        Shown += (_, _) => _inputBox.Focus();
        FormClosing += HandleTextFormClosing;
        UpdateInteractiveState();
        SetStatus("请粘贴处理前的 JSON 文本，再点击“修正材质字段”。", UiTheme.Ink, UiTheme.InfoBg);
    }

    internal string? ResultText => _resultText;
    internal bool IsBusy => _busy;

    private static RoundedPanel MakeTextShell() => new()
    {
        Dock = DockStyle.Fill,
        BackColor = UiTheme.Surface,
        BorderColor = UiTheme.Border,
        BorderWidth = 1f,
        CornerRadius = 12,
        Padding = new Padding(8, 6, 4, 6),
        Margin = Padding.Empty
    };

    private void OnInputTextChanged(object? sender, EventArgs e)
    {
        _inputVersion++;
        _resultText = null;
        _outputBox.Clear();
        if (!_busy)
        {
            SetStatus(string.IsNullOrWhiteSpace(_inputBox.Text)
                    ? "请粘贴处理前的 JSON 文本，再点击“修正材质字段”。"
                    : "输入已修改，请点击“修正材质字段”重新处理。",
                UiTheme.Ink, UiTheme.InfoBg);
        }
        UpdateInteractiveState();
    }

    internal async Task ProcessMaterialAsync()
    {
        if (_busy) return;
        string snapshot = _inputBox.Text;
        if (string.IsNullOrWhiteSpace(snapshot))
        {
            _resultText = null;
            _outputBox.Clear();
            SetStatus("请先粘贴非空的 JSON 文本。", UiTheme.Warning, UiTheme.WarningBg);
            UpdateInteractiveState();
            return;
        }

        int version = _inputVersion;
        _busy = true;
        _resultText = null;
        _outputBox.Clear();
        SetStatus("正在内存中解析并修正材质字段…", UiTheme.Ink, UiTheme.InfoBg);
        UpdateInteractiveState();

        try
        {
            MaterialTextProcessResult result = await Task.Run(() => _processor(snapshot));
            if (IsDisposed) return;
            if (result is null || result.OutputText is null)
                throw new InvalidOperationException("处理器未返回有效结果。");

            if (version != _inputVersion || !string.Equals(snapshot, _inputBox.Text, StringComparison.Ordinal))
            {
                _resultText = null;
                _outputBox.Clear();
                SetStatus("输入在处理期间发生变化，本次结果已丢弃；请重新点击“修正材质字段”。", UiTheme.Warning, UiTheme.WarningBg);
                return;
            }

            _resultText = result.OutputText;
            _outputBox.Text = result.OutputText;
            if (result.ModifiedGroupCount > 0)
            {
                SetStatus($"已修正 {result.ModifiedGroupCount} 组 / {result.ModifiedStringCount} 个字符串，仅在内存，尚未复制。", UiTheme.Success, UiTheme.SuccessBg);
            }
            else
            {
                SetStatus("未发现需修正的旧材质字段，无需修改；输出与输入一致，尚未复制。", UiTheme.Ink, UiTheme.InfoBg);
            }
        }
        catch (ProcessingException ex)
        {
            if (!IsDisposed)
            {
                _resultText = null;
                _outputBox.Clear();
                if (HasInputChangedSince(version, snapshot))
                {
                    SetStatus("输入在处理期间发生变化，本次结果已丢弃；请重新点击“修正材质字段”。", UiTheme.Warning, UiTheme.WarningBg);
                }
                else
                {
                    SetStatus($"修正失败（{ex.Stage}）：{ex.Message} 已清空旧结果；输入文本未被修改。", UiTheme.Error, UiTheme.ErrorBg);
                }
            }
        }
        catch (Exception ex)
        {
            if (!IsDisposed)
            {
                _resultText = null;
                _outputBox.Clear();
                if (HasInputChangedSince(version, snapshot))
                {
                    SetStatus("输入在处理期间发生变化，本次结果已丢弃；请重新点击“修正材质字段”。", UiTheme.Warning, UiTheme.WarningBg);
                }
                else
                {
                    SetStatus("修正失败：" + ex.Message + " 已清空旧结果；输入文本未被修改。", UiTheme.Error, UiTheme.ErrorBg);
                }
            }
        }
        finally
        {
            if (!IsDisposed)
            {
                _busy = false;
                UpdateInteractiveState();
            }
        }
    }

    internal void CopyResult()
    {
        if (_busy || _resultText is null) return;
        try
        {
            _copyText(_resultText);
            SetStatus($"已复制修正结果（{_resultText.Length} 个字符）到剪贴板。", UiTheme.Success, UiTheme.SuccessBg);
        }
        catch (Exception ex)
        {
            // 复制失败不清掉有效结果，用户可处理剪贴板占用后重试。
            SetStatus("复制失败：" + ex.Message + " 结果仍保留，可再次点击“复制结果”。", UiTheme.Error, UiTheme.ErrorBg);
        }
    }

    private void HandleTextFormClosing(object? sender, FormClosingEventArgs e)
    {
        if (!_busy) return;
        e.Cancel = true;
        SetStatus("正在处理，完成当前操作后才能关闭窗口。", UiTheme.Warning, UiTheme.WarningBg);
    }

    private bool HasInputChangedSince(int version, string snapshot) =>
        version != _inputVersion || !string.Equals(snapshot, _inputBox.Text, StringComparison.Ordinal);

    private void SetStatus(string text, Color foreground, Color background)
    {
        _statusLabel.Text = text;
        _statusLabel.ForeColor = foreground;
        _statusLabel.BackColor = background;
        _statusPanel.BackColor = background;
        _statusLabel.AccessibleDescription = text;
    }

    private void UpdateInteractiveState()
    {
        bool hasInput = !string.IsNullOrWhiteSpace(_inputBox.Text);
        bool processEnabled = !_busy && hasInput;
        bool copyEnabled = !_busy && _resultText is not null;
        _processButton.Enabled = processEnabled;
        UiTheme.SetPrimaryAvailable(_processButton, processEnabled);
        _copyButton.Enabled = copyEnabled;
        _closeButton.Enabled = !_busy;
        _inputBox.Enabled = !_busy;
        _processButton.Text = _busy ? "正在处理…" : "修正材质字段";
    }
}
