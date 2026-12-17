using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;

namespace BDMeter;

/// <summary>Bigger card that opens when the taskbar widget is clicked: speeds, graph, apps now, usage, forecast and shortcuts.</summary>
public sealed class FlyoutForm : Form
{
    const int WS_EX_TOOLWINDOW = 0x80, WS_EX_TOPMOST = 0x8;

    readonly Settings _s;
    readonly UsageStore _store;
    readonly Func<string, string?> _pathOf;
    readonly Action<int> _openPage;
    static readonly Dictionary<string, Bitmap?> IconCache = new();
    readonly System.Windows.Forms.Timer _anim = new() { Interval = 15 };
    readonly List<(Rectangle r, Action a)> _hits = new();
    DateTime _animStart, _hiddenAt = DateTime.MinValue;
    bool _fadingOut, _light;
    int _finalY, _hover = -1;
    float _scale = 1f;
    Rectangle _anchor; int _tbTop;

    double _down, _up;
    List<double> _dh = new(), _uh = new();
    List<(string name, string rate)> _rows = new();
    string _today = "", _month = "", _forecast = "";
    double _fraction = -1; bool _bad;

    public FlyoutForm(Settings s, UsageStore store, Func<string, string?> pathOf, Action<int> openPage)
    {
        _s = s; _store = store; _pathOf = pathOf; _openPage = openPage;
        Opacity = 0;
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        TopMost = true;
        DoubleBuffered = true;
        _anim.Tick += (_, _) => AnimStep();
    }

    protected override CreateParams CreateParams
    {
        get { var cp = base.CreateParams; cp.ExStyle |= WS_EX_TOOLWINDOW | WS_EX_TOPMOST; return cp; }
    }

    /// <summary>True just after the flyout closed, so the same click that closed it does not reopen it.</summary>
    public bool JustClosed => (DateTime.UtcNow - _hiddenAt).TotalMilliseconds < 300;

    public void SetData(double down, double up, List<double> dh, List<double> uh, Dictionary<string, (double d, double u)> live)
    {
        _down = down; _up = up;
        _dh = dh.Skip(Math.Max(0, dh.Count - 60)).ToList();
        _uh = uh.Skip(Math.Max(0, uh.Count - 60)).ToList();
        var list = live.Select(kv => (name: kv.Key, total: kv.Value.d + kv.Value.u)).Where(x => x.total > 0)
                       .OrderByDescending(x => x.total).ToList();
        _rows = list.Take(4).Select(x => (x.name, Fmt.RateText(x.total, _s.UseBits))).ToList();
        _today = Fmt.Size(_store.Today().Total);
        var f = _store.Forecast();
        if (_s.MonthlyLimitGB > 0)
        {
            double limit = _s.MonthlyLimitGB * 1024 * 1024 * 1024;
            _month = Lang.F("{0} of {1}", Fmt.Size(f.Used), Fmt.Size((long)limit));
            _fraction = Math.Min(1, f.Used / limit);
            _bad = f.Projected > limit;
            _forecast = Lang.T(_bad ? "May exceed limit" : "On track") + " · " + Lang.F("about {0} by {1}", Fmt.Size(f.Projected), $"{f.End:d MMM}");
        }
        else { _month = Fmt.Size(f.Used); _fraction = -1; _forecast = ""; }
        if (Visible) { Layout_(); Invalidate(); }
    }

    public void Toggle(Rectangle widgetRect, int taskbarTop)
    {
        if (Visible && !_fadingOut) { HideAnimated(); return; }
        _anchor = widgetRect; _tbTop = taskbarTop;
        _light = TaskbarWidget.IsLightTaskbarTheme();
        Layout_();
        _fadingOut = false;
        Opacity = 0; Show(); Activate();
        _animStart = DateTime.UtcNow; _anim.Start();
        Invalidate();
    }

    public void HideAnimated()
    {
        if (!Visible || _fadingOut) return;
        _fadingOut = true; _animStart = DateTime.UtcNow; _anim.Start();
    }

    protected override void OnDeactivate(EventArgs e) { base.OnDeactivate(e); HideAnimated(); }

    void AnimStep()
    {
        double ms = (DateTime.UtcNow - _animStart).TotalMilliseconds;
        if (_fadingOut)
        {
            double t = Math.Min(1, ms / 110);
            Opacity = 1 - t;
            if (t >= 1) { _anim.Stop(); _fadingOut = false; Hide(); Opacity = 0; _hiddenAt = DateTime.UtcNow; }
        }
        else
        {
            double t = Math.Min(1, ms / 160);
            double e = 1 - Math.Pow(1 - t, 3);
            Opacity = e;
            Top = _finalY + (int)((1 - e) * 12 * _scale);
            if (t >= 1) { _anim.Stop(); Opacity = 1; Top = _finalY; }
        }
    }

