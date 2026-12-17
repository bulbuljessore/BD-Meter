using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace BDMeter;

/// <summary>Colours and helpers shared by the rounded input fields.</summary>
static class Field
{
    public const int Radius = 9;
    public static Color Fill => Theme.Dark ? Color.FromArgb(24, 44, 36) : Color.White;
    public static Color FillHot => Theme.Dark ? Color.FromArgb(30, 54, 44) : Color.FromArgb(248, 252, 250);
    public static Color Border(bool hot, bool focus) =>
        focus ? Theme.Accent : hot ? Mix(Theme.Line, Theme.Accent, 0.45f) : Theme.Line;
    public static Color Mix(Color a, Color b, float t) =>
        Color.FromArgb((int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
    public static Font Icons(float size) => new("Segoe Fluent Icons", size);
    public const string ChevronDown = "", ChevronUp = "";

    /// <summary>Draws the rounded field box (background behind it, fill, border).</summary>
    public static void Box(Graphics g, Control c, bool hot, bool focus)
    {
        Theme.PaintBehind(g, c, new Rectangle(0, 0, c.Width, c.Height));
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var r = new RectangleF(0.5f, 0.5f, c.Width - 1.5f, c.Height - 1.5f);
        using var path = Theme.RoundPath(r, Radius);
        using (var b = new SolidBrush(hot ? FillHot : Fill)) g.FillPath(b, path);
        using (var p = new Pen(Border(hot, focus), focus ? 1.6f : 1f)) g.DrawPath(p, path);
        g.SmoothingMode = SmoothingMode.Default;
    }

    /// <summary>Wheel turns over a field scroll the page instead of changing the value by accident.</summary>
    public static bool PassWheelToPage(Control c, int delta)
    {
        for (var p = c.Parent; p != null; p = p.Parent)
            if (p is WashPanel w && w.AutoScroll) { w.Wheel(delta); return true; }
        return false;
    }
}

/// <summary>Drop-down list drawn as a rounded field with a soft chevron.</summary>
public class RoundCombo : ComboBox
{
    bool _hot;
    /// <summary>Optional: draws the chosen value in the closed box (font picker shows its tag).</summary>
    public Action<Graphics, Rectangle>? DrawValue;

    public RoundCombo()
    {
        DropDownStyle = ComboBoxStyle.DropDownList;
        DrawMode = DrawMode.OwnerDrawFixed;
        FlatStyle = FlatStyle.Flat;
        IntegralHeight = false;
        Cursor = Cursors.Hand;
    }

    protected override void OnMouseEnter(EventArgs e) { _hot = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hot = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
    protected override void OnDropDown(EventArgs e) { Invalidate(); base.OnDropDown(e); }
    protected override void OnDropDownClosed(EventArgs e) { Invalidate(); base.OnDropDownClosed(e); }
    protected override void OnSelectedIndexChanged(EventArgs e) { Invalidate(); base.OnSelectedIndexChanged(e); }

    [StructLayout(LayoutKind.Sequential)]
    struct PAINTSTRUCT { public IntPtr hdc; public int fErase; public int l, t, r, b; public int fRestore, fIncUpdate; [MarshalAs(UnmanagedType.ByValArray, SizeConst = 32)] public byte[] rgb; }
    [DllImport("user32.dll")] static extern IntPtr BeginPaint(IntPtr h, out PAINTSTRUCT ps);
    [DllImport("user32.dll")] static extern bool EndPaint(IntPtr h, ref PAINTSTRUCT ps);

    protected override void WndProc(ref Message m)
    {
        const int WM_PAINT = 0x000F, WM_ERASEBKGND = 0x0014, WM_MOUSEWHEEL = 0x020A;
        if (m.Msg == WM_MOUSEWHEEL && !DroppedDown)
        {
            if (Field.PassWheelToPage(this, (short)((long)m.WParam >> 16))) return;
        }
        if (m.Msg == WM_ERASEBKGND) { m.Result = (IntPtr)1; return; }
        if (m.Msg == WM_PAINT)
        {
            var hdc = BeginPaint(Handle, out var ps);
            try
            {
                if (Width > 0 && Height > 0)
                {
                    // a real GDI back buffer, so text gets proper ClearType (a GDI+ bitmap gave rough, heavy text)
                    using var buf = BufferedGraphicsManager.Current.Allocate(hdc, new Rectangle(0, 0, Width, Height));
                    PaintField(buf.Graphics);
                    buf.Render();
                }
            }
            catch { }
            finally { EndPaint(Handle, ref ps); }
            return;
        }
        base.WndProc(ref m);
    }

    void PaintField(Graphics g)
    {
        bool open = DroppedDown;
        Field.Box(g, this, _hot || open, Focused || open);
        var text = new Rectangle(12, 0, Width - 40, Height);
        if (DrawValue != null) DrawValue(g, text);
        else
            TextRenderer.DrawText(g, SelectedItem?.ToString() ?? "", Font, text, Theme.Text,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        using var icon = Field.Icons(8f);
        TextRenderer.DrawText(g, open ? Field.ChevronUp : Field.ChevronDown, icon, new Rectangle(Width - 32, 0, 24, Height),
            _hot || open ? Theme.Accent : Theme.Muted, TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter);
    }
}

/// <summary>Number box: rounded field with a typed value and small up / down arrows on the right.</summary>
public class RoundNumber : Control
{
    readonly TextBox _box;
    decimal _value, _min, _max = 100, _inc = 1;
    int _dec;
    bool _hot;
    int _press;                      // +1 up arrow held, -1 down arrow held, 0 none
    int _hover;                      // which arrow the mouse is over
    readonly System.Windows.Forms.Timer _repeat = new() { Interval = 400 };
    public event EventHandler? ValueChanged;

    public RoundNumber()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor | ControlStyles.Selectable, true);
        BackColor = Color.Transparent;
        _box = new TextBox { BorderStyle = BorderStyle.None, TextAlign = HorizontalAlignment.Left };
        _box.GotFocus += (_, _) => Invalidate();
        _box.LostFocus += (_, _) => { Commit(); Invalidate(); };
        _box.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Enter) { Commit(); e.SuppressKeyPress = true; }
            else if (e.KeyCode == Keys.Up) { Step(1); e.Handled = true; }
            else if (e.KeyCode == Keys.Down) { Step(-1); e.Handled = true; }
        };
        _box.MouseWheel += (_, e) => Field.PassWheelToPage(this, e.Delta);
        _box.MouseEnter += (_, _) => { _hot = true; Invalidate(); };
        Controls.Add(_box);
        _repeat.Tick += (_, _) => { _repeat.Interval = 60; if (_press != 0) Step(_press); else _repeat.Stop(); };
        Size = new Size(110, 34);
        Cursor = Cursors.IBeam;
        ShowText();
    }

