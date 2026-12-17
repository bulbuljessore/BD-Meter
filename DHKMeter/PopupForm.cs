using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;

namespace BDMeter;

/// <summary>Small card that appears above the taskbar widget on hover: top apps, today and this month.</summary>
public sealed class PopupForm : Form
{
    const int WS_EX_TOOLWINDOW = 0x80, WS_EX_TOPMOST = 0x8, WS_EX_NOACTIVATE = 0x08000000;

    readonly Settings _s;
    readonly UsageStore _store;
    readonly Func<string, string?> _pathOf;
    static readonly Dictionary<string, Bitmap?> IconCache = new();
    readonly System.Windows.Forms.Timer _anim = new() { Interval = 15 };
    DateTime _animStart; bool _fadingOut; int _finalY;
    List<(string name, string rate)> _rows = new();
    string _hint = "";
    string _today = "", _month = "";
    double _fraction = -1;
    string _forecast = ""; bool _forecastBad;
    bool _light;
    float _scale = 1f;

    public PopupForm(Settings s, UsageStore store, Func<string, string?> pathOf)
    {
        _s = s; _store = store; _pathOf = pathOf;
        Opacity = 0;
        _anim.Tick += (_, _) => AnimStep();
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        TopMost = true;
        DoubleBuffered = true;
    }

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= WS_EX_TOOLWINDOW | WS_EX_TOPMOST | WS_EX_NOACTIVATE;
            return cp;
        }
    }

    string _others = "\0";
    public void SetLive(Dictionary<string, (double d, double u)> live)
    {
        var rows = new List<(string, string)>();
        var list = live.Select(kv => (name: kv.Key, total: kv.Value.d + kv.Value.u))
                       .Where(x => x.total > 0).OrderByDescending(x => x.total).ToList();
        foreach (var x in list.Take(3)) rows.Add((x.name, Fmt.RateText(x.total, _s.UseBits)));
        if (list.Count > 3)
            rows.Add((_others = Lang.F("Others ({0})", list.Count - 3), Fmt.RateText(list.Skip(3).Sum(x => x.total), _s.UseBits)));
        _rows = rows;
        _hint = rows.Count > 0 ? "" : Lang.T(AppTracker.IsAdmin && _s.TrackApps ? "No app traffic right now" : "Per-app details need administrator rights");

        var t = _store.Today(); var m = _store.Month();
        _today = Fmt.Size(t.Total);
        if (_s.MonthlyLimitGB > 0)
        {
            double limit = _s.MonthlyLimitGB * 1024 * 1024 * 1024;
            _month = Lang.F("{0} of {1}", Fmt.Size(m.Total), Fmt.Size((long)limit));
            _fraction = Math.Min(1, m.Total / limit);
        }
        else { _month = Fmt.Size(m.Total); _fraction = -1; }
        _forecast = "";
        if (_s.MonthlyLimitGB > 0)
        {
            var f = _store.Forecast();
            double limit = _s.MonthlyLimitGB * 1024 * 1024 * 1024;
            _forecastBad = f.Projected > limit;
            _forecast = Lang.T(_forecastBad ? "May exceed limit" : "On track") + " · " + Lang.F("about {0} by {1}", Fmt.Size(f.Projected), $"{f.End:d MMM}");
        }
        if (Visible) { Layout_(); Invalidate(); }
    }

    Rectangle _anchor; int _tbTop;

    public void ShowAbove(Rectangle widgetRect, int taskbarTop)
    {
        _anchor = widgetRect; _tbTop = taskbarTop;
        _light = TaskbarWidget.IsLightTaskbarTheme();
        Layout_();
        bool wasHidden = !Visible || _fadingOut;
        _fadingOut = false;
        if (!Visible) { Opacity = 0; Show(); }
        if (wasHidden) { _animStart = DateTime.UtcNow; _anim.Start(); }
        Invalidate();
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

    public void HideAnimated()
    {
        if (!Visible || _fadingOut) return;
        _fadingOut = true; _animStart = DateTime.UtcNow; _anim.Start();
    }

    void AnimStep()
    {
        double ms = (DateTime.UtcNow - _animStart).TotalMilliseconds;
        if (_fadingOut)
        {
            double t = Math.Min(1, ms / 110);
            Opacity = 1 - t;
            if (t >= 1) { _anim.Stop(); _fadingOut = false; Hide(); Opacity = 0; }
        }
        else
        {
            double t = Math.Min(1, ms / 150);
            double e = 1 - Math.Pow(1 - t, 3); // ease-out
            Opacity = e;
            Top = _finalY + (int)((1 - e) * 10 * _scale);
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
            if (path != null)
            {
                try { using var ic = Icon.ExtractAssociatedIcon(path); bmp = ic?.ToBitmap(); } catch { }
            }
            IconCache[name] = bmp;
            return bmp;
        }
    }

    void Layout_()
    {
        _scale = Math.Max(96, DeviceDpi) / 96f;
        int rows = Math.Max(1, _rows.Count);
        int w = (int)(270 * _scale);
        int h = (int)((14 + rows * 22 + 12 + 1 + 12 + 22 + 22 + (_fraction >= 0 ? 16 : 4) + (_forecast.Length > 0 ? 22 : 0) + 8) * _scale);
        var scr = Screen.FromRectangle(_anchor).Bounds;
        int x = Math.Min(Math.Max(scr.Left + 4, _anchor.Right - w), scr.Right - w - 4);
        _finalY = _tbTop - h - (int)(8 * _scale);
        SetBounds(x, _anim.Enabled && !_fadingOut ? Top : _finalY, w, h);
        using var path = Round(new Rectangle(0, 0, w, h), (int)(8 * _scale));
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

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var bg = _light ? Color.FromArgb(243, 243, 243) : Color.FromArgb(43, 43, 46);
        var fg = _light ? Color.FromArgb(30, 30, 30) : Color.FromArgb(240, 240, 240);
        var muted = _light ? Color.FromArgb(110, 110, 110) : Color.FromArgb(160, 160, 165);
        var line = _light ? Color.FromArgb(190, 190, 190) : Color.FromArgb(80, 80, 85);
        g.Clear(bg);
        using var font = Theme.Font(9.5f);
        using var fb = new SolidBrush(fg);
        using var mb = new SolidBrush(muted);
        var left = new StringFormat(StringFormat.GenericTypographic) { FormatFlags = StringFormatFlags.NoWrap, Trimming = StringTrimming.EllipsisCharacter };
        var right = new StringFormat(left) { Alignment = StringAlignment.Far };
        float pad = 14 * _scale, rowH = 22 * _scale;
        float x0 = pad, x1 = Width - pad, y = 14 * _scale;

        if (_rows.Count == 0)
        {
            g.DrawString(_hint, font, mb, new RectangleF(x0, y, x1 - x0, rowH), left);
            y += rowH;
        }
        foreach (var (name, rate) in _rows)
        {
            float nx = x0 + 24 * _scale;
            var icon = name == _others ? null : IconFor(name);
            if (icon != null)
            {
                float isz = 16 * _scale;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.DrawImage(icon, x0, y + (rowH - isz) / 2, isz, isz);
            }
            g.DrawString(name, font, fb, new RectangleF(nx, y, (x1 - nx) * 0.66f, rowH), left);
            g.DrawString(rate, font, fb, new RectangleF(x0, y, x1 - x0, rowH), right);
            y += rowH;
        }
        y += 6 * _scale;
        using (var lp = new Pen(line, Math.Max(1f, 2 * _scale))) g.DrawLine(lp, x0, y, x1, y);
        y += 10 * _scale;

        g.DrawString(Lang.T("Today"), font, fb, new RectangleF(x0, y, x1 - x0, rowH), left);
        g.DrawString(_today, font, fb, new RectangleF(x0, y, x1 - x0, rowH), right);
        y += rowH;
        g.DrawString(Lang.T("This month"), font, fb, new RectangleF(x0, y, x1 - x0, rowH), left);
        g.DrawString(_month, font, fb, new RectangleF(x0, y, x1 - x0, rowH), right);
        y += rowH + 4 * _scale;

        if (_fraction >= 0)
        {
            float bh = 6 * _scale;
            var track = new RectangleF(x0, y, x1 - x0, bh);
            using (var tb = new SolidBrush(_light ? Color.FromArgb(205, 205, 205) : Color.FromArgb(75, 75, 80))) g.FillRectangle(tb, track);
            float fw = Math.Max(bh, (x1 - x0) * (float)_fraction);
            using var fillBr = new SolidBrush(_fraction >= 0.9 ? Palette.Up : Palette.Down);
            g.FillRectangle(fillBr, x0, y, fw, bh);
            y += bh + 6 * _scale;
        }
        if (_forecast.Length > 0)
        {
            using var fb2 = new SolidBrush(_forecastBad ? Palette.Up : muted);
            using var small = Theme.Font(8.5f);
            g.DrawString(_forecast, small, fb2, new RectangleF(x0, y, x1 - x0, rowH), left);
        }
        using var border = new Pen(line);
        g.DrawRectangle(border, 0, 0, Width - 1, Height - 1);
    }
}