    Bitmap? IconFor(string name)
    {
        lock (IconCache)
        {
            if (IconCache.TryGetValue(name, out var b) && (b != null || _pathOf(name) == null)) return b;
            var path = _pathOf(name);
            Bitmap? bmp = null;
            if (path != null) { try { using var ic = Icon.ExtractAssociatedIcon(path); bmp = ic?.ToBitmap(); } catch { } }
            IconCache[name] = bmp;
            return bmp;
        }
    }

    void Layout_()
    {
        _scale = Math.Max(96, DeviceDpi) / 96f;
        int rows = Math.Max(1, _rows.Count);
        int w = (int)(350 * _scale);
        int h = (int)((16 + 28 + 48 + 76 + 26 + rows * 24 + 14 + 1 + 12 + 48 + (_fraction >= 0 ? 16 : 0) + (_forecast.Length > 0 ? 24 : 0) + 14 + 34 + 16) * _scale);
        var scr = Screen.FromRectangle(_anchor).Bounds;
        int x = Math.Min(Math.Max(scr.Left + 4, _anchor.Right - w), scr.Right - w - 4);
        _finalY = _tbTop - h - (int)(10 * _scale);
        SetBounds(x, _anim.Enabled && !_fadingOut ? Top : _finalY, w, h);
        using var path = Round(new Rectangle(0, 0, w, h), (int)(10 * _scale));
        Region = new Region(path);
    }

    static GraphicsPath Round(Rectangle r, int radius)
    {
        int d = radius * 2;
        var p = new GraphicsPath();
        p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure(); return p;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        int h = _hits.FindIndex(x => x.r.Contains(e.Location));
        if (h != _hover) { _hover = h; Cursor = h >= 0 ? Cursors.Hand : Cursors.Default; Invalidate(); }
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        int h = _hits.FindIndex(x => x.r.Contains(e.Location));
        if (h >= 0) { var a = _hits[h].a; HideAnimated(); a(); }
    }

