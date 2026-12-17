using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace BDMeter;

/// <summary>
/// A small transparent window that sits on the Windows 11 taskbar, just left of the system tray.
/// Drawn with per-pixel alpha so it blends with the taskbar in light and dark themes.
/// </summary>
public sealed class TaskbarWidget : Form
{
    const int WS_EX_LAYERED = 0x80000, WS_EX_TOOLWINDOW = 0x80, WS_EX_TOPMOST = 0x8, WS_EX_NOACTIVATE = 0x08000000;
    static readonly IntPtr HWND_TOPMOST = new(-1);
    const uint SWP_NOSIZE = 1, SWP_NOMOVE = 2, SWP_NOACTIVATE = 0x10, SWP_SHOWWINDOW = 0x40;

    readonly Settings _s;
    readonly System.Windows.Forms.Timer _keepOnTop = new() { Interval = 250 };
    delegate void WinEventProc(IntPtr hook, uint evt, IntPtr hwnd, int idObj, int idChild, uint thread, uint time);
    readonly WinEventProc _hookProc;
    IntPtr _hook = IntPtr.Zero;
    double _down, _up;
    List<double> _dh = new(), _uh = new();
    public Rectangle LastRect { get; private set; }
    public int TaskbarTop { get; private set; }

    public TaskbarWidget(Settings s)
    {
        _s = s;
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        TopMost = true;
        _keepOnTop.Tick += (_, _) => RaiseToTop();
        _hookProc = (_, _, _, _, _, _, _) => RaiseToTop();
        HandleCreated += (_, _) =>
        {
            _keepOnTop.Start();
            _hook = SetWinEventHook(3 /*foreground changed*/, 3, IntPtr.Zero, _hookProc, 0, 0, 0 /*out of context*/);
        };
        HandleDestroyed += (_, _) =>
        {
            _keepOnTop.Stop();
            if (_hook != IntPtr.Zero) { UnhookWinEvent(_hook); _hook = IntPtr.Zero; }
        };
    }

