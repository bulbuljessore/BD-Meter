using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;

namespace BDMeter;

/// <summary>Small always-on-top speed pill. Stays visible over full-screen apps, can be translucent and click-through.</summary>
public sealed class FloatingMeter : Form
{
    const int WS_EX_TOOLWINDOW = 0x80, WS_EX_TOPMOST = 0x8, WS_EX_NOACTIVATE = 0x08000000, WS_EX_TRANSPARENT = 0x20, WS_EX_LAYERED = 0x80000;
    const int GWL_EXSTYLE = -20;

    [DllImport("user32.dll")] static extern bool ReleaseCapture();
    [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h, int msg, int w, int l);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongW")] static extern int GetWL(IntPtr h, int i);
    [DllImport("user32.dll", EntryPoint = "SetWindowLongW")] static extern int SetWL(IntPtr h, int i, int v);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);

    readonly Settings _s;
    readonly System.Windows.Forms.Timer _top = new() { Interval = 2000 };
    double _down, _up;

    public FloatingMeter(Settings s)
    {
        _s = s;
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        TopMost = true;
        DoubleBuffered = true;
        BackColor = Color.FromArgb(24, 26, 30);
        _top.Tick += (_, _) => { if (Visible) SetWindowPos(Handle, new IntPtr(-1), 0, 0, 0, 0, 0x13); };
    }

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get { var cp = base.CreateParams; cp.ExStyle |= WS_EX_TOOLWINDOW | WS_EX_TOPMOST | WS_EX_NOACTIVATE; return cp; }
    }

    public void ApplySettings()
    {
        if (!_s.FloatOn) { _top.Stop(); if (Visible) Hide(); return; }
        float k = Math.Max(96, DeviceDpi) / 96f;
        var wa = Screen.PrimaryScreen!.WorkingArea;
        Size = new Size((int)(168 * k), (int)(56 * k));
        using (var p = Round(new Rectangle(0, 0, Width, Height), (int)(10 * k))) Region = new Region(p);
        Opacity = Math.Clamp(_s.FloatOpacity, 30, 100) / 100.0;
        Location = _s.FloatX >= 0 ? new Point(_s.FloatX, _s.FloatY) : new Point(wa.Right - Width - 16, wa.Bottom - Height - 16);
        if (!Visible) Show();
        int ex = GetWL(Handle, GWL_EXSTYLE);
        ex = _s.FloatClickThrough ? ex | WS_EX_TRANSPARENT | WS_EX_LAYERED : ex & ~WS_EX_TRANSPARENT;
        SetWL(Handle, GWL_EXSTYLE, ex);
        _top.Start();
        Invalidate();
    }

    public void SetRates(double down, double up)
    {
        _down = down; _up = up;
        if (Visible) Invalidate();
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button == MouseButtons.Left) { ReleaseCapture(); SendMessage(Handle, 0xA1, 2, 0); }
    }

    protected override void WndProc(ref Message m)
    {
        base.WndProc(ref m);
        if (m.Msg == 0x232) { _s.FloatX = Left; _s.FloatY = Top; _s.Save(); }   // WM_EXITSIZEMOVE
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
        g.Clear(BackColor);
        float k = Math.Max(96, DeviceDpi) / 96f;
        using var num = Theme.Font(11f, true);
        using var unit = Theme.Font(8.5f);
        using var muted = new SolidBrush(Color.FromArgb(150, 156, 168));
        var right = new StringFormat(StringFormat.GenericTypographic) { Alignment = StringAlignment.Far };
        for (int row = 0; row < 2; row++)
        {
            double v = row == 0 ? _down : _up;
            var col = row == 0 ? Palette.Down : Palette.Up;
            var (val, u) = Fmt.Rate(v, _s.UseBits);
            float y = (6 + row * 24) * k;
            using var b = new SolidBrush(col);
            g.DrawString(row == 0 ? "↓" : "↑", num, b, 12 * k, y);
            g.DrawString(val, num, Brushes.White, new RectangleF(30 * k, y, 78 * k, 22 * k), right);
            g.DrawString(u, unit, muted, 114 * k, y + 3 * k);
        }
        using var pen = new Pen(Color.FromArgb(70, 74, 82));
        g.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
    }

    protected override void OnFormClosed(FormClosedEventArgs e) { _top.Dispose(); base.OnFormClosed(e); }
}

/// <summary>Cuts and restores the network (needs administrator rights).</summary>
public static class NetCut
{
    static bool Run(string name, bool enable)
    {
        try
        {
            var psi = new System.Diagnostics.ProcessStartInfo("netsh", $"interface set interface name=\"{name}\" admin={(enable ? "enabled" : "disabled")}")
            { CreateNoWindow = true, UseShellExecute = false };
            using var p = System.Diagnostics.Process.Start(psi);
            p?.WaitForExit(8000);
            return p?.ExitCode == 0;
        }
        catch { return false; }
    }

    public static bool Cut(Settings s)
    {
        if (!AppTracker.IsAdmin) return false;
        var names = Sampler.Candidates()
            .Where(n => s.Adapter == "All" ? !Sampler.IsVirtual(n) : n.Id == s.Adapter)
            .Select(n => n.Name).ToList();
        bool any = false;
        foreach (var n in names)
            if (Run(n, false)) { any = true; if (!s.CutAdapters.Contains(n)) s.CutAdapters.Add(n); }
        s.Save();
        return any;
    }

    public static void Restore(Settings s)
    {
        foreach (var n in s.CutAdapters.ToList()) Run(n, true);
        s.CutAdapters.Clear(); s.Save();
    }
}

/// <summary>"Your network will be cut in 30 seconds" box with a Cancel button.</summary>
public sealed class CountdownForm : Form
{
    readonly System.Windows.Forms.Timer _t = new() { Interval = 1000 };
    int _left;
    readonly Label _msg;
    readonly Action _go, _cancel;

    public CountdownForm(string reason, int seconds, Action go, Action cancel)
    {
        _left = seconds; _go = go; _cancel = cancel;
        Text = "BD Meter"; TopMost = true; ShowInTaskbar = true;
        FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen; ClientSize = new Size(380, 150);
        Font = Theme.Font(9.5f); BackColor = Theme.Card; ForeColor = Theme.Text;
        _msg = new Label { Left = 20, Top = 18, Width = 340, Height = 60, Text = "" };
        var cancelBtn = new Button { Text = Lang.T("Cancel"), Left = 250, Top = 98, Width = 110, Height = 32, FlatStyle = FlatStyle.Flat };
        var nowBtn = new Button { Text = Lang.T("Cut now"), Left = 130, Top = 98, Width = 110, Height = 32, FlatStyle = FlatStyle.Flat };
        cancelBtn.Click += (_, _) => { _t.Stop(); _cancel(); Close(); };
        nowBtn.Click += (_, _) => { _t.Stop(); _go(); Close(); };
        Controls.AddRange(new Control[] { _msg, cancelBtn, nowBtn });
        Reason = reason; Update_();
        _t.Tick += (_, _) => { if (--_left <= 0) { _t.Stop(); _go(); Close(); } else Update_(); };
        _t.Start();
        FormClosed += (_, _) => _t.Dispose();
    }

    string Reason { get; }
    void Update_() => _msg.Text = $"{Reason}\n\n" + Lang.F("The network will be disconnected in {0} s.", _left);
}
