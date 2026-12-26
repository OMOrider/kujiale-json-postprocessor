using System.Drawing;
using System.Windows.Forms;
using KujialeJsonPostProcessor.Core;

namespace KujialeJsonPostProcessor.App;

/// <summary>“拆单JSON后处理”外壳：只负责品牌头、顶部双导航与窗口级退出，两个工作区各自独立常驻。</summary>
public sealed class MainForm : Form
{
    internal const string ProductTitle = "拆单JSON后处理";

    private readonly DoorRenameWorkspace _doorWorkspace;
    private readonly MaterialTextWorkspace _materialWorkspace;
    private readonly Button _navDoorButton;
    private readonly Button _navMaterialButton;
    private readonly Label _navHintLabel;
    private readonly Button _exitButton;

    private enum WorkspaceArea { DoorRename, MaterialText }
    private WorkspaceArea _activeWorkspace = WorkspaceArea.DoorRename;

    public MainForm() : this(new MaterialTextWorkspace())
    {
    }

    internal MainForm(MaterialTextWorkspace materialWorkspace)
    {
        ArgumentNullException.ThrowIfNull(materialWorkspace);
        _doorWorkspace = new DoorRenameWorkspace();
        _materialWorkspace = materialWorkspace;

        Text = ProductTitle;
        Icon = SystemIcons.Application;
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96F, 96F);
        Font = UiTheme.Ui();
        BackColor = UiTheme.Background;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(1100, 780);
        MinimumSize = new Size(900, 760);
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
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 96F));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 70F));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

        // 中性品牌头：不再只提门板 KMFX 或保留“酷家乐”旧产品名。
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
            Location = new Point(28, 22),
            Size = new Size(54, 54),
            BackColor = Color.FromArgb(31, 143, 137),
            BorderColor = Color.FromArgb(151, 228, 218),
            BorderWidth = 1.4f,
            CornerRadius = 16
        };
        brand.Controls.Add(new Label
        {
            Dock = DockStyle.Fill,
            Text = "拆",
            Font = UiTheme.Ui(22f, FontStyle.Bold),
            ForeColor = Color.White,
            BackColor = Color.Transparent,
            TextAlign = ContentAlignment.MiddleCenter,
            UseMnemonic = false
        });
        var title = new Label
        {
            AutoSize = true,
            Text = ProductTitle,
            Font = UiTheme.Ui(21f, FontStyle.Bold),
            ForeColor = Color.White,
            BackColor = Color.Transparent,
            Location = new Point(99, 16),
            UseMnemonic = false
        };
        var subtitle = new Label
        {
            AutoSize = true,
            Text = "门板改名 · 材质字段修正 · 本地 JSON 处理",
            Font = UiTheme.Ui(9.5f),
            ForeColor = UiTheme.HeaderSubtle,
            BackColor = Color.Transparent,
            Location = new Point(101, 52),
            UseMnemonic = false
        };
        var tag = new RoundedPanel
        {
            Size = new Size(170, 30),
            BackColor = Color.FromArgb(23, 93, 108),
            BorderColor = Color.FromArgb(101, 180, 184),
            BorderWidth = 1f,
            CornerRadius = 15,
            Margin = Padding.Empty
        };
        tag.Controls.Add(new Label
        {
            Dock = DockStyle.Fill,
            Text = "两个独立工作区",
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

        // 顶部导航：两个功能同级，活动项是选中态；全局退出只在这里。
        var navHost = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = UiTheme.Background,
            Padding = new Padding(26, 10, 26, 6),
            Margin = Padding.Empty
        };
        var navBar = new RoundedPanel
        {
            Dock = DockStyle.Fill,
            BackColor = UiTheme.Surface,
            BorderColor = UiTheme.CardBorder,
            BorderWidth = 1f,
            CornerRadius = 14,
            Padding = new Padding(8),
            Margin = Padding.Empty
        };
        var navLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 4,
            RowCount = 1,
            Padding = Padding.Empty,
            Margin = Padding.Empty,
            BackColor = Color.Transparent
        };
        navLayout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        navLayout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        navLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        navLayout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        navLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

        _navDoorButton = CreateNavButton("修改门板名称", "btnNavDoorRename", "切换到修改门板名称");
        _navDoorButton.Click += (_, _) => SwitchWorkspace(WorkspaceArea.DoorRename);
        _navMaterialButton = CreateNavButton("修正材质字段", "btnNavMaterialText", "切换到修正材质字段");
        _navMaterialButton.Click += (_, _) => SwitchWorkspace(WorkspaceArea.MaterialText);

        _navHintLabel = new Label
        {
            Name = "lblWorkspaceHint",
            AccessibleName = "工作区切换提示",
            Dock = DockStyle.Fill,
            AutoSize = false,
            AutoEllipsis = true,
            TextAlign = ContentAlignment.MiddleLeft,
            Font = UiTheme.Ui(9f),
            ForeColor = UiTheme.Muted,
            BackColor = Color.Transparent,
            Padding = new Padding(16, 0, 12, 0),
            Margin = Padding.Empty,
            UseMnemonic = false
        };

        _exitButton = UiTheme.SecondaryButton("退出");
        _exitButton.Name = "btnExit";
        _exitButton.AccessibleName = "退出";
        _exitButton.Width = 88;
        _exitButton.Height = 42;
        _exitButton.Margin = new Padding(8, 0, 0, 0);
        _exitButton.Anchor = AnchorStyles.None;
        _exitButton.Click += (_, _) => Close();

        navLayout.Controls.Add(_navDoorButton, 0, 0);
        navLayout.Controls.Add(_navMaterialButton, 1, 0);
        navLayout.Controls.Add(_navHintLabel, 2, 0);
        navLayout.Controls.Add(_exitButton, 3, 0);
        navBar.Controls.Add(navLayout);
        navHost.Controls.Add(navBar);
        root.Controls.Add(navHost, 0, 1);

        var workspaceHost = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = UiTheme.Background,
            Margin = Padding.Empty
        };
        _doorWorkspace.Dock = DockStyle.Fill;
        _materialWorkspace.Dock = DockStyle.Fill;
        _doorWorkspace.Visible = true;
        _materialWorkspace.Visible = false;
        workspaceHost.Controls.Add(_materialWorkspace);
        workspaceHost.Controls.Add(_doorWorkspace);
        root.Controls.Add(workspaceHost, 0, 2);

        Controls.Add(root);
        Shown += (_, _) => _doorWorkspace.FocusInitial();
        FormClosing += HandleShellFormClosing;
        _doorWorkspace.StateChanged += UpdateShellState;
        _materialWorkspace.StateChanged += UpdateShellState;
        UpdateShellState();
    }

    internal DoorRenameWorkspace DoorWorkspace => _doorWorkspace;
    internal MaterialTextWorkspace MaterialWorkspace => _materialWorkspace;
    internal bool IsBusy => _doorWorkspace.IsBusy || _materialWorkspace.IsBusy;
    internal bool IsDoorWorkspaceActive => _activeWorkspace == WorkspaceArea.DoorRename;

    private static Button CreateNavButton(string text, string name, string accessibleName)
    {
        Button button = UiTheme.SecondaryButton(text);
        button.Name = name;
        button.AccessibleName = accessibleName;
        button.Width = 176;
        button.Height = 42;
        button.Margin = new Padding(0, 0, 10, 0);
        button.Anchor = AnchorStyles.None;
        button.Font = UiTheme.Ui(10f, FontStyle.Bold);
        return button;
    }

    internal void ShowDoorWorkspace() => SwitchWorkspace(WorkspaceArea.DoorRename);
    internal void ShowMaterialWorkspace() => SwitchWorkspace(WorkspaceArea.MaterialText);

    private void SwitchWorkspace(WorkspaceArea target)
    {
        if (IsBusy || _activeWorkspace == target) return;
        _activeWorkspace = target;
        bool showMaterial = target == WorkspaceArea.MaterialText;
        _doorWorkspace.Visible = !showMaterial;
        _materialWorkspace.Visible = showMaterial;
        (showMaterial ? (Control)_materialWorkspace : _doorWorkspace).BringToFront();
        UpdateShellState();
        if (showMaterial) _materialWorkspace.FocusInitial();
        else _doorWorkspace.FocusInitial();
    }

    private void UpdateShellState()
    {
        bool busy = IsBusy;
        _navDoorButton.Enabled = !busy || _activeWorkspace == WorkspaceArea.DoorRename;
        _navMaterialButton.Enabled = !busy || _activeWorkspace == WorkspaceArea.MaterialText;
        _exitButton.Enabled = !busy;
        StyleNavButton(_navDoorButton, _activeWorkspace == WorkspaceArea.DoorRename);
        StyleNavButton(_navMaterialButton, _activeWorkspace == WorkspaceArea.MaterialText);
        _navHintLabel.Text = busy
            ? "正在处理，完成当前操作后才能切换或退出。"
            : "两个独立工作区 · 切换时各自现场保留";
        _navHintLabel.ForeColor = busy ? UiTheme.Warning : UiTheme.Muted;
        AcceptButton = busy
            ? null
            : _activeWorkspace == WorkspaceArea.DoorRename ? _doorWorkspace.DefaultButton : _materialWorkspace.DefaultButton;
    }

    private static void StyleNavButton(Button button, bool active)
    {
        Color back = active ? UiTheme.Header : Color.FromArgb(236, 243, 248);
        button.BackColor = back;
        button.ForeColor = active ? Color.White : UiTheme.Ink;
        button.FlatAppearance.MouseOverBackColor = active ? Color.FromArgb(23, 72, 102) : Color.FromArgb(221, 235, 244);
        button.FlatAppearance.MouseDownBackColor = active ? Color.FromArgb(11, 38, 60) : Color.FromArgb(202, 224, 238);
        button.AccessibleDescription = active ? "当前工作区" : "点击切换到该工作区";
    }

    private void HandleShellFormClosing(object? sender, FormClosingEventArgs e)
    {
        if (!IsBusy) return;
        e.Cancel = true;
        if (_doorWorkspace.IsBusy) _doorWorkspace.WarnBusyClose();
        else _materialWorkspace.WarnBusyClose();
    }
}
