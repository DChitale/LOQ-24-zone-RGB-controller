using System.Text.Json;
using RGBController.Interop;
using RGBController.Models;
using Color = System.Drawing.Color;

namespace RGBController.Controls;

public sealed class HomePanel : UserControl
{
    private const int HomeStackBelow = 440;
    private readonly MainForm owner;
    private readonly bool editing;
    private readonly KeyboardPreview keyboard;
    private readonly ControlStack configuration;
    private readonly ControlStack effectControls = new();
    private readonly Panel configurationScroll = new() { AutoScroll = true, Height = 160, Margin = Padding.Empty };
    private readonly FlowLayoutPanel savedZones = new() {
        AutoScroll = true, WrapContents = false, Height = 54, Margin = Padding.Empty,
        AccessibleName = "Saved zone assignments"
    };
    private readonly ListBox assignedZones = new() {
        AccessibleName = "Assigned zones", BackColor = Theme.Field, ForeColor = Theme.TextPrimary,
        BorderStyle = BorderStyle.FixedSingle, IntegralHeight = false, HorizontalScrollbar = true,
        FormattingEnabled = true, Margin = new Padding(0, 0, 0, 6)
    };
    private readonly Label emptyAssignments = Theme.Label("No zones assigned yet.");
    private readonly Button? removeAssignmentButton;
    private readonly Label selectionHeading = Theme.Label("New zones", true);
    private readonly TextBox effectName = new() {
        MaxLength = 64, PlaceholderText = "Name your custom effect", AccessibleName = "Custom effect name",
        BorderStyle = BorderStyle.None, BackColor = Theme.Field, ForeColor = Theme.TextPrimary, Margin = Padding.Empty
    };
    private List<ZoneAssignment> editingGroups = new();
    private string? editingId;
    private Button? customButton;
    private readonly EffectPicker effects;
    private readonly FlowLayoutPanel chips = new() { AutoSize = true, WrapContents = true, Margin = Padding.Empty };
    private readonly Label status = Theme.Label("");
    private List<PresetMetadata> presets = new();
    private AppSettings settings = new();
    private Dictionary<string, ParameterValue> values = new();
    private bool syncing;
    private readonly ControlStack page = new();

