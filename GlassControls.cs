using System.Drawing.Drawing2D;
using System.Drawing.Text;

namespace BDMeter;

/// <summary>A glass surface (card or sidebar) that can paint part of itself behind a child control.</summary>
public interface IGlassSurface { void PaintSurface(Graphics g, Rectangle source, Point dest); }

static class Buffered
{
    public static void On(Control c, Action<ControlStyles, bool> set)
    {
        set(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.SupportsTransparentBackColor, true);
    }
}

/// <summary>Layout containers and text that draw their see-through background from cache into a back buffer.</summary>
public class BFlow : FlowLayoutPanel
{
    public BFlow() { Buffered.On(this, SetStyle); BackColor = Color.Transparent; }
    protected override void OnPaintBackground(PaintEventArgs e) => Theme.PaintBehind(e.Graphics, this, e.ClipRectangle);
    protected override void OnMove(EventArgs e) { if (!WashPanel.Scrolling) base.OnMove(e); }
}
public class BTable : TableLayoutPanel
{
    public BTable() { Buffered.On(this, SetStyle); BackColor = Color.Transparent; }
    protected override void OnPaintBackground(PaintEventArgs e) => Theme.PaintBehind(e.Graphics, this, e.ClipRectangle);
    protected override void OnMove(EventArgs e) { if (!WashPanel.Scrolling) base.OnMove(e); }
}
public class BPanel : Panel
{
    public BPanel() { Buffered.On(this, SetStyle); BackColor = Color.Transparent; }
    protected override void OnPaintBackground(PaintEventArgs e) => Theme.PaintBehind(e.Graphics, this, e.ClipRectangle);
    protected override void OnMove(EventArgs e) { if (!WashPanel.Scrolling) base.OnMove(e); }
}
public class BLabel : Label
{
    public BLabel() { Buffered.On(this, SetStyle); BackColor = Color.Transparent; }
    protected override void OnPaintBackground(PaintEventArgs e) => Theme.PaintBehind(e.Graphics, this, e.ClipRectangle);
}
public class BCheck : CheckBox
{
    public BCheck() { Buffered.On(this, SetStyle); BackColor = Color.Transparent; }
}

/// <summary>Base for see-through controls: paints the window's colour wash, then the control on top.</summary>
public abstract class GlassControl : Control
{
    protected GlassControl()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Color.Transparent;
    }
    protected override void OnPaintBackground(PaintEventArgs e) => Theme.PaintBehind(e.Graphics, this, e.ClipRectangle);
}

/// <summary>Frosted glass card that can hold other controls.</summary>
public class GlassPanel : Panel, IGlassSurface
{
    public void PaintSurface(Graphics g, Rectangle source, Point dest) =>
        Theme.Blit(g, Theme.CardLayer(Width, Height, Radius, Solid), new Rectangle(dest, source.Size), source, false);
    public bool Solid { get; set; }
    public int Radius { get; set; } = 14;
    public GlassPanel()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Color.Transparent;
    }
    protected override void OnPaintBackground(PaintEventArgs e)
    {
        Theme.PaintGlass(e.Graphics, this, e.ClipRectangle, Radius, Solid);
    }
    protected override void OnMove(EventArgs e) { if (!WashPanel.Scrolling) base.OnMove(e); }
}