    void RaiseToTop()
    {
        if (!IsHandleCreated || !Visible) return;
        SetWindowPos(Handle, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
    }

    protected override bool ShowWithoutActivation => true;

    // Hold Ctrl and drag the widget to move it anywhere along the taskbar
    bool _dragging; Point _dragStart; int _ox, _oy;
    public bool JustDragged { get; private set; }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        JustDragged = false;
        if (e.Button == MouseButtons.Left && (ModifierKeys & Keys.Control) != 0)
        { _dragging = true; Capture = true; _dragStart = Cursor.Position; _ox = _s.OffsetX; _oy = _s.OffsetY; }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (!_dragging) return;
        var p = Cursor.Position;
        _s.OffsetX = _ox + p.X - _dragStart.X; _s.OffsetY = _oy + p.Y - _dragStart.Y;
        JustDragged = true; Render();
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (_dragging) { _dragging = false; Capture = false; if (JustDragged) _s.Save(); }
    }

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= WS_EX_LAYERED | WS_EX_TOOLWINDOW | WS_EX_TOPMOST | WS_EX_NOACTIVATE;
            return cp;
        }
    }

    public void SetRates(double down, double up, List<double>? dh = null, List<double>? uh = null)
    {
        _down = down; _up = up;
        int n = Math.Clamp(_s.GraphSeconds, 30, 120);
        if (dh != null) _dh = dh.TakeLast(n).ToList();
        if (uh != null) _uh = uh.TakeLast(n).ToList();
        Refresh();
    }

    public static bool IsLightTaskbarTheme() => IsLightTaskbar();

    public new void Refresh()
    {
        if (!_s.ShowTaskbar || IsFullscreenAppActive()) { if (Visible) Hide(); return; }
        if (!Visible) Show();
        Render();
    }

    static bool IsLightTaskbar()
    {
        try
        {
            using var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            return (k?.GetValue("SystemUsesLightTheme") as int? ?? 0) == 1;
        }
        catch { return false; }
    }

    void Render()
    {
        using var bmp = BuildBitmap(out float scale);
        PlaceAndPaint(bmp, bmp.Width, bmp.Height, scale);
    }

    internal Bitmap BuildBitmap(out float scale)
    {
        float dpi = Math.Max(96, DeviceDpi);
        scale = dpi / 96f;

        using var probe = new Bitmap(1, 1);
        probe.SetResolution(dpi, dpi);
        using var font = Theme.Font(_s.FontSize, _s.WidgetBold);
        var fmt = StringFormat.GenericTypographic;
        fmt.FormatFlags |= StringFormatFlags.MeasureTrailingSpaces | StringFormatFlags.NoWrap;

        float rowH, arrowW, valW, unitW;
        using (var g0 = Graphics.FromImage(probe))
        {
            g0.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            rowH = (float)Math.Ceiling(font.GetHeight(g0));
            arrowW = g0.MeasureString("↓", font, 1000, fmt).Width + 2 * scale;
            valW = g0.MeasureString("888.8", font, 1000, fmt).Width;
            unitW = Math.Max(g0.MeasureString("Mbps", font, 1000, fmt).Width,
                    Math.Max(g0.MeasureString("kbps", font, 1000, fmt).Width,
                             g0.MeasureString("MB/s", font, 1000, fmt).Width));
        }
        float pad = 4 * scale, gap = 4 * scale;
        int w = (int)Math.Ceiling(pad + arrowW + valW + gap + unitW + pad);
        int h = (int)Math.Ceiling(rowH * 2 + 2 * scale);

        // TextTheme: "Light" = light text (for dark taskbars), "Dark" = dark text, "Auto" = follow Windows
        bool darkText = _s.TextTheme == "Dark" || (_s.TextTheme == "Auto" && IsLightTaskbar());
        var textColor = darkText ? Color.FromArgb(32, 32, 32) : Color.FromArgb(245, 245, 245);
        var downColor = Palette.Down;
        var upColor = Palette.Up;

        var bmp = new Bitmap(w, h, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        bmp.SetResolution(dpi, dpi);
        using (var g = Graphics.FromImage(bmp))
        {
            g.Clear(Color.FromArgb(1, 0, 0, 0)); // nearly invisible, but still catches the mouse
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            DrawSpark(g, w, h, _dh, downColor);
            DrawSpark(g, w, h, _uh, upColor);
            using var tb = new SolidBrush(textColor);
            Row(g, font, fmt, tb, "↓", downColor, _down, 0, rowH, pad, arrowW, valW, gap);
            Row(g, font, fmt, tb, "↑", upColor, _up, 1, rowH, pad, arrowW, valW, gap);
        }

        return bmp;
    }

    void DrawSpark(Graphics g, int w, int h, List<double> data, Color c)
    {
        if (!_s.ShowGraph || data.Count < 2) return;
        int secs = Math.Clamp(_s.GraphSeconds, 30, 120);
        int lineA = (int)(255 * Math.Clamp(_s.GraphStrength, 10, 100) / 100.0 * 0.95);
        double peak = Math.Max(data.Max(), 16_000 / 8.0); // never zoom in below 16 kbps
        peak = Math.Max(peak, _dh.Count > 0 && _uh.Count > 0 ? Math.Max(_dh.Max(), _uh.Max()) : 0);
        float step = w / (float)(secs - 1);
        var pts = new List<PointF>();
        for (int i = 0; i < data.Count; i++)
        {
            float x = w - (data.Count - 1 - i) * step;
            float y = h - 1 - (float)(data[i] / peak) * (h - 3);
            pts.Add(new PointF(x, y));
        }
        var fill = new List<PointF>(pts) { new(pts[^1].X, h), new(pts[0].X, h) };
        using (var br = new SolidBrush(Color.FromArgb(lineA / 4, c))) g.FillPolygon(br, fill.ToArray());
        using var pen = new Pen(Color.FromArgb(lineA, c), 1.2f);
        g.DrawLines(pen, pts.ToArray());
    }

    void Row(Graphics g, Font font, StringFormat fmt, Brush tb, string arrow, Color arrowColor,
             double rate, int row, float rowH, float pad, float arrowW, float valW, float gap)
    {
        var (v, u) = Fmt.Rate(rate, _s.UseBits);
        float y = row * rowH + 1;
        using (var ab = new SolidBrush(arrowColor)) g.DrawString(arrow, font, ab, pad, y, fmt);
        var right = new StringFormat(fmt) { Alignment = StringAlignment.Far };
        g.DrawString(v, font, tb, new RectangleF(pad + arrowW, y, valW, rowH), right);
        g.DrawString(u, font, tb, pad + arrowW + valW + gap, y, fmt);
    }

    void PlaceAndPaint(Bitmap bmp, int w, int h, float scale)
    {
        int x, y;
        var tray = FindWindow("Shell_TrayWnd", null);
        if (tray != IntPtr.Zero && GetWindowRect(tray, out var tr))
        {
            int right = tr.Right - (int)(270 * scale);
            var notify = FindWindowEx(tray, IntPtr.Zero, "TrayNotifyWnd", null);
            if (notify != IntPtr.Zero && GetWindowRect(notify, out var nr)
                && nr.Left > tr.Left + 100 * scale && nr.Right <= tr.Right + 4)
                right = nr.Left;
            if (_s.TaskbarPlacement == "Left") x = tr.Left + (int)(12 * scale) + _s.OffsetX;
            else if (_s.TaskbarPlacement == "Center") x = (tr.Left + tr.Right - w) / 2 + _s.OffsetX;
            else x = right - w - (int)(6 * scale) + _s.OffsetX;
            y = tr.Top + (tr.Bottom - tr.Top - h) / 2 + _s.OffsetY;
            TaskbarTop = tr.Top;
        }
        else
        {
            var wa = Screen.PrimaryScreen!.Bounds;
            x = wa.Right - w - (int)(280 * scale) + _s.OffsetX;
            y = wa.Bottom - h - (int)(6 * scale) + _s.OffsetY;
        }

        LastRect = new Rectangle(x, y, w, h);
        if (TaskbarTop == 0) TaskbarTop = y;
        IntPtr screenDc = GetDC(IntPtr.Zero);
        IntPtr memDc = CreateCompatibleDC(screenDc);
        IntPtr hBmp = bmp.GetHbitmap(Color.FromArgb(0));
        IntPtr old = SelectObject(memDc, hBmp);
        try
        {
            var size = new SIZE { cx = w, cy = h };
            var src = new POINT();
            var dst = new POINT { x = x, y = y };
            var blend = new BLENDFUNCTION { BlendOp = 0, BlendFlags = 0, SourceConstantAlpha = 255, AlphaFormat = 1 };
            UpdateLayeredWindow(Handle, screenDc, ref dst, ref size, memDc, ref src, 0, ref blend, 2);
            SetWindowPos(Handle, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE | SWP_SHOWWINDOW);
        }
        finally
        {
            SelectObject(memDc, old);
            DeleteObject(hBmp);
            DeleteDC(memDc);
            ReleaseDC(IntPtr.Zero, screenDc);
        }
    }

    static bool IsFullscreenAppActive()
    {
        var fg = GetForegroundWindow();
        if (fg == IntPtr.Zero) return false;
        var cls = new System.Text.StringBuilder(64);
        GetClassName(fg, cls, 64);
        var c = cls.ToString();
        if (c is "Progman" or "WorkerW" or "Shell_TrayWnd" or "Shell_SecondaryTrayWnd") return false;
        if (!GetWindowRect(fg, out var r)) return false;
        var scr = Screen.FromHandle(fg).Bounds;
        return r.Left <= scr.Left && r.Top <= scr.Top && r.Right >= scr.Right && r.Bottom >= scr.Bottom;
    }

    [StructLayout(LayoutKind.Sequential)] struct POINT { public int x, y; }
    [StructLayout(LayoutKind.Sequential)] struct SIZE { public int cx, cy; }
    [StructLayout(LayoutKind.Sequential)] struct RECT { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)]
    struct BLENDFUNCTION { public byte BlendOp, BlendFlags, SourceConstantAlpha, AlphaFormat; }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindow(string cls, string? name);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string cls, string? name);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, System.Text.StringBuilder sb, int max);
    [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h);
    [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr h, IntPtr dc);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
    [DllImport("user32.dll")]
    static extern bool UpdateLayeredWindow(IntPtr h, IntPtr dstDc, ref POINT pDst, ref SIZE pSize, IntPtr srcDc,
                                           ref POINT pSrc, int key, ref BLENDFUNCTION blend, int flags);
    [DllImport("user32.dll")]
    static extern IntPtr SetWinEventHook(uint min, uint max, IntPtr mod, WinEventProc proc, uint pid, uint tid, uint flags);
    [DllImport("user32.dll")] static extern bool UnhookWinEvent(IntPtr hook);
    [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
    [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc, IntPtr obj);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr obj);
}