    public HomePanel(MainForm owner, bool editing = false)
    {
        this.owner = owner;
        this.editing = editing;
        AutoScroll = editing;
        BackColor = Theme.Background;
        Font = Theme.FontBody;
        Padding = new Padding(28, 0, 28, 20);
        keyboard = new KeyboardPreview(editing);
        effects = new EffectPicker(editing ? null : RemoveCustomEffect);
        configuration = new ControlStack();
        if (editing) {
            page.Append(Theme.Label("Custom Effect", true));
            keyboard.SelectionChanged += RefreshSelection;
            assignedZones.Format += (_, e) =>
            {
                if (e.ListItem is ZoneAssignment group) e.Value = DescribeAssignment(group);
            };
            assignedZones.SelectedIndexChanged += (_, _) =>
            {
                if (!syncing && assignedZones.SelectedItem is ZoneAssignment group)
                    keyboard.SelectZones(group.Zones);
            };
        }
        page.Append(keyboard);
        if (!editing) page.Append(savedZones);
        if (editing)
        {
            effectControls.Append(selectionHeading);
            effectControls.Append(chips);
        }
        effectControls.Append(Theme.Label(editing ? "Lighting effect" : "Effect", true));
        effects.AccessibleName = "Lighting effect";
        effectControls.Append(effects);
        if (!editing)
        {
            var custom = customButton = Theme.Button("Make custom effect  →", (_, _) => owner.SwitchToPanel("Custom"), quiet: true);
            custom.TextAlign = ContentAlignment.MiddleLeft;
            custom.Padding = Padding.Empty;
            custom.Margin = new Padding(0, 2, 0, 4);
            effectControls.Append(custom);
            int brightness = (int)Math.Round(RgbInterop.rgb_get_brightness() * 100);
            effectControls.Append(new ValueSlider("Brightness", 100, brightness, value => {
                if (RgbInterop.rgb_set_brightness(value / 100f) == 0) Report("Brightness could not be saved.");
            }));
        }
        configuration.BackColor = Theme.Card;
        configurationScroll.BackColor = Theme.Card;
        configurationScroll.AccessibleName = "Effect configuration";
        configurationScroll.Controls.Add(configuration);
        if (editing)
        {
            var editor = new ControlStack(true);
            var naming = new TableLayoutPanel { Height = 44, ColumnCount = 3, RowCount = 1, Margin = Padding.Empty };
            naming.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            naming.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            naming.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            naming.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            var nameField = new TableLayoutPanel {
                ColumnCount = 1, RowCount = 1, Dock = DockStyle.Fill, BackColor = Theme.Field,
                BorderStyle = BorderStyle.FixedSingle, Padding = new Padding(8, 0, 8, 0),
                Margin = new Padding(0, 4, 4, 4), Cursor = Cursors.IBeam
            };
            nameField.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            nameField.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            effectName.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            nameField.Controls.Add(effectName, 0, 0);
            nameField.Click += (_, _) => effectName.Focus();
            naming.Controls.Add(nameField, 0, 0);
            naming.Controls.Add(Theme.Button("Save effect", (_, _) => SaveNamedEffect()), 1, 0);
            naming.Controls.Add(Theme.Button("New effect", (_, _) => SetEditingEffect(null, new())), 2, 0);
            foreach (Button button in naming.Controls.OfType<Button>()) button.Dock = DockStyle.Fill;
            editor.Append(Theme.Label("Effect name", true));
            editor.Append(naming);
            effectName.KeyDown += (_, e) =>
            {
                if (e.KeyCode != Keys.Enter) return;
                e.SuppressKeyPress = true;
                SaveNamedEffect();
            };
            var assignments = new ControlStack { BackColor = Theme.Card };
            assignments.Append(Theme.Label("Assigned zones", true));
            assignments.Append(emptyAssignments);
            assignments.Append(assignedZones);
            removeAssignmentButton = Theme.Button("Remove assignment", (_, _) => RemoveAssignment());
            removeAssignmentButton.Visible = false;
            removeAssignmentButton.Margin = new Padding(0, 0, 0, 6);
            assignments.Append(removeAssignmentButton);
            effectControls.BackColor = Theme.Card;
            effectControls.Append(configurationScroll);
            editor.Append(new ResponsiveColumns(assignments, effectControls, 44, 520) { BackColor = Theme.Card });
            page.Append(editor);
        }
        else
        {
            var configurationCard = new ControlStack(true);
            configurationCard.Append(Theme.Label("Effect configuration", true));
            configurationCard.Append(configurationScroll);
            page.Append(new ResponsiveColumns(effectControls, configurationCard, 42, HomeStackBelow));
        }
        status.Visible = false;
        page.Append(status);
        Controls.Add(page);
        effects.SelectionChangeCommitted += (_, _) => ChooseEffect();
        SizeChanged += (_, _) => SizePreview();
        SizePreview();
        ReloadPresetData();
    }

    private void SizePreview()
    {
        int width = Math.Max(1, ClientSize.Width - Padding.Horizontal);
        int preferredPreview = Math.Max(LogicalToDeviceUnits(48), (int)Math.Min(width * .36, ClientSize.Height * .57));
        if (editing)
        {
            keyboard.Height = Math.Min(preferredPreview, LogicalToDeviceUnits(295));
            configurationScroll.Height = Math.Clamp(configuration.GetPreferredSize(Size.Empty).Height,
                LogicalToDeviceUnits(48), LogicalToDeviceUnits(230));
            return;
        }

        bool narrow = width < LogicalToDeviceUnits(HomeStackBelow);
        int leftHeight = effectControls.GetPreferredSize(new Size(width, 0)).Height;
        int zonesHeight = savedZones.Controls.Count > 0 ? savedZones.Height + savedZones.Margin.Vertical : 0;
        int reserved = Padding.Vertical + keyboard.Margin.Vertical + zonesHeight + LogicalToDeviceUnits(62);
        if (status.Text.Length != 0) reserved += status.GetPreferredSize(Size.Empty).Height + status.Margin.Vertical;
        int stacked = narrow ? leftHeight + LogicalToDeviceUnits(12) : 0;
        int available = ClientSize.Height - reserved - stacked;
        int target = Math.Clamp(preferredPreview, LogicalToDeviceUnits(40),
            Math.Max(LogicalToDeviceUnits(40), available - LogicalToDeviceUnits(56)));
        keyboard.Height = Math.Min(target, LogicalToDeviceUnits(435));
        int parameterHeight = configuration.GetPreferredSize(Size.Empty).Height;
        configurationScroll.Height = Math.Max(LogicalToDeviceUnits(36), Math.Min(parameterHeight, available - keyboard.Height));
    }

