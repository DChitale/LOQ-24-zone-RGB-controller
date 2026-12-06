#pragma warning disable CS0649

using System;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows.Forms;
using Microsoft.Win32;
using RGBController.Interop;
using RGBController.Controls;
using AppSettings = RGBController.Models.AppSettings;
using Color = System.Drawing.Color;

namespace RGBController
{
    public partial class MainForm : Form
    {
        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        [DllImport("user32.dll")]
        private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

        [DllImport("user32.dll")]
        private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
        private const int WM_HOTKEY = 0x0312;
        private string backTarget = "Home";
        private HomePanel? customPanel;

        private bool reallyClose = false;
        private bool isHotkeyRegistered = false;
        private bool startMinimized = false;
        private bool isFirstShow = true;

        // Active page panels
        private HomePanel? homePanel;
        private HardwarePanel? hardwarePanel;
        private ConsolePanel? consolePanel;
        private SettingsPanel? settingsPanel;


        public MainForm(bool startMinimized = false)
        {
            this.startMinimized = startMinimized;
            InitializeComponent();
            ApplyTheme();
            LoadAppIcon();
            
            // Default page
            SwitchToPanel("Home");
            homePanel!.ReloadPresetData(activate: true);

            // Register the saved preset shortcut
            LoadSettingsAndRegisterHotkey();

            // Listen for sleep/resume to recover from stale HID handles
            SystemEvents.PowerModeChanged += OnPowerModeChanged;
        }

        protected override void SetVisibleCore(bool value)
        {
            if (isFirstShow && startMinimized)
            {
                isFirstShow = false;
                value = false;
                if (!this.IsHandleCreated)
                {
                    CreateHandle();
                }
            }
            base.SetVisibleCore(value);
        }

        private void ApplyTheme()
        {
            this.BackColor = Theme.Background;
            this.ForeColor = Theme.TextPrimary;

            // Immersive dark mode for title bar
            int darkMode = 1;
            DwmSetWindowAttribute(this.Handle, DWMWA_USE_IMMERSIVE_DARK_MODE, ref darkMode, sizeof(int));

        }

        private void OpenRepository()
        {
            try {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(
                    "https://github.com/DChitale/LOQ-24-zone-RGB-controller") { UseShellExecute = true });
            } catch (System.ComponentModel.Win32Exception ex) {
                MessageBox.Show(this, ex.Message, "Open GitHub");
            }
        }

        private void TakeControl()
        {
            try {
                int owner = RgbInterop.rgb_set_light_control_owner(1);
                string priority = RgbInterop.SetLightingPriority();
                string message = owner == 1 ? "Keyboard control acquired." :
                    priority.Contains("Error") ? priority : "Keyboard control acquired through Windows lighting priority.";
                MessageBox.Show(this, message, "Take Control");
            } catch (Exception ex) {
                MessageBox.Show(this, ex.Message, "Take Control");
            }
        }

        private void LoadAppIcon()
        {
            string iconPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Assets", "AppIcon.ico");
            if (File.Exists(iconPath))
            {
                try
                {
                    Icon appIcon = new Icon(iconPath);
                    this.Icon = appIcon;
                    this.trayIcon.Icon = appIcon;
                }
                catch
                {
                    // Fallback
                }
            }
            else
            {
                // Try relative to exe
                iconPath = Path.Combine(Directory.GetCurrentDirectory(), "Assets", "AppIcon.ico");
                if (File.Exists(iconPath))
                {
                    try
                    {
                        Icon appIcon = new Icon(iconPath);
                        this.Icon = appIcon;
                        this.trayIcon.Icon = appIcon;
                    }
                    catch { }
                }
            }
        }

        public void SwitchToPanel(string pageName)
        {
            UserControl target = pageName switch {
                "Home" => homePanel ??= new HomePanel(this),
                "Custom" => customPanel ??= new HomePanel(this, editing: true),
                "Hardware" => hardwarePanel ??= new HardwarePanel(),
                "Console" => consolePanel ??= new ConsolePanel(),
                "Settings" => settingsPanel ??= new SettingsPanel(this),
                _ => throw new ArgumentOutOfRangeException(nameof(pageName))
            };
            bool home = pageName == "Home";
            backTarget = pageName is "Hardware" or "Console" ? "Settings" : "Home";
            backButton.Text = "←  " + backTarget;
            navigation.Visible = !home;
            actions.Visible = home;
            contentPanel.SuspendLayout();
            foreach (Control page in contentPanel.Controls) page.Visible = page == target;
            if (target.Parent == null) {
                target.Dock = DockStyle.Fill;
                contentPanel.Controls.Add(target);
            }
            target.Visible = true;
            target.BringToFront();
            contentPanel.ResumeLayout(true);
            if (target is SettingsPanel settings) settings.RefreshSettings();
            if (target == customPanel) customPanel!.OpenEditor();
            else if (target is HomePanel lighting) lighting.ReloadPresetData();
        }

        public void LoadSettingsAndRegisterHotkey()
        {
            try
            {
                string settingsJson = RgbInterop.GetSettings();
                if (!string.IsNullOrEmpty(settingsJson))
                {
                    var settings = JsonSerializer.Deserialize<AppSettings>(settingsJson);
                    if (settings != null)
                    {
                        // Register global hotkey
                        RegisterGlobalHotkey(settings.PresetCycleShortcut);
                    }
                }
            }
            catch { }
        }

        public void UnregisterCurrentHotkey()
        {
            if (isHotkeyRegistered)
            {
                UnregisterHotKey(this.Handle, 1);
                isHotkeyRegistered = false;
            }
        }

