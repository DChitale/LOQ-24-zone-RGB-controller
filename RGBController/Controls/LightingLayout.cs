namespace RGBController.Controls;

internal sealed class ControlStack : TableLayoutPanel
{
    public ControlStack(bool card = false)
    {
        ColumnCount = 1;
        ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        RowCount = 0;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        Dock = DockStyle.Top;
        Margin = Padding.Empty;
        BackColor = card ? Theme.Card : Theme.Background;
        Padding = card ? new Padding(16) : Padding.Empty;
    }

    public void Append(Control control)
    {
        var row = RowCount++;
        RowStyles.Add(new RowStyle(SizeType.AutoSize));
        control.Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top;
        Controls.Add(control, 0, row);
    }
}

internal sealed class ResponsiveColumns : TableLayoutPanel
{
    private readonly Control first;
    private readonly Control second;
    private readonly int stackBelow;
    private bool stacked;

    public ResponsiveColumns(Control first, Control second, int firstPercent, int stackBelow = 660)
    {
        this.first = first;
        this.second = second;
        this.stackBelow = stackBelow;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        Dock = DockStyle.Top;
        Margin = Padding.Empty;
        ColumnCount = 2;
        RowCount = 2;
        ColumnStyles.Add(new ColumnStyle(SizeType.Percent, firstPercent));
        ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100 - firstPercent));
        RowStyles.Add(new RowStyle(SizeType.AutoSize));
        RowStyles.Add(new RowStyle(SizeType.AutoSize));
        first.Margin = new Padding(0, 0, 16, 0);
        second.Margin = Padding.Empty;
        Controls.Add(first, 0, 0);
        Controls.Add(second, 1, 0);
    }

    protected override void OnSizeChanged(EventArgs e)
    {
        base.OnSizeChanged(e);
        bool narrow = Width < LogicalToDeviceUnits(stackBelow);
        if (second?.Parent != this || narrow == stacked) return;
        stacked = narrow;
        SuspendLayout();
        SetColumnSpan(first, 1);
        SetColumnSpan(second, 1);
        SetCellPosition(second, narrow ? new TableLayoutPanelCellPosition(0, 1) : new TableLayoutPanelCellPosition(1, 0));
        SetColumnSpan(first, narrow ? 2 : 1);
        SetColumnSpan(second, narrow ? 2 : 1);
        first.Margin = narrow ? new Padding(0, 0, 0, LogicalToDeviceUnits(12)) : new Padding(0, 0, LogicalToDeviceUnits(16), 0);
        ResumeLayout(true);
    }
}

internal sealed class ValueSlider : UserControl
{
    private readonly TrackBar slider;
    private readonly Label valueLabel;
    public ValueSlider(string label, int maximum, int value, Action<int> change)
    {
        AutoScaleMode = AutoScaleMode.Inherit;
        Height = 66;
        Margin = new Padding(0, 4, 0, 2);
        var caption = Theme.Label(label);
        valueLabel = Theme.Label("");
        valueLabel.ForeColor = Theme.Accent;
        valueLabel.TextAlign = ContentAlignment.MiddleRight;
        valueLabel.Dock = DockStyle.Fill;
        valueLabel.AutoSize = false;
        var labels = new TableLayoutPanel { Dock = DockStyle.Top, Height = 27, ColumnCount = 2, RowCount = 1 };
        labels.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        labels.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        valueLabel.MinimumSize = new Size(52, 0);
        caption.AutoEllipsis = true;
        caption.Dock = DockStyle.Fill;
        labels.Controls.Add(caption, 0, 0);
        labels.Controls.Add(valueLabel, 1, 0);
        slider = new TrackBar { AccessibleName = label, Minimum = 0, Maximum = Math.Max(1, maximum),
            Value = Math.Clamp(value, 0, Math.Max(1, maximum)), TickStyle = TickStyle.None,
            AutoSize = false, Height = 32, Dock = DockStyle.Bottom, BackColor = Theme.Card };
        Controls.Add(labels);
        Controls.Add(slider);
        void UpdateLabel() => valueLabel.Text = $"{(int)Math.Round(slider.Value * 100d / slider.Maximum)}%";
        UpdateLabel();
        slider.ValueChanged += (_, _) => { UpdateLabel(); change(slider.Value); };
    }

    protected override void OnBackColorChanged(EventArgs e)
    {
        base.OnBackColorChanged(e);
        if (slider != null) slider.BackColor = BackColor;
    }
}