    private void LoadSettings()
    {
        try { settings = JsonSerializer.Deserialize<AppSettings>(RgbInterop.GetSettings()) ?? new(); }
        catch (JsonException) { Report("Could not read the saved settings."); }
    }

    private void LoadPresets()
    {
        presets = JsonSerializer.Deserialize<List<PresetMetadata>>(RgbInterop.GetPresetMetadata()) ?? new();
        effects.Items.Clear();
        effects.Items.AddRange(presets.Where(p => !editing || !SavedCustomEffect.IsCustom(p.Name)));
    }

    public void OpenEditor()
    {
        LoadSettings();
        LoadPresets();
        string id = SettingsManager.GetActivePreset();
        var selected = settings.CustomEffects.Find(effect => effect.Id == id);
        SetEditingEffect(selected, selected?.Groups ?? (id == SavedCustomEffect.DraftId ? settings.CustomZones : new()));
    }

    private void SetEditingEffect(SavedCustomEffect? profile, List<ZoneAssignment> groups)
    {
        editingId = profile?.Id;
        effectName.Text = profile?.Name ?? "";
        editingGroups = groups.Where(group => group.Zones.Count > 0).OrderBy(group => group.Zones.Min()).ToList();
        keyboard.PreviewActive = groups.Count > 0;
        ClearStatus();
        RefreshAssignments();
        keyboard.SelectZones(editingGroups.FirstOrDefault()?.Zones ?? Enumerable.Empty<int>());
    }

    private void SaveNamedEffect()
    {
        if (string.IsNullOrWhiteSpace(effectName.Text))
        {
            Report("Enter a name for this custom effect.");
            effectName.Focus();
            return;
        }
        if (editingGroups.Count == 0)
        {
            Report("Assign an effect to at least one zone before saving.");
            return;
        }
        var profile = new SavedCustomEffect {
            Id = editingId ?? SavedCustomEffect.SavedPrefix + Guid.NewGuid().ToString("N"),
            Name = effectName.Text.Trim(), Groups = editingGroups
        };
        string result = RgbInterop.SaveCustomEffect(JsonSerializer.Serialize(profile));
        if (result != profile.Id) { Report(result); return; }
        editingId = profile.Id;
        effectName.Text = profile.Name;
        SettingsManager.SaveActivePreset(profile.Id);
        Report($"Saved {profile.Name}.");
    }

    public void ReloadPresetData(bool activate = false)
    {
        if (editing) { RefreshSelection(); return; }
        LoadSettings();
        LoadPresets();
        string id = SettingsManager.GetActivePreset();
        var selected = presets.FirstOrDefault(p => p.Name.Equals(id, StringComparison.OrdinalIgnoreCase))
            ?? presets.FirstOrDefault(p => p.Name.Equals("staticColor", StringComparison.OrdinalIgnoreCase));
        effects.SelectedItem = selected;
        ShowParameters(selected, PresetValues(selected));
        ShowSavedZones(selected);
        if (activate && selected != null && !Apply(selected) && SavedCustomEffect.IsCustom(selected.Name))
        {
            var fallback = presets.FirstOrDefault(p => p.Name.Equals("staticColor", StringComparison.OrdinalIgnoreCase));
            if (fallback == null) return;
            string error = status.Text;
            effects.SelectedItem = fallback;
            ShowParameters(fallback, PresetValues(fallback));
            if (Apply(fallback)) Report(error);
        }
    }