/// <summary>Panel that shows the colour wash behind it (pages and layout rows).</summary>
public class WashPanel : Panel
{
    public WashPanel()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Color.Transparent;
    }
    protected override void OnPaintBackground(PaintEventArgs e) => Theme.PaintBackdrop(e.Graphics, this, e.ClipRectangle);
    public WashPanel(bool scrolls) : this() { }

    // Smooth wheel scrolling: eases to the target in a few frames, then always stops.
    System.Windows.Forms.Timer? _anim;
    int _target, _frames;
    public bool Animating => _anim?.Enabled == true;
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, IntPtr l);
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool RedrawWindow(IntPtr h, IntPtr rect, IntPtr rgn, uint flags);

    int MaxScroll => Math.Max(0, VerticalScroll.Maximum - VerticalScroll.LargeChange + 1);
    int Pos => -AutoScrollPosition.Y;

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        if (!AutoScroll || !VerticalScroll.Visible || MaxScroll <= 0) { base.OnMouseWheel(e); return; }
        if (e is HandledMouseEventArgs h) h.Handled = true;
        Wheel(e.Delta);
    }

    /// <summary>Scrolls smoothly by one wheel notch (also used by fields that pass the wheel on).</summary>
    public void Wheel(int delta)
    {
        if (!AutoScroll || !VerticalScroll.Visible || MaxScroll <= 0 || delta == 0) return;
        int step = (int)(110 * DeviceDpi / 96f) * -Math.Sign(delta);
        _target = Math.Clamp((Animating ? _target : Pos) + step, 0, MaxScroll);
        _frames = 0;
        if (_anim == null) { _anim = new System.Windows.Forms.Timer { Interval = 15 }; _anim.Tick += (_, _) => Step(); }
        _anim.Start();
    }

    void Step()
    {
        int cur = Pos, diff = _target - cur;
        if (Math.Abs(diff) <= 1 || ++_frames > 30 || !Visible) { _anim!.Stop(); if (Math.Abs(diff) > 1 && Visible) MoveTo(_target); return; }
        int next = cur + (int)Math.Round(diff * 0.35) + Math.Sign(diff);
        MoveTo(next);
        if (Pos == cur) _anim!.Stop();      // could not move any further: stop, never spin
    }

    public static bool Scrolling;
    void MoveTo(int y)
    {
        // Windows copies the pixels that stay on screen; only the newly shown strip is painted
        Scrolling = true;
        try { AutoScrollPosition = new Point(0, Math.Clamp(y, 0, MaxScroll)); }
        finally { Scrolling = false; }
        Update();
    }

    protected override void Dispose(bool disposing) { if (disposing) _anim?.Dispose(); base.Dispose(disposing); }
}

/// <summary>Glass title bar drawn by BD Meter itself, with its own minimise, maximise and close buttons.</summary>
public sealed class TitleBar : Control
{
    readonly Form _f;
    int _hot = -1, _down = -1;
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool ReleaseCapture();
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, IntPtr l);

    public TitleBar(Form f)
    {
        _f = f;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        Dock = DockStyle.Top;
        Height = (int)(34 * f.DeviceDpi / 96f);
        f.Resize += (_, _) => Invalidate();
    }

    int BtnW => (int)(46 * DeviceDpi / 96f);
    Rectangle Btn(int i) => new(Width - BtnW * (3 - i), 0, BtnW, Height);   // 0 min, 1 max, 2 close
    int Hit(Point p) { for (int i = 0; i < 3; i++) if (Btn(i).Contains(p)) return i; return -1; }

    protected override void WndProc(ref Message m)
    {
        // let the window's top edge stay a resize handle
        if (m.Msg == 0x84 && _f.WindowState == FormWindowState.Normal)
        {
            var p = PointToClient(new Point(unchecked((short)(long)m.LParam), unchecked((short)((long)m.LParam >> 16))));
            if (p.Y < 5) { m.Result = (IntPtr)(-1); return; }      // HTTRANSPARENT
        }
        base.WndProc(ref m);
    }

    protected override void OnMouseMove(MouseEventArgs e) { int h = Hit(e.Location); if (h != _hot) { _hot = h; Invalidate(); } base.OnMouseMove(e); }
    protected override void OnMouseLeave(EventArgs e) { _hot = -1; Invalidate(); base.OnMouseLeave(e); }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left) return;
        _down = Hit(e.Location);
        if (_down >= 0) { Invalidate(); return; }
        if (e.Clicks == 2) { Toggle(); return; }
        ReleaseCapture();
        SendMessage(_f.Handle, 0xA1, (IntPtr)2, IntPtr.Zero);       // WM_NCLBUTTONDOWN on the caption: drag, snap
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        int h = Hit(e.Location);
        if (_down >= 0 && h == _down)
        {
            if (h == 0) _f.WindowState = FormWindowState.Minimized;
            else if (h == 1) Toggle();
            else _f.Close();
        }
        _down = -1; Invalidate();
    }

    void Toggle() => _f.WindowState = _f.WindowState == FormWindowState.Maximized ? FormWindowState.Normal : FormWindowState.Maximized;

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        Theme.PaintBackdrop(e.Graphics, this, e.ClipRectangle);
        using var b = new SolidBrush(Theme.Dark ? Color.FromArgb(70, 8, 10, 16) : Color.FromArgb(120, 255, 255, 255));
        e.Graphics.FillRectangle(b, e.ClipRectangle);
        using var p = new Pen(Theme.Dark ? Color.FromArgb(40, 255, 255, 255) : Color.FromArgb(220, 255, 255, 255));
        e.Graphics.DrawLine(p, 0, Height - 1, Width, Height - 1);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        float k = DeviceDpi / 96f;
        bool active = Form.ActiveForm == _f;
        using (var f = Theme.Font(9f))
            TextRenderer.DrawText(g, _f.Text, f, new Rectangle((int)(14 * k), 0, Width / 2, Height), active ? Theme.Text : Theme.Muted,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left);
        string[] glyphs = { "\uE921", _f.WindowState == FormWindowState.Maximized ? "\uE923" : "\uE922", "\uE8BB" };
        using var icon = new Font("Segoe Fluent Icons", 7.5f);
        for (int i = 0; i < 3; i++)
        {
            var r = Btn(i);
            bool hot = _hot == i, down = _down == i;
            if (hot || down)
            {
                var c = i == 2 ? Color.FromArgb(down ? 200 : 255, 196, 43, 28)
                               : Theme.Dark ? Color.FromArgb(down ? 40 : 26, 255, 255, 255) : Color.FromArgb(down ? 40 : 24, 0, 0, 0);
                using var hb = new SolidBrush(c); g.FillRectangle(hb, r);
            }
            var fg = i == 2 && hot ? Color.White : active ? Theme.Text : Theme.Muted;
            TextRenderer.DrawText(g, glyphs[i], icon, r, fg, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }
    }
}

