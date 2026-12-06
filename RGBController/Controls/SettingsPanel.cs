using System.Text.Json;
using Microsoft.Win32;
using RGBController.Interop;
using RGBController.Models;

namespace RGBController.Controls
{
    public sealed class SettingsPanel : UserControl
    {
        private readonly MainForm parentForm;
        private AppSettings settings = new();
        private List<PresetMetadata> presets = new();
        private readonly Button shortcut;
        private readonly CheckBox startup = new() { Text = "Enable on startup", AutoSize = true };
        private readonly ListBox cycle = new() { Height = 140, IntegralHeight = false, BorderStyle = BorderStyle.None,
            BackColor = Theme.Field, ForeColor = Theme.TextPrimary, AccessibleName = "Preset cycling effects" };
        private readonly EffectPicker addEffect = new();
        private readonly Label feedback = Theme.Label("");
        private readonly CheckBox autoFix = new() { Text = "Fix lighting priority at sign-in", AutoSize = true };
        private readonly CheckBox fixOnLaunch = new() { Text = "Apply priority fix on app launch", AutoSize = true };
        private readonly NumericUpDown delay = new() { Minimum = 30, Maximum = 300, Increment = 15, AccessibleName = "Delay in seconds" };
        private bool loading;
        private bool recording;

        public SettingsPanel(MainForm parent)
        {
            parentForm = parent;
            BackColor = Theme.Background;
            ForeColor = Theme.TextPrimary;
            Font = Theme.FontBody;
            Padding = new Padding(28, 0, 28, 20);

            var left = new ControlStack(true);
            left.Append(Theme.Label("Preset cycle key", true));
            shortcut = Theme.Button("Set shortcut", (_, _) => BeginRecording());
            shortcut.AccessibleName = "Preset cycle shortcut";
            shortcut.KeyDown += RecordKey;
            shortcut.Leave += (_, _) => EndRecording();
            left.Append(shortcut);
            left.Append(Theme.Label("Preset cycling effects", true));
            left.Append(cycle);
            var listActions = new FlowLayoutPanel { AutoSize = true };
            listActions.Controls.Add(Theme.Button("Move up", (_, _) => MovePreset(-1)));
            listActions.Controls.Add(Theme.Button("Move down", (_, _) => MovePreset(1)));
            listActions.Controls.Add(Theme.Button("Remove", (_, _) => ChangeCycle(remove: true)));
            left.Append(listActions);
            left.Append(Theme.Label("Add an effect"));
            addEffect.AccessibleName = "Add an effect to the cycle";
            addEffect.SelectionChangeCommitted += (_, _) => ChangeCycle(remove: false);
            left.Append(addEffect);

            var right = new ControlStack();
            right.Append(Theme.Label("Startup", true));
            startup.CheckedChanged += (_, _) => {
                if (loading) return;
                try { StartupRegistration.SetEnabled(startup.Checked); }
                catch (Exception ex) { RefreshSettings(); ShowFeedback(ex.Message); }
            };
            right.Append(startup);
            var advanced = new ControlStack(true) { Visible = false };
            var expand = Theme.Button("Advanced options  ▾", (_, _) => advanced.Visible = !advanced.Visible);
            right.Append(expand);
            advanced.Append(Theme.Button("Hardware", (_, _) => parent.SwitchToPanel("Hardware")));
            advanced.Append(Theme.Button("Console", (_, _) => parent.SwitchToPanel("Console")));
            advanced.Append(autoFix);
            advanced.Append(Theme.Label("Startup fix delay (seconds)"));
            advanced.Append(delay);
            advanced.Append(fixOnLaunch);
            advanced.Append(Theme.Button("Save lighting priority options", (_, _) => SaveAdvanced()));
            advanced.Append(Theme.Button("Uninstall…", Uninstall_Click));
            right.Append(advanced);
            right.Append(Theme.Label("Need help?", true));
            right.Append(Theme.Button("Discord  ·  ermin3   ⧉", (_, _) => {
                try { Clipboard.SetText("ermin3"); ShowFeedback("Discord username copied."); }
                catch (System.Runtime.InteropServices.ExternalException) { ShowFeedback("Discord username: ermin3"); }
            }));
            var page = new ControlStack();
            page.Append(new ResponsiveColumns(left, right, 54));
            feedback.Visible = false;
            page.Append(feedback);

            var content = new Panel { Dock = DockStyle.Fill, AutoScroll = true };
            content.Controls.Add(page);
            string version = typeof(SettingsPanel).Assembly.GetName().Version!.ToString(2);
            var footer = Theme.Label($"Version {version}");
            footer.AutoSize = false;
            footer.Height = 28;
            footer.Dock = DockStyle.Bottom;
            footer.TextAlign = ContentAlignment.MiddleLeft;
            footer.ForeColor = Theme.TextMuted;
            Controls.Add(content);
            Controls.Add(footer);
        }

        public void RefreshSettings()
        {
            loading = true;
            try {
                presets = JsonSerializer.Deserialize<List<PresetMetadata>>(RgbInterop.GetPresetMetadata()) ?? new();
                addEffect.Items.Clear();
                addEffect.Items.AddRange(presets.Where(preset => preset.Name != SavedCustomEffect.DraftId));
                try { settings = ReadSettings(); }
                catch (JsonException) { ShowFeedback("Could not read the saved settings."); }
                try { startup.Checked = StartupRegistration.IsEnabled(); }
                catch (Exception ex) { ShowFeedback($"Could not check startup status. {ex.Message}"); }
                autoFix.Checked = settings.AutoFixOnStartup;
                fixOnLaunch.Checked = settings.FixOnAppLaunch;
                delay.Value = Math.Clamp(settings.StartupDelaySeconds, 30u, 300u);
                ShowShortcut();
                cycle.Items.Clear();
                foreach (var id in settings.PresetCycleEffects) {
                    string name = presets.Find(p => p.Name.Equals(id, StringComparison.OrdinalIgnoreCase))?.DisplayName ?? id;
                    cycle.Items.Add($"{cycle.Items.Count + 1}.   {name}");
                }
            } finally { loading = false; }
        }

