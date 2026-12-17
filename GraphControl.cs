using System.Drawing.Drawing2D;

namespace BDMeter;

public sealed class GraphControl : Control
{
    public List<double> Down { get; set; } = new();
    public List<double> Up { get; set; } = new();
    public bool Bits { get; set; } = true;
    public string Style { get; set; } = "Area";   // Area | Bars
    public bool Separate { get; set; }

    static Color DownC => Palette.Down;
    static Color UpC => Palette.Up;

    public GraphControl()
    {
        DoubleBuffered = true;
        ResizeRedraw = true;
        BackColor = Theme.Card;
        ForeColor = Theme.Muted;
        Font = Theme.Font(8.5f);
    }

    static double NiceCeil(double v)
    {
        double[] steps = { 1, 2, 2.5, 5, 10 };
        double mag = Math.Pow(10, Math.Floor(Math.Log10(v)));
        foreach (var s in steps) if (v <= s * mag) return s * mag;
        return 10 * mag;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        Theme.PaintGlass(g, this, e.ClipRectangle);
        g.SmoothingMode = SmoothingMode.AntiAlias;

        float k = DeviceDpi / 96f;
        int left = (int)Math.Ceiling(g.MeasureString("2500.0 kbps", Font).Width) + 14, top = 12, bottom = 10, right = 14;
        var area = new Rectangle(left, top, Width - left - right, Height - top - bottom);
        if (area.Width < 20 || area.Height < 20) return;

        if (!Separate)
        {
            double peak = Math.Max(Down.Count == 0 ? 0 : Down.Max(), Up.Count == 0 ? 0 : Up.Max());
            DrawPlot(g, area, 4, peak, new[] { (Down, DownC), (Up, UpC) });
        }
        else
        {
            int gap = (int)(16 * k);
            int h = (area.Height - gap) / 2;
            var a = new Rectangle(area.Left, area.Top, area.Width, h);
            var b = new Rectangle(area.Left, area.Top + h + gap, area.Width, h);
            DrawPlot(g, a, 2, Down.Count == 0 ? 0 : Down.Max(), new[] { (Down, DownC) });
            DrawPlot(g, b, 2, Up.Count == 0 ? 0 : Up.Max(), new[] { (Up, UpC) });
            using var db = new SolidBrush(DownC); using var ub = new SolidBrush(UpC);
            g.DrawString("↓", Font, db, 6, a.Top - 2); g.DrawString("↑", Font, ub, 6, b.Top - 2);
        }
    }

    void DrawPlot(Graphics g, Rectangle plot, int lines, double peak, (List<double> data, Color c)[] series)
    {
        double mult = Bits ? 8 : 1;
        double floor = Bits ? 64_000 : 8_000;
        double maxBytes = NiceCeil(Math.Max(peak * mult * 1.1, floor)) / mult;
        using var grid = new Pen(Theme.Line);
        using var txt = new SolidBrush(ForeColor);
        var sf = new StringFormat { Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Center };
        int left = plot.Left;
        for (int i = 0; i <= lines; i++)
        {
            float y = plot.Top + plot.Height * i / (float)lines;
            g.DrawLine(grid, plot.Left, y, plot.Right, y);
            g.DrawString(Fmt.RateText(maxBytes * (lines - i) / lines, Bits), Font, txt, new RectangleF(0, y - 9, left - 8, 18), sf);
        }
        foreach (var (data, c) in series) DrawSeries(g, plot, data, maxBytes, c);
    }

    void DrawSeries(Graphics g, Rectangle plot, List<double> data, double max, Color c)
    {
        int n = data.Count;
        if (n < 2) return;
        float step = plot.Width / (float)(Sampler.HistoryCap - 1);
        if (Style == "Bars")
        {
            float bw = Math.Max(1.5f, step * 0.8f);
            using var br = new SolidBrush(Color.FromArgb(Separate ? 220 : 170, c));
            for (int i = 0; i < n; i++)
            {
                float x = plot.Right - (n - 1 - i) * step - bw / 2;
                float h = (float)(Math.Min(data[i], max) / max) * plot.Height;
                if (h > 0.5f) g.FillRectangle(br, Math.Max(plot.Left, x), plot.Bottom - h, bw, h);
            }
            return;
        }
        var pts = new List<PointF>(n + 2);
        for (int i = 0; i < n; i++)
        {
            float x = plot.Right - (n - 1 - i) * step;
            float y = plot.Bottom - (float)(Math.Min(data[i], max) / max) * plot.Height;
            pts.Add(new PointF(x, y));
        }
        var fill = new List<PointF>(pts) { new(pts[^1].X, plot.Bottom), new(pts[0].X, plot.Bottom) };
        using (var br = new SolidBrush(Color.FromArgb(55, c))) g.FillPolygon(br, fill.ToArray());
        using var pen = new Pen(c, 1.8f) { LineJoin = LineJoin.Round };
        g.DrawLines(pen, pts.ToArray());
    }
}