        internal bool RegisterGlobalHotkey(string? shortcut)
        {
            // Unregister first
            UnregisterCurrentHotkey();

            if (string.IsNullOrEmpty(shortcut)) return true;

            if (ParseShortcut(shortcut, out uint modifiers, out uint vk))
            {
                isHotkeyRegistered = RegisterHotKey(this.Handle, 1, modifiers, vk);
            }
            return isHotkeyRegistered;
        }

        private bool ParseShortcut(string shortcut, out uint modifiers, out uint vk)
        {
            modifiers = 0;
            vk = 0;
            if (string.IsNullOrEmpty(shortcut)) return false;

            string[] parts = shortcut.Split('+');
            foreach (string part in parts)
            {
                string clean = part.Trim().ToLowerInvariant();
                if (clean == "ctrl" || clean == "control" || clean == "commandorcontrol")
                {
                    modifiers |= 0x0002; // MOD_CONTROL
                }
                else if (clean == "shift")
                {
                    modifiers |= 0x0004; // MOD_SHIFT
                }
                else if (clean == "alt")
                {
                    modifiers |= 0x0001; // MOD_ALT
                }
                else if (clean == "win" || clean == "windows" || clean == "cmd")
                {
                    modifiers |= 0x0008; // MOD_WIN
                }
                else
                {
                    if (clean.Length == 1 && char.IsAsciiDigit(clean[0])) vk = (uint)(Keys.D0 + (clean[0] - '0'));
                    else if (Enum.TryParse<Keys>(clean, true, out Keys key))
                    {
                        vk = (uint)key;
                    }
                    else if (clean.Length == 4 && clean.StartsWith("num") && char.IsAsciiDigit(clean[3])) vk = (uint)(Keys.NumPad0 + (clean[3] - '0'));
                    else if (clean == "pageup") vk = (uint)Keys.PageUp;
                    else if (clean == "pagedown") vk = (uint)Keys.PageDown;
                    else if (clean.Length == 1)
                    {
                        char c = clean[0];
                        if (c >= 'a' && c <= 'z')
                        {
                            vk = (uint)(Keys.A + (c - 'a'));
                        }
                    }
                }
            }
            return vk != 0;
        }

        private static string GetPresetDisplayName(string name)
        {
            try
            {
                var presets = JsonSerializer.Deserialize<List<Models.PresetMetadata>>(RgbInterop.GetPresetMetadata());
                return presets?.Find(p => p.Name.Equals(name, StringComparison.OrdinalIgnoreCase))?.DisplayName ?? name;
            }
            catch (JsonException) { return name; }
        }

        private void CyclePresetAndNotify()
        {
            string nextPreset = RgbInterop.CyclePreset();
            if (string.IsNullOrEmpty(nextPreset) || nextPreset.StartsWith("Error")) return;
            SettingsManager.SaveActivePreset(nextPreset);
            OsdPopup.Show(GetPresetDisplayName(nextPreset), this);

            if (customPanel?.Visible == true) SwitchToPanel("Home");
            else homePanel?.ReloadPresetData();
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_HOTKEY)
            {
                if (m.WParam.ToInt32() == 1)
                {
                    CyclePresetAndNotify();
                }
            }
            base.WndProc(ref m);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!reallyClose && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                this.Hide();
                trayIcon.ShowBalloonTip(2000, "LOQ RGB Controller", "App minimized to system tray. Double click icon to restore.", ToolTipIcon.Info);
            }
            else
            {
                // --- Full cleanup BEFORE base.OnFormClosing ---
                // This prevents Application.OpenForms from being modified during enumeration.

                SystemEvents.PowerModeChanged -= OnPowerModeChanged;

                // Stop the frame callback so the native backend stops invoking into managed code
                try { RgbInterop.rgb_start_frame_callback(null); } catch { }

                // Dismiss any active OSD popup (it's a Form in Application.OpenForms)
                OsdPopup.DismissCurrent();

                // Clear content panel and dispose child panels
                this.contentPanel.Controls.Clear();
                customPanel?.Dispose();
                homePanel?.Dispose();
                hardwarePanel?.Dispose();
                consolePanel?.Dispose();
                settingsPanel?.Dispose();
                homePanel = null;
                hardwarePanel = null;
                consolePanel = null;
                settingsPanel = null;

                // Unregister global hotkey
                UnregisterCurrentHotkey();

                trayIcon.Visible = false;
                base.OnFormClosing(e);
            }
        }

        private void TrayIcon_DoubleClick(object sender, EventArgs e)
        {
            ShowForm();
        }

        private void MenuShow_Click(object sender, EventArgs e)
        {
            ShowForm();
        }

        private void MenuExit_Click(object sender, EventArgs e)
        {
            ExitApplication();
        }

        internal void ExitApplication()
        {
            reallyClose = true;
            this.Close();
            Application.Exit();
        }

        private void ShowForm()
        {
            this.Show();
            this.WindowState = FormWindowState.Normal;
            this.Activate();
        }

        private void OnPowerModeChanged(object sender, PowerModeChangedEventArgs e)
        {
            if (e.Mode == PowerModes.Resume)
            {
                // The system just woke from sleep/hibernate.
                // The Rust backend detects stale HID handles and reconnects automatically,
                // but we also need to re-register the frame callback on the C# side
                // because the UI thread may have had queued BeginInvoke calls that went stale.
                try
                {
                    // Re-register the frame callback so the HomePanel visualizer resumes cleanly
                    if (homePanel != null && !homePanel.IsDisposed)
                    {
                        // Force the HomePanel to re-setup its frame callback
                        this.BeginInvoke(new Action(() =>
                        {
                            try
                            {
                                homePanel.ReloadPresetData();
                            }
                            catch { }
                        }));
                    }
                }
                catch { }
            }
        }
    }
}
