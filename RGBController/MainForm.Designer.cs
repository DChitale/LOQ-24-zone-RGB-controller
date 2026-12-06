namespace RGBController;

partial class MainForm
{
    private readonly System.ComponentModel.IContainer components = new System.ComponentModel.Container();
    private readonly Panel contentPanel = new() { Dock = DockStyle.Fill };
    private readonly FlowLayoutPanel navigation = new() { AutoSize = true, WrapContents = false, Dock = DockStyle.Left };
    private readonly FlowLayoutPanel actions = new() { AutoSize = true, WrapContents = false, Dock = DockStyle.Right };
    private Button backButton = null!;
    private NotifyIcon trayIcon = null!;

    protected override void Dispose(bool disposing)
    {
        if (disposing) components.Dispose();
        base.Dispose(disposing);
    }

    private void InitializeComponent()
    {
        SuspendLayout();
        AutoScaleDimensions = new SizeF(96, 96);
        AutoScaleMode = AutoScaleMode.Dpi;
        Font = Theme.FontBody;
        BackColor = Theme.Background;
        ForeColor = Theme.TextPrimary;
        ClientSize = new Size(1040, 740);
        MinimumSize = new Size(520, 470);
        StartPosition = FormStartPosition.CenterScreen;
        Text = "LOQ RGB Controller";

        var header = new Panel { Height = 52, Dock = DockStyle.Top, Padding = new Padding(14, 4, 22, 4) };
        header.Controls.Add(actions);
        actions.Controls.Add(Theme.Button("GitHub ↗", (_, _) => OpenRepository(), true));
        actions.Controls.Add(Theme.Button("Take Control", (_, _) => TakeControl()));
        var settings = Theme.Button("\uE713", (_, _) => SwitchToPanel("Settings"), true);
        settings.Font = new Font("Segoe MDL2 Assets", 14f);
        settings.AccessibleName = "Settings";
        new ToolTip(components).SetToolTip(settings, "Settings");
        actions.Controls.Add(settings);
        backButton = Theme.Button("←  Home", (_, _) => SwitchToPanel(backTarget), true);
        navigation.Controls.Add(backButton);
        header.Controls.Add(navigation);
        Controls.Add(contentPanel);
        Controls.Add(header);

        var trayMenu = new ContextMenuStrip(components);
        trayMenu.Items.Add("Show", null, MenuShow_Click);
        trayMenu.Items.Add("Exit", null, MenuExit_Click);
        trayIcon = new NotifyIcon(components) { Text = "LOQ RGB Controller", ContextMenuStrip = trayMenu, Visible = true };
        trayIcon.DoubleClick += TrayIcon_DoubleClick;
        ResumeLayout(true);
    }
}