    private void RemoveCustomEffect()
    {
        if (effects.SelectedItem is not { } preset || !SavedCustomEffect.IsCustom(preset.Name)) return;
        if (MessageBox.Show(this, $"Remove “{preset.DisplayName}”?", "Remove custom effect",
            MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
            return;

        string activeId = RgbInterop.RemoveCustomEffect(preset.Name);
        if (activeId.StartsWith("Error", StringComparison.Ordinal))
        {
            Report(activeId);
            return;
        }

        if (activeId.Length > 0) SettingsManager.SaveActivePreset(activeId);
        ReloadPresetData();
        effects.Focus();
        Report($"Removed {preset.DisplayName}.");
    }

    private void ShowSavedZones(PresetMetadata? preset)
    {
        DisposeChildren(savedZones);
        bool custom = preset != null && SavedCustomEffect.IsCustom(preset.Name);
        if (customButton != null) customButton.Text = custom ? "Edit custom effect  →" : "Make custom effect  →";
        var groups = preset?.Name == SavedCustomEffect.DraftId ? settings.CustomZones :
            settings.CustomEffects.Find(effect => effect.Id == preset?.Name)?.Groups;
        if (groups != null)
        {
            foreach (var group in groups.Where(group => group.Zones.Count > 0).OrderBy(group => group.Zones.Min()))
            {
                var chip = Theme.Label(DescribeAssignment(group));
                chip.UseMnemonic = false;
                chip.BackColor = Theme.Field;
                chip.Padding = new Padding(10, 5, 10, 5);
                chip.Margin = new Padding(0, 0, 8, 0);
                savedZones.Controls.Add(chip);
            }
        }
        savedZones.Visible = savedZones.Controls.Count > 0;
        SizePreview();
    }

    private string DescribeAssignment(ZoneAssignment group)
    {
        string name = presets.Find(p => p.Name.Equals(group.Name, StringComparison.OrdinalIgnoreCase))?.DisplayName ?? group.Name;
        return $"{FormatZones(group.Zones)}  ·  {name}";
    }

    private static string FormatZones(List<int> zones)
    {
        var order = zones.Order().ToArray();
        var ranges = new List<string>();
        for (int i = 0; i < order.Length; i++)
        {
            int first = order[i] + 1;
            while (i + 1 < order.Length && order[i + 1] == order[i] + 1) i++;
            int last = order[i] + 1;
            ranges.Add(first == last ? first.ToString() : $"{first}–{last}");
        }
        return (zones.Count == 1 ? "Zone " : "Zones ") + string.Join(", ", ranges);
    }

    private Dictionary<string, ParameterValue> PresetValues(PresetMetadata? preset) =>
        preset != null && settings.PresetTweaks.TryGetValue(preset.Name, out var saved) ? new(saved) : new();

    private void ChooseEffect()
    {
        if (syncing || effects.SelectedItem is not PresetMetadata preset) return;
        ShowParameters(preset, editing ? new() : PresetValues(preset));
        if (Apply(preset) && !editing) OsdPopup.Show(preset.DisplayName, owner);
    }

    private void RefreshAssignments()
    {
        keyboard.SetAssignedZones(editingGroups.SelectMany(group => group.Zones));
        syncing = true;
        assignedZones.BeginUpdate();
        try
        {
            assignedZones.Items.Clear();
            assignedZones.Items.AddRange(editingGroups.OrderBy(group => group.Zones.Min()).ToArray());
            assignedZones.Height = Math.Clamp(editingGroups.Count, 2, 7) * assignedZones.ItemHeight + LogicalToDeviceUnits(4);
            assignedZones.Visible = editingGroups.Count > 0;
            emptyAssignments.Visible = editingGroups.Count == 0;
            if (removeAssignmentButton != null) removeAssignmentButton.Visible = editingGroups.Count > 0;
            SyncAssignmentSelection();
        }
        finally
        {
            assignedZones.EndUpdate();
            syncing = false;
        }
    }

    private void SyncAssignmentSelection()
    {
        assignedZones.SelectedItem = editingGroups.FirstOrDefault(group => keyboard.Selection.SetEquals(group.Zones));
        if (removeAssignmentButton != null) removeAssignmentButton.Enabled = assignedZones.SelectedItem is ZoneAssignment;
        selectionHeading.Text = keyboard.Selection.Any(keyboard.IsAssigned) ? "Selected zones" : "New zones";
    }

    private void RemoveAssignment()
    {
        if (assignedZones.SelectedItem is not ZoneAssignment assignment) return;
        if (!ApplyCustomLayout(editingGroups.Where(group => group != assignment).ToList())) return;
        keyboard.SelectZones(Array.Empty<int>());
        keyboard.Focus();
    }

    private void RefreshSelection()
    {
        syncing = true;
        try {
            SyncAssignmentSelection();
            DisposeChildren(chips);
            var zones = keyboard.Selection.ToArray();
            if (zones.Length == 0) chips.Controls.Add(Theme.Label("Drag across the keyboard to select zones"));
            for (int i = 0; i < zones.Length; i++) {
                int first = zones[i];
                while (i + 1 < zones.Length && zones[i + 1] == zones[i] + 1) i++;
                int last = zones[i];
                string range = first == last ? $"Zone {first + 1}" : $"Zones {first + 1}–{last + 1}";
                var chip = Theme.Button(range + "  ×", (_, _) =>
                    keyboard.SelectZones(keyboard.Selection.Where(z => z < first || z > last)));
                chip.AccessibleName = "Deselect " + range;
                chips.Controls.Add(chip);
            }
            var group = editingGroups.FirstOrDefault(g => zones.Length > 0 && zones.All(g.Zones.Contains));
            var preset = presets.FirstOrDefault(p => p.Name.Equals(group?.Name, StringComparison.OrdinalIgnoreCase));
            effects.Enabled = zones.Length > 0;
            effects.SelectedItem = preset;
            ShowParameters(preset, group == null ? new() : new(group.Parameters));
        } finally { syncing = false; }
    }

    private static void DisposeChildren(Control parent)
    {
        while (parent.Controls.Count > 0) parent.Controls[0].Dispose();
    }

    private void ShowParameters(PresetMetadata? preset, Dictionary<string, ParameterValue> parameters)
    {
        values = parameters;
        configuration.SuspendLayout();
        try {
            DisposeChildren(configuration);
            configuration.RowStyles.Clear();
            configuration.RowCount = 0;
            if (preset == null || preset.Parameters.Count == 0) {
                string hint = preset == null ? "Select zones and choose an effect." :
                    SavedCustomEffect.IsCustom(preset.Name) ? "Open the custom editor to change zone assignments." : "This effect has no adjustable parameters.";
                configuration.Append(Theme.Label(hint));
                return;
            }
            foreach (var parameter in preset.Parameters) {
                values.TryGetValue(parameter.Name, out var saved);
                if (parameter.ParamType.Type is "Color" or "ColorMode") {
                    var color = saved?.ColorValue ?? new Models.Color(parameter.ParamType.R ?? 0,
                        parameter.ParamType.G ?? 0, parameter.ParamType.B ?? 0);
                    var previewColor = Color.FromArgb(color.r, color.g, color.b);
                    if (parameter.ParamType.Type == "ColorMode")
                        AddColorMode(preset, parameter, previewColor, saved?.IsRainbow ?? true);
                    else
                    {
                        values[parameter.Name] = ParameterValue.CreateColor(color.r, color.g, color.b);
                        configuration.Append(ColorButton(parameter.Label, previewColor, selected => {
                            values[parameter.Name] = ParameterValue.CreateColor(selected.R, selected.G, selected.B);
                            Apply(preset);
                        }));
                    }
                } else {
                    float current = Math.Clamp(saved?.FloatValue ?? parameter.Default, parameter.Min, parameter.Max);
                    values[parameter.Name] = ParameterValue.CreateFloat(current);
                    float step = Math.Max(.0001f, parameter.Step);
                    int steps = Math.Max(1, (int)Math.Ceiling((parameter.Max - parameter.Min) / step - .00001));
                    int index = (int)Math.Round((current - parameter.Min) / step);
                    var slider = new ValueSlider(parameter.Label, steps, index, n => {
                        values[parameter.Name] = ParameterValue.CreateFloat(Math.Min(parameter.Max, parameter.Min + step * n));
                        Apply(preset);
                    });
                    configuration.Append(slider);
                }
            }
        } finally
        {
            configuration.ResumeLayout(true);
            configurationScroll.AutoScrollPosition = Point.Empty;
            SizePreview();
        }
    }

    private void AddColorMode(PresetMetadata preset, ParameterConfig parameter, Color color, bool rainbow)
    {
        var mode = new ComboBox {
            AccessibleName = parameter.Label, DropDownStyle = ComboBoxStyle.DropDownList,
            FlatStyle = FlatStyle.Flat, BackColor = Theme.Field, ForeColor = Theme.TextPrimary
        };
        mode.Items.AddRange(["Rainbow", "Static color"]);
        mode.SelectedIndex = rainbow ? 0 : 1;
        void StoreColorMode() => values[parameter.Name] = ParameterValue.CreateColorMode(mode.SelectedIndex == 0, color.R, color.G, color.B);
        StoreColorMode();

        var staticColor = ColorButton("Color", color, selected => {
            color = selected;
            StoreColorMode();
            Apply(preset);
        });
        staticColor.Visible = !rainbow;
        mode.SelectedIndexChanged += (_, _) => {
            staticColor.Visible = mode.SelectedIndex == 1;
            StoreColorMode();
            SizePreview();
            Apply(preset);
        };
        configuration.Append(Theme.Label(parameter.Label));
        configuration.Append(mode);
        configuration.Append(staticColor);
    }

    private Button ColorButton(string label, Color color, Action<Color> change)
    {
        var button = new Button { AutoSize = true, Padding = new Padding(10, 4, 10, 4), Cursor = Cursors.Hand };
        Theme.StyleFlatButton(button, color, Theme.TextPrimary, Theme.Border);
        void PaintChoice() {
            button.Text = $"{label}    #{color.R:X2}{color.G:X2}{color.B:X2}";
            button.BackColor = color;
            button.ForeColor = color.GetBrightness() > .55f ? Color.Black : Color.White;
            button.FlatAppearance.MouseOverBackColor = color;
        }
        PaintChoice();
        button.Click += (_, _) => {
            using var picker = new ColorDialog { Color = color, FullOpen = true };
            if (picker.ShowDialog(this) != DialogResult.OK) return;
            color = picker.Color;
            PaintChoice();
            change(color);
        };
        return button;
    }

    private bool ApplyCustomLayout(List<ZoneAssignment> groups)
    {
        string result = RgbInterop.SetCustomLayout(JsonSerializer.Serialize(groups));
        if (result.StartsWith("Error", StringComparison.Ordinal))
        {
            RefreshSelection();
            Report(result);
            return false;
        }

        editingGroups = groups;
        keyboard.PreviewActive = groups.Count > 0;
        RefreshAssignments();
        SettingsManager.SaveActivePreset(groups.Count > 0 ? SavedCustomEffect.DraftId : "off");
        ClearStatus();
        return true;
    }

    private bool Apply(PresetMetadata preset)
    {
        if (syncing) return false;
        if (editing) {
            if (keyboard.Selection.Count == 0) return false;
            var updated = editingGroups.Select(g => new ZoneAssignment {
                Name = g.Name, Parameters = g.Parameters,
                Zones = g.Zones.Where(z => !keyboard.Selection.Contains(z)).ToList()
            }).Where(g => g.Zones.Count > 0).ToList();
            updated.Add(new ZoneAssignment { Name = preset.Name, Zones = keyboard.Selection.ToList(), Parameters = new(values) });
            return ApplyCustomLayout(updated);
        }
        string result = RgbInterop.SetPreset(preset.Name, JsonSerializer.Serialize(values));
        if (result.StartsWith("Error")) {
            ReloadPresetData();
            Report(result);
            return false;
        }
        settings.PresetTweaks[preset.Name] = new(values);
        SettingsManager.SaveActivePreset(preset.Name);
        ClearStatus();
        ShowSavedZones(preset);
        return true;
    }

    private void Report(string message)
    {
        status.Text = message;
        status.Visible = true;
        SizePreview();
    }

    private void ClearStatus()
    {
        status.Text = "";
        status.Visible = false;
        SizePreview();
    }
}