    internal Bitmap Snapshot(Rectangle anchor, int taskbarTop, bool light)
    {
        _anchor = anchor; _tbTop = taskbarTop; _light = light;
        _ = Handle;
        Layout_();
        var bmp = new Bitmap(Width, Height);
        DrawToBitmap(bmp, new Rectangle(0, 0, Width, Height));
        return bmp;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        _hits.Clear();
        var bg = _light ? Color.FromArgb(247, 247, 247) : Color.FromArgb(40, 40, 44);
        var fg = _light ? Color.FromArgb(28, 28, 28) : Color.FromArgb(242, 242, 242);
        var muted = _light ? Color.FromArgb(105, 105, 105) : Color.FromArgb(165, 165, 172);
        var line = _light ? Color.FromArgb(205, 205, 205) : Color.FromArgb(78, 78, 84);
        var chip = _light ? Color.FromArgb(232, 232, 234) : Color.FromArgb(58, 58, 64);
        var chipHot = _light ? Color.FromArgb(218, 218, 222) : Color.FromArgb(72, 72, 80);
        g.Clear(bg);
        float k = _scale, pad = 16 * k, x0 = pad, x1 = Width - pad, y = 14 * k;
        using var fb = new SolidBrush(fg); using var mb = new SolidBrush(muted);
        using var title = Theme.Font(11f, true); using var big = Theme.Font(17f, true);
        using var small = Theme.Font(8.5f); using var norm = Theme.Font(9.5f);
        var left = new StringFormat(StringFormat.GenericTypographic) { FormatFlags = StringFormatFlags.NoWrap, Trimming = StringTrimming.EllipsisCharacter };
        var right = new StringFormat(left) { Alignment = StringAlignment.Far };

        g.DrawString("BD Meter", title, fb, x0, y);
        var setR = new Rectangle((int)(x1 - 64 * k), (int)(y - 2 * k), (int)(64 * k), (int)(24 * k));
        g.DrawString(Lang.T("Settings"), small, _hover == _hits.Count ? fb : mb, new RectangleF(setR.X, y + 2 * k, setR.Width, 20 * k), right);
        _hits.Add((setR, () => _openPage(5)));
        y += 32 * k;

        var (dv, du) = Fmt.Rate(_down, _s.UseBits); var (uv, uu) = Fmt.Rate(_up, _s.UseBits);
        using (var db = new SolidBrush(Palette.Down)) g.DrawString("↓ " + dv, big, db, x0, y);
        using (var ub = new SolidBrush(Palette.Up)) g.DrawString("↑ " + uv, big, ub, x0 + 160 * k, y);
        float uy = y + 12 * k;
        float dw = g.MeasureString("↓ " + dv, big).Width, uw = g.MeasureString("↑ " + uv, big).Width;
        g.DrawString(du, small, mb, x0 + dw - 2 * k, uy); g.DrawString(uu, small, mb, x0 + 160 * k + uw - 2 * k, uy);
        y += 40 * k;

        // graph
        var plot = new RectangleF(x0, y, x1 - x0, 62 * k);
        using (var gp = new Pen(line)) g.DrawLine(gp, plot.Left, plot.Bottom, plot.Right, plot.Bottom);
        double peak = Math.Max(_dh.Count == 0 ? 0 : _dh.Max(), _uh.Count == 0 ? 0 : _uh.Max());
        double max = Math.Max(peak * 1.1, _s.UseBits ? 8_000 : 1_000);
        DrawSeries(g, plot, _dh, max, Palette.Down); DrawSeries(g, plot, _uh, max, Palette.Up);
        y += 62 * k + 12 * k;

        g.DrawString(Lang.T("USING THE NETWORK NOW"), small, mb, x0, y); y += 20 * k;
        if (_rows.Count == 0)
        {
            string hint = Lang.T(AppTracker.IsAdmin && _s.TrackApps ? "No app traffic right now" : "Per-app details need administrator rights");
            g.DrawString(hint, norm, mb, new RectangleF(x0, y, x1 - x0, 24 * k), left); y += 24 * k;
        }
        foreach (var (name, rate) in _rows)
        {
            var icon = IconFor(name);
            if (icon != null) { g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.DrawImage(icon, x0, y + 3 * k, 16 * k, 16 * k); }
            g.DrawString(name, norm, fb, new RectangleF(x0 + 24 * k, y + 2 * k, (x1 - x0) * 0.62f, 22 * k), left);
            g.DrawString(rate, norm, fb, new RectangleF(x0, y + 2 * k, x1 - x0, 22 * k), right);
            y += 24 * k;
        }
        y += 6 * k;
        using (var lp = new Pen(line)) g.DrawLine(lp, x0, y, x1, y);
        y += 12 * k;
        g.DrawString(Lang.T("Today"), norm, fb, x0, y); g.DrawString(_today, norm, fb, new RectangleF(x0, y, x1 - x0, 22 * k), right); y += 24 * k;
        g.DrawString(Lang.T("This period"), norm, fb, x0, y); g.DrawString(_month, norm, fb, new RectangleF(x0, y, x1 - x0, 22 * k), right); y += 26 * k;
        if (_fraction >= 0)
        {
            float bh = 6 * k;
            using (var tb = new SolidBrush(_light ? Color.FromArgb(212, 212, 214) : Color.FromArgb(78, 78, 84))) g.FillRectangle(tb, x0, y, x1 - x0, bh);
            using var fl = new SolidBrush(_fraction >= 0.9 ? Palette.Up : Palette.Down);
            g.FillRectangle(fl, x0, y, Math.Max(bh, (x1 - x0) * (float)_fraction), bh);
            y += bh + 10 * k;
        }
        if (_forecast.Length > 0)
        {
            using var fcb = new SolidBrush(_bad ? Palette.Up : muted);
            g.DrawString(_forecast, small, fcb, new RectangleF(x0, y, x1 - x0, 20 * k), left); y += 24 * k;
        }
        y += 10 * k;
        float bw = (x1 - x0 - 8 * k) / 2, bhh = 32 * k;
        for (int i = 0; i < 2; i++)
        {
            var r = new Rectangle((int)(x0 + i * (bw + 8 * k)), (int)y, (int)bw, (int)bhh);
            int page = i == 0 ? 3 : 1;
            bool hot = _hover == _hits.Count;
            using (var p = Round(r, (int)(6 * k))) using (var cb = new SolidBrush(hot ? chipHot : chip)) g.FillPath(cb, p);
            g.DrawString(Lang.T(i == 0 ? "Reports" : "Apps & connections"), norm, fb, r, new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center });
            _hits.Add((r, () => _openPage(page)));
        }
        using var border = new Pen(line);
        g.DrawRectangle(border, 0, 0, Width - 1, Height - 1);
    }

    static void DrawSeries(Graphics g, RectangleF plot, List<double> data, double max, Color c)
    {
        int n = data.Count; if (n < 2) return;
        float step = plot.Width / 59f;
        var pts = new List<PointF>();
        for (int i = 0; i < n; i++)
            pts.Add(new PointF(plot.Right - (n - 1 - i) * step, plot.Bottom - (float)(Math.Min(data[i], max) / max) * plot.Height));
        var fill = new List<PointF>(pts) { new(pts[^1].X, plot.Bottom), new(pts[0].X, plot.Bottom) };
        using (var br = new SolidBrush(Color.FromArgb(60, c))) g.FillPolygon(br, fill.ToArray());
        using var pen = new Pen(c, 1.8f) { LineJoin = LineJoin.Round };
        g.DrawLines(pen, pts.ToArray());
    }
}