internal sealed class EffectPicker : Button
{
    private readonly ContextMenuStrip menu = new();
    private readonly Button? removeButton;
    private Models.PresetMetadata? selected;
    public List<Models.PresetMetadata> Items { get; } = new();
    public event EventHandler? SelectionChangeCommitted;

    public Models.PresetMetadata? SelectedItem
    {
        get => selected;
        set
        {
            selected = value;
            Text = value?.DisplayName ?? "Choose an effect";
            if (removeButton != null)
            {
                bool removable = value != null && Models.SavedCustomEffect.IsCustom(value.Name);
                removeButton.Visible = removable;
                Padding = new Padding(Padding.Left, 0, LogicalToDeviceUnits(removable ? 52 : 24), 0);
            }
        }
    }

    public EffectPicker(Action? removeSelected = null)
    {
        Theme.StyleFlatButton(this, Theme.Field, Theme.TextPrimary, Theme.Border);
        Height = 36;
        TextAlign = ContentAlignment.MiddleLeft;
        AutoEllipsis = true;
        UseMnemonic = false;
        AccessibleRole = AccessibleRole.ButtonDropDown;
        Cursor = Cursors.Hand;
        Padding = new Padding(8, 0, 24, 0);
        Margin = new Padding(0, 0, 0, 6);
        if (removeSelected != null)
        {
            removeButton = new Button {
                Text = "×", AccessibleName = "Remove selected custom effect", Cursor = Cursors.Hand,
                Margin = Padding.Empty, Size = new Size(26, Height - 8),
                Location = new Point(Width - 52, 4),
                Anchor = AnchorStyles.Top | AnchorStyles.Right | AnchorStyles.Bottom
            };
            Theme.StyleFlatButton(removeButton, Theme.Field, Theme.TextPrimary);
            removeButton.Click += (_, _) => removeSelected();
            Controls.Add(removeButton);
        }
        SelectedItem = null;
        menu.BackColor = Theme.Card;
        menu.ForeColor = Theme.TextPrimary;
        menu.Font = Theme.FontBody;
        menu.Renderer = new ToolStripProfessionalRenderer(new MenuColors());
    }

    protected override void OnClick(EventArgs e)
    {
        base.OnClick(e);
        while (menu.Items.Count != 0) menu.Items[0].Dispose();
        foreach (var preset in Items)
        {
            var item = new ToolStripMenuItem { Text = MenuText(preset), Checked = preset == selected };
            item.Click += (_, _) =>
            {
                SelectedItem = preset;
                SelectionChangeCommitted?.Invoke(this, EventArgs.Empty);
            };
            menu.Items.Add(item);
        }
        if (menu.Items.Count == 0) return;
        menu.MinimumSize = new Size(Width, 0);
        menu.Show(this, new Point(0, Height));
    }

    private static string MenuText(Models.PresetMetadata preset) => preset.DisplayName.Replace("&", "&&");

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if (!Enabled)
        {
            var bounds = ClientRectangle;
            bounds.Inflate(-1, -1);
            using var fill = new SolidBrush(Theme.Field);
            e.Graphics.FillRectangle(fill, bounds);
            var textBounds = new Rectangle(12, 0, Math.Max(0, Width - 40), Height);
            TextRenderer.DrawText(e.Graphics, Text, Font, textBounds, Theme.TextMuted,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        }
        using var pen = new Pen(Enabled ? Theme.TextPrimary : Theme.TextMuted, 1.4f);
        int x = Width - LogicalToDeviceUnits(17), y = Height / 2;
        e.Graphics.DrawLines(pen, new[] { new Point(x - 4, y - 2), new Point(x, y + 2), new Point(x + 4, y - 2) });
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) menu.Dispose();
        base.Dispose(disposing);
    }

    private sealed class MenuColors : ProfessionalColorTable
    {
        public override Color ToolStripDropDownBackground => Theme.Card;
        public override Color ImageMarginGradientBegin => Theme.Card;
        public override Color ImageMarginGradientMiddle => Theme.Card;
        public override Color ImageMarginGradientEnd => Theme.Card;
        public override Color MenuBorder => Theme.Border;
        public override Color MenuItemSelected => Theme.Field;
        public override Color MenuItemBorder => Theme.Border;
        public override Color CheckBackground => Theme.Field;
        public override Color CheckSelectedBackground => Theme.Accent;
    }
}