    public decimal Minimum { get => _min; set { _min = value; Value = _value; } }
    public decimal Maximum { get => _max; set { _max = value; Value = _value; } }
    public decimal Increment { get => _inc; set => _inc = value; }
    public int DecimalPlaces { get => _dec; set { _dec = value; ShowText(); } }
    public decimal Value
    {
        get => _value;
        set
        {
            var v = Math.Round(Math.Clamp(value, _min, _max), _dec);
            bool changed = v != _value;
            _value = v; ShowText();
            if (changed) ValueChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    void ShowText() { if (_box != null) _box.Text = _value.ToString("F" + _dec, System.Globalization.CultureInfo.InvariantCulture); }
    void Step(int dir) => Value = _value + dir * _inc;
    void Commit()
    {
        if (decimal.TryParse(_box.Text.Trim(), System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture, out var v)) Value = v;
        else ShowText();
    }

    Rectangle UpRect => new(Width - 30, 3, 26, Height / 2 - 3);
    Rectangle DownRect => new(Width - 30, Height / 2, 26, Height / 2 - 3);

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        _box.Font = Font;
        _box.BackColor = _hot ? Field.FillHot : Field.Fill;
        _box.ForeColor = Theme.Text;
        _box.SetBounds(11, (Height - _box.PreferredHeight) / 2 + 1, Width - 46, _box.PreferredHeight);
    }
    protected override void OnFontChanged(EventArgs e) { base.OnFontChanged(e); PerformLayout(); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        bool focus = _box.Focused;
        Field.Box(g, this, _hot, focus);
        _box.BackColor = _hot ? Field.FillHot : Field.Fill;
        // a thin divider, then the two arrows
        using (var p = new Pen(Theme.Line)) g.DrawLine(p, Width - 32, 7, Width - 32, Height - 8);
        using var icon = Field.Icons(7f);
        Arrow(g, icon, Field.ChevronUp, UpRect, 1);
        Arrow(g, icon, Field.ChevronDown, DownRect, -1);
    }

    void Arrow(Graphics g, Font icon, string glyph, Rectangle r, int dir)
    {
        bool atEnd = dir > 0 ? _value >= _max : _value <= _min;
        if (_press == dir || _hover == dir)
        {
            using var b = new SolidBrush(Color.FromArgb(_press == dir ? 60 : 30, Theme.Accent));
            using var path = Theme.RoundPath(new RectangleF(r.X + 2, r.Y + 1, r.Width - 4, r.Height - 2), 5);
            g.SmoothingMode = SmoothingMode.AntiAlias; g.FillPath(b, path); g.SmoothingMode = SmoothingMode.Default;
        }
        var col = atEnd ? Color.FromArgb(90, Theme.Muted) : (_hover == dir ? Theme.Accent : Theme.Muted);
        TextRenderer.DrawText(g, glyph, icon, r, col, TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter);
    }

    int HitArrow(Point p) => UpRect.Contains(p) ? 1 : DownRect.Contains(p) ? -1 : 0;

    protected override void OnMouseMove(MouseEventArgs e)
    {
        int h = HitArrow(e.Location);
        Cursor = h != 0 ? Cursors.Hand : Cursors.IBeam;
        if (h != _hover || !_hot) { _hover = h; _hot = true; Invalidate(); }
        base.OnMouseMove(e);
    }
    protected override void OnMouseLeave(EventArgs e)
    {
        if (!ClientRectangle.Contains(PointToClient(MousePosition))) { _hot = false; _hover = 0; _press = 0; _repeat.Stop(); Invalidate(); }
        base.OnMouseLeave(e);
    }
    protected override void OnMouseDown(MouseEventArgs e)
    {
        int h = HitArrow(e.Location);
        if (h != 0 && e.Button == MouseButtons.Left)
        {
            Commit(); _press = h; Step(h);
            _repeat.Interval = 400; _repeat.Start();
            Invalidate();
        }
        else _box.Focus();
        base.OnMouseDown(e);
    }
    protected override void OnMouseUp(MouseEventArgs e) { _press = 0; _repeat.Stop(); Invalidate(); base.OnMouseUp(e); }
    protected override void OnMouseWheel(MouseEventArgs e) { if (e is HandledMouseEventArgs h) h.Handled = true; Field.PassWheelToPage(this, e.Delta); }
    protected override void OnGotFocus(EventArgs e) { _box.Focus(); base.OnGotFocus(e); }
    protected override void Dispose(bool disposing) { if (disposing) _repeat.Dispose(); base.Dispose(disposing); }
}

/// <summary>Rounded button: plain (outlined) or filled with the accent colour.</summary>
public class RoundButton : Button
{
    bool _hot, _down;
    public bool Primary { get; set; }
    /// <summary>When set, the button is a colour swatch.</summary>
    public Color? Swatch { get; set; }