        private static AppSettings ReadSettings() =>
            JsonSerializer.Deserialize<AppSettings>(RgbInterop.GetSettings()) ?? new();

        private bool Save(Action<AppSettings> change)
        {
            try
            {
                var latest = ReadSettings();
                change(latest);
                string result = RgbInterop.SaveSettings(JsonSerializer.Serialize(latest));
                RefreshSettings();
                if (!result.StartsWith("Error")) return true;
                ShowFeedback(result);
            }
            catch (JsonException) { ShowFeedback("Could not read the saved settings."); }
            return false;
        }

        private void ShowFeedback(string text) { feedback.Text = text; feedback.Visible = true; }
        private void ShowShortcut() => shortcut.Text = string.IsNullOrEmpty(settings.PresetCycleShortcut) ?
            "Set shortcut" : settings.PresetCycleShortcut.Replace("CommandOrControl", "Ctrl").Replace("+", "  +  ");

        private void BeginRecording()
        {
            parentForm.UnregisterCurrentHotkey();
            recording = true;
            shortcut.Text = "Press shortcut  ·  Esc to cancel";
            shortcut.Focus();
        }

        private void EndRecording()
        {
            if (!recording) return;
            recording = false;
            parentForm.LoadSettingsAndRegisterHotkey();
            ShowShortcut();
        }

        private void RecordKey(object? sender, KeyEventArgs e)
        {
            if (!recording) return;
            e.SuppressKeyPress = true;
            if (e.KeyCode == Keys.Escape) { EndRecording(); return; }
            if (e.KeyCode is Keys.ShiftKey or Keys.ControlKey or Keys.Menu or Keys.LWin or Keys.RWin) return;
            string? value = null;
            if (e.KeyCode is not (Keys.Delete or Keys.Back)) {
                var keys = new List<string>();
                if (e.Control) keys.Add("Ctrl");
                if (e.Alt) keys.Add("Alt");
                if (e.Shift) keys.Add("Shift");
                keys.Add(e.KeyCode is >= Keys.D0 and <= Keys.D9 ? ((int)e.KeyCode - (int)Keys.D0).ToString() : e.KeyCode.ToString());
                value = string.Join("+", keys);
                if (!parentForm.RegisterGlobalHotkey(value)) {
                    EndRecording();
                    ShowFeedback("Windows could not register that shortcut. Choose another combination.");
                    return;
                }
            }
            Save(s => s.PresetCycleShortcut = value);
            EndRecording();
        }

        private void MovePreset(int direction)
        {
            int index = cycle.SelectedIndex, next = index + direction;
            if (index < 0 || next < 0 || next >= settings.PresetCycleEffects.Count) return;
            Save(s => (s.PresetCycleEffects[index], s.PresetCycleEffects[next]) = (s.PresetCycleEffects[next], s.PresetCycleEffects[index]));
            cycle.SelectedIndex = next;
        }

        private void ChangeCycle(bool remove)
        {
            if (remove && cycle.SelectedIndex >= 0) {
                int index = cycle.SelectedIndex;
                Save(s => s.PresetCycleEffects.RemoveAt(index));
            } else if (!remove && addEffect.SelectedItem is PresetMetadata preset) {
                Save(s => {
                    if (!s.PresetCycleEffects.Contains(preset.Name, StringComparer.OrdinalIgnoreCase))
                        s.PresetCycleEffects.Add(preset.Name);
                });
                addEffect.SelectedItem = null;
            }
        }

        private void SaveAdvanced()
        {
            bool enable = autoFix.Checked, onLaunch = fixOnLaunch.Checked;
            uint seconds = (uint)delay.Value;
            string result = enable ? RgbInterop.InstallStartupTask(seconds) :
                RgbInterop.UninstallStartupTask();
            if (result.StartsWith("Error:", StringComparison.Ordinal)) { ShowFeedback(result); return; }
            if (Save(s => { s.AutoFixOnStartup = enable; s.FixOnAppLaunch = onLaunch; s.StartupDelaySeconds = seconds; }))
                ShowFeedback("Lighting priority options saved.");
        }

        private void Uninstall_Click(object? sender, EventArgs e)
        {
            // Inno Setup registers the uninstaller under the AppId from setup_loq.iss.
            const string uninstallKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\{C151B124-DF9C-43EE-8975-CE4E37A47D4C}_is1";
            using var installedApp = Registry.LocalMachine.OpenSubKey(uninstallKey);
            var uninstaller = (installedApp?.GetValue("UninstallString") as string)?.Trim('"');
            var uninstallDirectory = Path.Combine(AppContext.BaseDirectory, "uninstall");
            if (!string.Equals(Path.GetDirectoryName(uninstaller), uninstallDirectory, StringComparison.OrdinalIgnoreCase)
                || !File.Exists(uninstaller))
            {
                MessageBox.Show(this, "Uninstall is available for copies installed with LOQ RGB Controller Setup.",
                    "Uninstall", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            try
            {
                using var process = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(uninstaller!)
                {
                    UseShellExecute = true,
                    WorkingDirectory = Environment.SystemDirectory,
                });
            }
            catch (System.ComponentModel.Win32Exception ex)
            {
                MessageBox.Show(this, ex.Message, "Could not start the uninstaller", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            parentForm.ExitApplication();
        }

    }
}