/// <summary>Sidebar: a frosted strip over the colour wash.</summary>
public sealed class GlassSide : WashPanel, IGlassSurface
{
    public void PaintSurface(Graphics g, Rectangle source, Point dest)
    {
        using var b = new SolidBrush(Theme.Dark ? Color.FromArgb(70, 8, 10, 16) : Color.FromArgb(120, 255, 255, 255));
        g.FillRectangle(b, new Rectangle(dest, source.Size));
    }
    protected override void OnPaintBackground(PaintEventArgs e)
    {
        base.OnPaintBackground(e);
        var g = e.Graphics;
        using (var b = new SolidBrush(Theme.Dark ? Color.FromArgb(70, 8, 10, 16) : Color.FromArgb(120, 255, 255, 255)))
            g.FillRectangle(b, ClientRectangle);
        using var p = new Pen(Theme.Dark ? Color.FromArgb(40, 255, 255, 255) : Color.FromArgb(220, 255, 255, 255));
        g.DrawLine(p, Width - 1, 0, Width - 1, Height);
    }
}

/// <summary>One sidebar item: glass pill when chosen, soft glow on hover.</summary>
public sealed class NavItem : GlassControl
{
    public bool Selected { get => _sel; set { _sel = value; Invalidate(); } }
    bool _sel, _hot;
    public NavItem() { Cursor = Cursors.Hand; Height = 42; }
    protected override void OnMouseEnter(EventArgs e) { _hot = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hot = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var r = new RectangleF(2, 3, Width - 4, Height - 6);
        if (_sel || _hot)
        {
            using var p = Theme.RoundPath(r, 11);
            using var fb = new SolidBrush(_sel ? (Theme.Dark ? Color.FromArgb(40, 255, 255, 255) : Color.FromArgb(215, 255, 255, 255))
                                               : (Theme.Dark ? Color.FromArgb(18, 255, 255, 255) : Color.FromArgb(110, 255, 255, 255)));
            g.FillPath(fb, p);
            if (_sel)
            {
                using var ep = new Pen(Theme.Dark ? Color.FromArgb(50, 255, 255, 255) : Color.FromArgb(40, 30, 60, 110)); g.DrawPath(ep, p);
                using var ab = new SolidBrush(Theme.Accent);
                using var bar = Theme.RoundPath(new RectangleF(r.X + 8, r.Y + 10, 4, r.Height - 20), 2);
                g.FillPath(ab, bar);
            }
        }
        using var f = Theme.Font(10.5f, _sel);
        TextRenderer.DrawText(g, Text, f, new Rectangle(24, 0, Width - 28, Height), _sel ? Theme.Text : Theme.Muted,
            TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
    }
}

/// <summary>Segmented switch: glass track with a blue pill on the chosen option.</summary>
public sealed class Segmented : GlassControl
{
    readonly string[] _items;
    int _sel, _hot = -1;
    public event Action<int>? Changed;
    public int SelectedIndex { get => _sel; set { _sel = value; Invalidate(); } }