    public RoundButton()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Color.Transparent;
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        Cursor = Cursors.Hand;
    }

    protected override void OnMouseEnter(EventArgs e) { _hot = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hot = false; _down = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { _down = true; Invalidate(); base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { _down = false; Invalidate(); base.OnMouseUp(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        Theme.PaintBehind(g, this, ClientRectangle);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        using var path = Theme.RoundPath(r, Math.Min(Field.Radius, Height / 2f));
        Color fill, border, text;
        if (Swatch is Color sw) { fill = sw; border = _hot ? Theme.Accent : Theme.Line; text = Color.Empty; }
        else if (Primary)
        {
            fill = _down ? Field.Mix(Theme.Accent, Color.Black, 0.18f) : _hot ? Field.Mix(Theme.Accent, Color.White, 0.12f) : Theme.Accent;
            border = fill; text = Color.White;
        }
        else
        {
            fill = _down ? Field.Mix(Field.Fill, Theme.Accent, 0.12f) : _hot ? Field.FillHot : Field.Fill;
            border = Field.Border(_hot, Focused && ShowFocusCues); text = Theme.Text;
        }
        using (var b = new SolidBrush(fill)) g.FillPath(b, path);
        using (var p = new Pen(border, Swatch != null && _hot ? 2f : 1f)) g.DrawPath(p, path);
        g.SmoothingMode = SmoothingMode.Default;
        if (text != Color.Empty)
            TextRenderer.DrawText(g, Text, Font, ClientRectangle, text, TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPrefix);
    }
}
