using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using RGBController.Interop;

namespace RGBController.Controls;

internal sealed class KeyboardPreview : Control
{
    internal const int ZoneCount = 24;
    private readonly Image layout = Image.FromFile(Path.Combine(AppContext.BaseDirectory, "Assets", "layout.png"));
    private readonly Bitmap glow = new(ZoneCount, 3);
    private readonly ImageAttributes legends = new();
    private readonly Models.Color[] frame = new Models.Color[ZoneCount];
    private readonly System.Windows.Forms.Timer refresh = new() { Interval = 40 };
    private readonly ToolTip tip = new();
    private readonly bool editable;
    private readonly HashSet<int> dragBase = new();
    private readonly HashSet<int> assignedZones = new();
    private int dragStart = -1;
    private int hover = -1;
    private int cursorZone;
    public SortedSet<int> Selection { get; } = new();
    public bool PreviewActive { get; set; } = true;
    public event Action? SelectionChanged;

    public void SelectZones(IEnumerable<int> zones)
    {
        var selection = zones.ToArray();
        Selection.Clear();
        Selection.UnionWith(selection);
        if (Selection.Count > 0) cursorZone = Selection.Min;
        Invalidate();
        SelectionChanged?.Invoke();
    }

    public void SetAssignedZones(IEnumerable<int> zones)
    {
        assignedZones.Clear();
        assignedZones.UnionWith(zones);
        Invalidate();
    }

    public bool IsAssigned(int zone) => assignedZones.Contains(zone);

    public KeyboardPreview(bool editable)
    {
        this.editable = editable;
        AccessibleName = editable ? "Select keyboard zones" : "Keyboard lighting preview";
        AccessibleDescription = editable ? "Drag to select zones. Hold Control to add a range. Use arrow keys and Space to select with the keyboard." : "";
        AccessibleRole = editable ? AccessibleRole.List : AccessibleRole.Graphic;
        SetStyle(ControlStyles.Selectable, editable);
        TabStop = editable;
        DoubleBuffered = true;
        ResizeRedraw = true;
        Margin = new Padding(0, 4, 0, 18);
        BackColor = Theme.Background;
        Cursor = editable ? Cursors.Cross : Cursors.Default;
        legends.SetColorMatrix(new ColorMatrix { Matrix40 = .23f, Matrix41 = .23f, Matrix42 = .23f });
        refresh.Tick += (_, _) => ReadFrame();
    }

    private unsafe void ReadFrame()
    {
        fixed (Models.Color* data = frame)
            if (RgbInterop.rgb_get_frame((IntPtr)data, frame.Length) == 1) Invalidate();
    }

    protected override void OnVisibleChanged(EventArgs e)
    {
        base.OnVisibleChanged(e);
        if (refresh != null) refresh.Enabled = Visible && IsHandleCreated;
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        refresh.Enabled = Visible;
    }

    private Rectangle KeyboardBounds()
    {
        float scale = Math.Min((Width - 8f) / layout.Width, (Height - 8f) / layout.Height);
        int w = Math.Max(1, (int)(layout.Width * scale)), h = Math.Max(1, (int)(layout.Height * scale));
        return new Rectangle((Width - w) / 2, (Height - h) / 2, w, h);
    }

    private int Hit(Point p, bool clamp)
    {
        var b = KeyboardBounds();
        return clamp || b.Contains(p) ? Math.Clamp((p.X - b.X) * ZoneCount / b.Width, 0, ZoneCount - 1) : -1;
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (!editable || e.Button != MouseButtons.Left || Hit(e.Location, false) < 0) return;
        Focus();
        dragStart = Hit(e.Location, false);
        dragBase.Clear();
        if (ModifierKeys.HasFlag(Keys.Control)) dragBase.UnionWith(Selection);
        Capture = true;
        SelectThrough(dragStart);
    }

    private void SelectThrough(int end)
    {
        cursorZone = end;
        var next = new SortedSet<int>(dragBase);
        for (int i = Math.Min(dragStart, end); i <= Math.Max(dragStart, end); i++) next.Add(i);
        if (Selection.SetEquals(next)) return;
        Selection.Clear();
        Selection.UnionWith(next);
        Invalidate();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (dragStart >= 0) SelectThrough(Hit(e.Location, true));
        int next = Hit(e.Location, false);
        if (next == hover) return;
        hover = next;
        tip.SetToolTip(this, hover < 0 ? "" : $"Zone {hover + 1}");
        Invalidate();
    }

    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = -1; Invalidate(); }
    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (dragStart < 0 || e.Button != MouseButtons.Left) return;
        SelectThrough(Hit(e.Location, true));
        Capture = false;
    }
    protected override void OnMouseCaptureChanged(EventArgs e)
    {
        base.OnMouseCaptureChanged(e);
        if (Capture || dragStart < 0) return;
        dragStart = -1;
        SelectionChanged?.Invoke();
    }

    protected override bool IsInputKey(Keys key) =>
        editable && (key & Keys.KeyCode) is Keys.Left or Keys.Right || base.IsInputKey(key);

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (!editable || e.KeyCode is not (Keys.Left or Keys.Right or Keys.Space)) return;
        if (e.KeyCode == Keys.Space) {
            if (!Selection.Remove(cursorZone)) Selection.Add(cursorZone);
        } else {
            cursorZone = Math.Clamp(cursorZone + (e.KeyCode == Keys.Left ? -1 : 1), 0, ZoneCount - 1);
            if (!e.Shift) Selection.Clear();
            Selection.Add(cursorZone);
        }
        e.SuppressKeyPress = true;
        SelectionChanged?.Invoke();
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var b = KeyboardBounds();
        for (int i = 0; i < frame.Length; i++) {
            var c = PreviewActive ? frame[i] : Models.Color.Black;
            glow.SetPixel(i, 0, Color.FromArgb(24, c.r, c.g, c.b));
            glow.SetPixel(i, 1, Color.FromArgb(155, c.r, c.g, c.b));
            glow.SetPixel(i, 2, Color.FromArgb(60, c.r, c.g, c.b));
        }
        e.Graphics.InterpolationMode = InterpolationMode.HighQualityBilinear;
        e.Graphics.DrawImage(glow, b);
        e.Graphics.DrawImage(layout, b, 0, 0, layout.Width, layout.Height, GraphicsUnit.Pixel, legends);
        using var selected = new SolidBrush(Color.FromArgb(43, Theme.Accent));
        using var edge = new Pen(Color.FromArgb(85, Theme.TextMuted));
        using var assigned = new Pen(Color.FromArgb(150, Theme.Accent));
        using var focus = new Pen(Theme.Accent);
        for (int i = 0; i < ZoneCount; i++) {
            int x = b.Left + i * b.Width / ZoneCount;
            int width = b.Left + (i + 1) * b.Width / ZoneCount - x;
            if (width < 2) continue;
            var zone = new Rectangle(x, b.Top, width - 1, b.Height - 1);
            if (editable && Selection.Contains(i)) e.Graphics.FillRectangle(selected, zone);
            if (editable || hover == i)
            {
                var outline = IsAssigned(i) ? assigned : edge;
                if (hover == i || (editable && Focused && cursorZone == i) || Selection.Contains(i)) outline = focus;
                e.Graphics.DrawRectangle(outline, zone);
            }
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) { refresh.Dispose(); tip.Dispose(); legends.Dispose(); glow.Dispose(); layout.Dispose(); }
        base.Dispose(disposing);
    }
}