    public Segmented(string[] items, int sel, float fontSize = 9.5f)
    {
        _items = items.Select(Lang.T).ToArray(); _sel = sel; Cursor = Cursors.Hand;
        Font = Theme.Font(fontSize, true);
        _w = items.Select(it => TextRenderer.MeasureText(it, Font).Width + 28).ToArray();
        Size = new Size(_w.Sum() + 8, Font.Height + 18);
    }

    readonly int[] _w;
    RectangleF Seg(int i)
    {
        float x = 4;
        for (int k = 0; k < i; k++) x += _w[k];
        return new RectangleF(x, 4, _w[i], Height - 8);
    }

    int HitTest(Point p) { for (int i = 0; i < _items.Length; i++) if (Seg(i).Contains(p)) return i; return -1; }
    protected override void OnMouseMove(MouseEventArgs e) { int h = HitTest(e.Location); if (h != _hot) { _hot = h; Invalidate(); } base.OnMouseMove(e); }
    protected override void OnMouseLeave(EventArgs e) { _hot = -1; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseClick(MouseEventArgs e)
    {
        int h = HitTest(e.Location);
        if (h >= 0 && h != _sel) { _sel = h; Invalidate(); Changed?.Invoke(h); }
        base.OnMouseClick(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var track = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        using (var tp = Theme.RoundPath(track, track.Height / 2))
        {
            using var tb = new SolidBrush(Theme.Dark ? Color.FromArgb(22, 255, 255, 255) : Color.FromArgb(140, 255, 255, 255));
            g.FillPath(tb, tp);
            using var tpn = new Pen(Theme.Dark ? Color.FromArgb(40, 255, 255, 255) : Color.FromArgb(35, 30, 60, 110));
            g.DrawPath(tpn, tp);
        }
        for (int i = 0; i < _items.Length; i++)
        {
            var r = Seg(i);
            Theme.PaintPill(g, r, i == _sel, i == _hot);
            TextRenderer.DrawText(g, _items[i], Font, Rectangle.Round(r), i == _sel ? Color.White : Theme.Muted,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }
    }
}

/// <summary>Shows how the taskbar speed will look with the chosen font and size.</summary>
public sealed class WidgetPreview : GlassControl
{
    public float FontSize = 9f;
    public bool Bold;
    public WidgetPreview() { Size = new Size(460, 86); }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        int half = (Width - 12) / 2;
        for (int i = 0; i < 2; i++)
        {
            bool dark = i == 0;
            var r = new RectangleF(i * (half + 12), 0, half, Height - 2);
            using (var p = Theme.RoundPath(r, 10))
            using (var b = new SolidBrush(dark ? Color.FromArgb(32, 32, 36) : Color.FromArgb(238, 238, 240)))
            { g.FillPath(b, p); using var pn = new Pen(Color.FromArgb(40, 0, 0, 0)); g.DrawPath(pn, p); }
            using var f = Bold ? Theme.Font(FontSize, true) : Theme.Font(FontSize);
            float lh = f.GetHeight(g);
            float y = r.Y + (r.Height - lh * 2) / 2;
            using var tb = new SolidBrush(dark ? Color.FromArgb(245, 245, 245) : Color.FromArgb(32, 32, 32));
            using var db = new SolidBrush(Palette.Down); using var ub = new SolidBrush(Palette.Up);
            float x = r.X + 18, aw = g.MeasureString("↓ ", f).Width;
            g.DrawString("↓", f, db, x, y); g.DrawString("12.4 Mbps", f, tb, x + aw, y);
            g.DrawString("↑", f, ub, x, y + lh); g.DrawString("860.0 kbps", f, tb, x + aw, y + lh);
            using var sf = Theme.Font(8f);
            using var mb = new SolidBrush(dark ? Color.FromArgb(150, 255, 255, 255) : Color.FromArgb(150, 0, 0, 0));
            var cap = Lang.T(dark ? "Dark taskbar" : "Light taskbar");
            var cs = g.MeasureString(cap, sf);
            g.DrawString(cap, sf, mb, r.Right - cs.Width - 12, r.Bottom - cs.Height - 8);
        }
    }
}
