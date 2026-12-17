using System.Drawing.Drawing2D;

namespace BDMeter;

public sealed class BarChart : Control
{
    public List<(string Label, long Down, long Up)> Data { get; set; } = new();

    readonly ToolTip _tip = new() { InitialDelay = 100, ReshowDelay = 50, AutoPopDelay = 8000 };
    int _hover = -1;
    Rectangle _plot;

    public BarChart()
    {
        DoubleBuffered = true;
        ResizeRedraw = true;
        BackColor = Theme.Card;
        ForeColor = Theme.Muted;
        Font = Theme.Font(8.5f);
    }

    static double NiceCeil(double v)
    {
        if (v <= 0) return 1;
        double mag = Math.Pow(10, Math.Floor(Math.Log10(v)));
        foreach (var s in new[] { 1, 2, 2.5, 5, 10 }) if (v <= s * mag) return s * mag;
        return 10 * mag;
    }

    int IndexAt(int x)
    {
        if (Data.Count == 0 || x < _plot.Left || x > _plot.Right) return -1;
        int i = (int)((x - _plot.Left) / ((float)_plot.Width / Data.Count));
        return Math.Clamp(i, 0, Data.Count - 1);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        int i = IndexAt(e.X);
        if (i != _hover)
        {
            _hover = i; Invalidate();
            if (i < 0) _tip.Hide(this);
            else
            {
                var d = Data[i];
                _tip.Show($"{d.Label}\n↓ {Fmt.Size(d.Down)}\n↑ {Fmt.Size(d.Up)}\n{Lang.T("Total")} {Fmt.Size(d.Down + d.Up)}", this, e.X + 14, e.Y - 60);
            }
        }
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        _hover = -1; _tip.Hide(this); Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        Theme.PaintGlass(g, this, e.ClipRectangle);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        float k = DeviceDpi / 96f;
        float lw = g.MeasureString("00 Mmm", Font).Width + 12 * k;
        int left = (int)Math.Ceiling(g.MeasureString("0000.00 MB", Font).Width) + 16, top = 14, bottom = (int)(30 * k), right = (int)(lw / 2) + 4;
        _plot = new Rectangle(left, top, Width - left - right, Height - top - bottom);
        if (_plot.Width < 40 || _plot.Height < 40) return;

        long peak = Data.Count == 0 ? 0 : Data.Max(d => d.Down + d.Up);
        double max = NiceCeil(Math.Max(peak * 1.08, 1_000_000));
        using var grid = new Pen(Theme.Line);
        using var txt = new SolidBrush(ForeColor);
        var far = new StringFormat { Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Center };
        for (int i = 0; i <= 4; i++)
        {
            float y = _plot.Top + _plot.Height * i / 4f;
            g.DrawLine(grid, _plot.Left, y, _plot.Right, y);
            g.DrawString(Fmt.Size((long)(max * (4 - i) / 4)), Font, txt, new RectangleF(0, y - 9, left - 8, 18), far);
        }
        if (Data.Count == 0) return;

        float slot = (float)_plot.Width / Data.Count;
        float bw = Math.Max(2, Math.Min(34 * k, slot * 0.68f));
        int every = Math.Max(1, (int)Math.Ceiling(lw / slot));
        var center = new StringFormat { Alignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap };
        using var downBr = new SolidBrush(Palette.Down);
        using var upBr = new SolidBrush(Palette.Up);
        for (int i = 0; i < Data.Count; i++)
        {
            var d = Data[i];
            float x = _plot.Left + slot * i + (slot - bw) / 2;
            float hd = (float)(d.Down / max) * _plot.Height;
            float hu = (float)(d.Up / max) * _plot.Height;
            if (i == _hover)
                using (var hb = new SolidBrush(Theme.Dark ? Color.FromArgb(24, 255, 255, 255) : Color.FromArgb(18, 0, 0, 0)))
                    g.FillRectangle(hb, _plot.Left + slot * i, _plot.Top, slot, _plot.Height);
            if (hd > 0) g.FillRectangle(downBr, x, _plot.Bottom - hd, bw, hd);
            if (hu > 0) g.FillRectangle(upBr, x, _plot.Bottom - hd - hu, bw, hu);
            if (i % every == 0)
                g.DrawString(d.Label, Font, txt, new RectangleF(_plot.Left + slot * i + slot / 2 - lw / 2, _plot.Bottom + 6, lw, 20), center);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _tip.Dispose();
        base.Dispose(disposing);
    }
}
