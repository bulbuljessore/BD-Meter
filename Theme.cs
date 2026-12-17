using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Reflection;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace BDMeter;

/// <summary>Marks a window that paints the glass colour wash behind its controls.</summary>
public interface IGlassHost { }

/// <summary>Loads the Google fonts that are bundled inside the exe (SIL Open Font License) so they work without installing anything.</summary>
public static class FontManager
{
    [DllImport("gdi32.dll", CharSet = CharSet.Unicode)]
    static extern int AddFontResourceExW(string path, uint flags, IntPtr reserved);

    static readonly PrivateFontCollection Pfc = new();
    static bool _loaded;
    public static readonly string[] Bundled = { "Inter", "Fira Sans", "Manrope", "Plus Jakarta Sans", "DM Sans", "Figtree", "Poppins", "Hind Siliguri" };

    public static void Load()
    {
        if (_loaded) return;
        _loaded = true;
        try
        {
            var dir = Path.Combine(Settings.Dir, "fonts");
            Directory.CreateDirectory(dir);
            var asm = Assembly.GetExecutingAssembly();
            foreach (var res in asm.GetManifestResourceNames().Where(n => n.EndsWith(".ttf", StringComparison.OrdinalIgnoreCase)))
            {
                using var src = asm.GetManifestResourceStream(res)!;
                var file = Path.Combine(dir, res.Substring(res.LastIndexOf(".fonts.", StringComparison.Ordinal) + 7));
                if (!File.Exists(file) || new FileInfo(file).Length != src.Length)
                    using (var dst = File.Create(file)) src.CopyTo(dst);
                AddFontResourceExW(file, 0x10 /* FR_PRIVATE: only this process */, IntPtr.Zero);
                Pfc.AddFontFile(file);
            }
        }
        catch { }
    }

    public static FontFamily? Find(string name) => Pfc.Families.FirstOrDefault(f => f.Name.Equals(name, StringComparison.OrdinalIgnoreCase));

    static HashSet<string>? _installed;
    static HashSet<string> Installed()
    {
        if (_installed != null) return _installed;
        try { using var c = new InstalledFontCollection(); _installed = new(c.Families.Select(f => f.Name), StringComparer.OrdinalIgnoreCase); }
        catch { _installed = new(StringComparer.OrdinalIgnoreCase); }
        return _installed;
    }

    public static bool IsInstalled(string name) => Installed().Contains(name);

    public static List<string> AllFamilies()
    {
        var list = new List<string>(Bundled);
        list.AddRange(Installed().Where(n => !list.Contains(n)).OrderBy(n => n));
        return list;
    }
}

/// <summary>Colours and fonts. Dark, light or Windows default; any font the user picks.</summary>
public static class Theme
{
    public static bool Dark = false;
    public static Color Bg, Side, Card, Text, Muted, Line, Accent, SelRow;

    /// <summary>Name of the regular face (for example "Poppins").</summary>
    public static string Family { get; private set; } = "Segoe UI";
    static string? _semi;

    static string SemiOf(string fam) => fam.StartsWith("Segoe UI", StringComparison.OrdinalIgnoreCase) ? "Segoe UI Semibold" : fam + " SemiBold";

    public static void SetFont(string name)
    {
        FontManager.Load();
        name = Lang.ScriptFont(name);
        bool ok = FontManager.Find(name) != null || FontManager.IsInstalled(name);
        Family = ok ? name : (FontManager.Find("Inter") != null ? "Inter" : "Segoe UI");
        var s = SemiOf(Family);
        _semi = FontManager.Find(s) != null || FontManager.IsInstalled(s) ? s : null;
    }

    /// <summary>A font of any family by name (bundled or installed), for previews.</summary>
    public static Font FontOf(string family, float size) => Make(family, size, FontStyle.Regular);

    static Font Make(string name, float size, FontStyle style)
    {
        var fam = FontManager.Find(name);
        return fam != null ? new Font(fam, size, style, GraphicsUnit.Point) : new Font(name, size, style, GraphicsUnit.Point);
    }

    /// <summary>The UI font. Semi-bold uses the bundled semi-bold face, or bold when the family has none.</summary>
    public static Font Font(float size, bool semi = false) =>
        semi ? (_semi != null ? Make(_semi, size, FontStyle.Regular) : Make(Family, size, FontStyle.Bold)) : Make(Family, size, FontStyle.Regular);

    public static bool SystemLight()
    {
        try
        {
            using var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            return k?.GetValue("AppsUseLightTheme") is int v && v == 1;
        }
        catch { return false; }
    }

    /// <summary>mode: "Auto" (follow Windows), "Light" or "Dark".</summary>
    public static void Apply(string mode)
    {
        Dark = mode == "Dark" || (mode != "Light" && !SystemLight());
        if (Dark)
        {
            Bg = Color.FromArgb(8, 20, 16); Side = Color.FromArgb(6, 16, 13); Card = Color.FromArgb(18, 34, 28);
            Text = Color.FromArgb(240, 247, 243); Muted = Color.FromArgb(150, 168, 160); Line = Color.FromArgb(40, 60, 52);
            Accent = Color.FromArgb(29, 181, 127); SelRow = Color.FromArgb(22, 58, 45);
        }
        else
        {
            Bg = Color.FromArgb(240, 247, 243); Side = Color.FromArgb(250, 253, 251); Card = Color.White;
            Text = Color.FromArgb(14, 32, 25); Muted = Color.FromArgb(84, 104, 96); Line = Color.FromArgb(214, 228, 221);
            Accent = Color.FromArgb(0, 106, 78); SelRow = Color.FromArgb(220, 240, 230);
        }
    }

    static GraphicsPath Round(RectangleF q, float rad)
    {
        float dd = Math.Max(1, Math.Min(rad * 2, Math.Min(q.Width, q.Height)));
        var p = new GraphicsPath();
        p.AddArc(q.X, q.Y, dd, dd, 180, 90); p.AddArc(q.Right - dd, q.Y, dd, dd, 270, 90);
        p.AddArc(q.Right - dd, q.Bottom - dd, dd, dd, 0, 90); p.AddArc(q.X, q.Bottom - dd, dd, dd, 90, 90);
        p.CloseFigure(); return p;
    }
    public static GraphicsPath RoundPath(RectangleF q, float rad) => Round(q, rad);

    // ---------- liquid glass ----------

    static Bitmap? _bd; static Size _bdSize; static bool _bdDark;

    /// <summary>The soft colour wash behind the glass, cached for the window size.</summary>
    public static Bitmap Backdrop(Size sz)
    {
        sz = new Size(Math.Max(1, sz.Width), Math.Max(1, sz.Height));
        if (_bd != null && _bdSize == sz && _bdDark == Dark) return _bd;
        _bd?.Dispose();
        var bmp = new Bitmap(sz.Width, sz.Height, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var r = new Rectangle(Point.Empty, sz);
            using (var lg = new LinearGradientBrush(r, Dark ? Color.FromArgb(5, 22, 17) : Color.FromArgb(232, 245, 238),
                                                       Dark ? Color.FromArgb(24, 9, 13) : Color.FromArgb(250, 238, 240), 35f))
                g.FillRectangle(lg, r);
            void Blob(float cx, float cy, float rad, Color c)
            {
                using var p = new GraphicsPath();
                p.AddEllipse(cx - rad, cy - rad, rad * 2, rad * 2);
                using var pb = new PathGradientBrush(p) { CenterColor = c, SurroundColors = new[] { Color.FromArgb(0, c) } };
                g.FillPath(pb, p);
            }
            float w = sz.Width, h = sz.Height, m = Math.Max(w, h);
            int a = Dark ? 110 : 120;
            // Bangladesh flag: a field of green with the red sun
            Blob(w * 0.08f, h * 0.10f, m * 0.46f, Dark ? Color.FromArgb(a, 0, 135, 95) : Color.FromArgb(a, 52, 199, 140));
            Blob(w * 0.30f, h * 0.95f, m * 0.38f, Dark ? Color.FromArgb(a - 30, 0, 106, 78) : Color.FromArgb(a - 30, 110, 220, 170));
            Blob(w * 0.86f, h * 0.80f, m * 0.40f, Dark ? Color.FromArgb(a - 25, 200, 30, 54) : Color.FromArgb(a - 35, 248, 113, 128));
            Blob(w * 0.95f, h * 0.08f, m * 0.26f, Dark ? Color.FromArgb(a - 50, 244, 42, 65) : Color.FromArgb(a - 55, 252, 165, 165));
        }
        _bd = bmp; _bdSize = sz; _bdDark = Dark;
        return bmp;
    }

    /// <summary>Draws the part of the window's colour wash that lies under this control (only inside clip), so glass looks continuous.</summary>
    public static void PaintBackdrop(Graphics g, Control c, Rectangle? clip = null)
    {
        var f = c.FindForm();
        if (f == null || f is not IGlassHost) { g.Clear(Bg); return; }
        var r = Rectangle.Intersect(clip ?? new Rectangle(0, 0, c.Width, c.Height), new Rectangle(0, 0, c.Width, c.Height));
        if (r.Width <= 0 || r.Height <= 0) return;
        var off = f.PointToClient(c.PointToScreen(Point.Empty));
        // inside a scrolling page the wash moves with the content, so Windows can scroll by simply copying pixels
        for (Control? p = c; p != null && p != f; p = p.Parent)
            if (p is ScrollableControl sc && sc.AutoScroll) { off.X -= sc.AutoScrollPosition.X; off.Y -= sc.AutoScrollPosition.Y; }
        var bd = Backdrop(f.ClientSize);
        if (off.X + r.Right <= bd.Width && off.Y + r.Bottom <= bd.Height && off.X + r.X >= 0 && off.Y + r.Y >= 0)
        {
            Blit(g, bd, r, new Rectangle(off.X + r.X, off.Y + r.Y, r.Width, r.Height), true);
            return;
        }
        // below the first screenful: continue with mirrored copies (bands), so the wash stays seamless and fast
        // the first and last rows of the wash are darker edges; leave them out so mirrored bands meet without a line
        int H = Math.Max(2, bd.Height - 2), sx = Math.Clamp(off.X + r.X, 0, Math.Max(0, bd.Width - 1));
        int w = Math.Min(r.Width, bd.Width - sx);
        int y = off.Y + r.Y, end = off.Y + r.Bottom, dy = r.Y;
        var st = g.CompositingMode; var iq = g.InterpolationMode; var po = g.PixelOffsetMode;
        g.CompositingMode = CompositingMode.SourceCopy; g.InterpolationMode = InterpolationMode.NearestNeighbor; g.PixelOffsetMode = PixelOffsetMode.Half;
        while (y < end)
        {
            int k = (int)Math.Floor(y / (double)H), local = y - k * H, bh = Math.Min(H - local, end - y);
            // odd bands are the mirror image: take them from a flipped copy, row for row, so there is no seam
            var src = (k & 1) != 0 ? Flipped(bd) : bd;
            int sy = local + 1;   // skip the edge row (same offset for the flipped copy)
            g.DrawImage(src, new Rectangle(r.X, dy, w, bh), sx, sy, w, bh, GraphicsUnit.Pixel, EdgeClamp);
            y += bh; dy += bh;
        }
        g.CompositingMode = st; g.InterpolationMode = iq; g.PixelOffsetMode = po;
    }

    // GDI+ samples just outside the part of a picture it draws; repeating the edge stops thin dark lines at the seams
    static readonly System.Drawing.Imaging.ImageAttributes EdgeClamp = MakeClamp();
    static System.Drawing.Imaging.ImageAttributes MakeClamp() { var a = new System.Drawing.Imaging.ImageAttributes(); a.SetWrapMode(WrapMode.TileFlipXY); return a; }

    static Bitmap? _flip, _flipOf;
    static Bitmap Flipped(Bitmap bd)
    {
        if (_flipOf == bd && _flip != null) return _flip;
        _flip?.Dispose();
        _flip = (Bitmap)bd.Clone(); _flip.RotateFlip(RotateFlipType.RotateNoneFlipY); _flipOf = bd;
        return _flip;
    }

    internal static void Blit(Graphics g, Bitmap src, Rectangle dst, Rectangle from, bool copy)
    {
        var st = g.CompositingMode; var iq = g.InterpolationMode; var po = g.PixelOffsetMode; var cq = g.CompositingQuality;
        g.CompositingMode = copy ? CompositingMode.SourceCopy : CompositingMode.SourceOver;
        g.InterpolationMode = InterpolationMode.NearestNeighbor; g.PixelOffsetMode = PixelOffsetMode.Half; g.CompositingQuality = CompositingQuality.HighSpeed;
        g.DrawImage(src, dst, from.X, from.Y, from.Width, from.Height, GraphicsUnit.Pixel, EdgeClamp);
        g.CompositingMode = st; g.InterpolationMode = iq; g.PixelOffsetMode = po; g.CompositingQuality = cq;
    }

    // Rendered glass cards, kept by size: drawing a large rounded card with soft edges is slow, copying it is fast.
    static readonly Dictionary<(int, int, int, bool, bool), Bitmap> _cards = new();
    internal static Bitmap CardLayer(int w, int h, int radius, bool solid)
    {
        var key = (w, h, radius, solid, Dark);
        if (_cards.TryGetValue(key, out var b)) return b;
        if (_cards.Count > 60) { foreach (var v in _cards.Values) v.Dispose(); _cards.Clear(); }
        b = new Bitmap(Math.Max(1, w), Math.Max(1, h), System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
        using (var g = Graphics.FromImage(b)) PaintCard(g, new Rectangle(0, 0, w, h), radius, solid);
        _cards[key] = b;
        return b;
    }

    /// <summary>
    /// Paints exactly what is behind a see-through control: the colour wash, plus the glass card or sidebar it sits on.
    /// Done straight from cached pictures, so nested see-through controls stay fast.
    /// </summary>
    public static void PaintBehind(Graphics g, Control c, Rectangle clip)
    {
        var r = Rectangle.Intersect(clip, new Rectangle(0, 0, c.Width, c.Height));
        if (r.Width <= 0 || r.Height <= 0) return;
        PaintBackdrop(g, c, r);
        for (var p = c.Parent; p != null && p is not Form; p = p.Parent)
            if (p is IGlassSurface s)
            {
                var off = p.PointToClient(c.PointToScreen(Point.Empty));
                s.PaintSurface(g, new Rectangle(off.X + r.X, off.Y + r.Y, r.Width, r.Height), r.Location);
                break;
            }
    }

    /// <summary>Colour wash plus a glass card filling the control, limited to the clip area.</summary>
    public static void PaintGlass(Graphics g, Control c, Rectangle clip, int radius = 14, bool solid = false)
    {
        PaintBackdrop(g, c, clip);
        var r = Rectangle.Intersect(clip, new Rectangle(0, 0, c.Width, c.Height));
        if (r.Width <= 0 || r.Height <= 0) return;
        Blit(g, CardLayer(c.Width, c.Height, radius, solid), r, r, false);
    }

    /// <summary>Frosted glass card: soft shadow, see-through fill, glossy top and a bright edge.</summary>
    public static void PaintCard(Graphics g, Rectangle r, int radius = 14, bool solid = false)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var q = new RectangleF(r.X + 1.5f, r.Y + 1, r.Width - 3, r.Height - 5);
        using (var sp = Round(new RectangleF(q.X + 1, q.Y + 3, q.Width - 2, q.Height + 1), radius))
        using (var sb = new SolidBrush(Color.FromArgb(Dark ? 80 : 20, 20, 30, 60)))
            g.FillPath(sb, sp);
        using var p = Round(q, radius);
        Color fill = solid ? Card : Dark ? Color.FromArgb(26, 255, 255, 255) : Color.FromArgb(155, 255, 255, 255);
        using (var fb = new SolidBrush(fill)) g.FillPath(fb, p);
        if (!solid)
        {
            var top = new RectangleF(q.X, q.Y, q.Width, Math.Max(2, q.Height * 0.55f));
            using var gl = new LinearGradientBrush(top, Color.FromArgb(Dark ? 22 : 110, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), 90f);
            var st = g.Save(); g.SetClip(p); g.FillRectangle(gl, top); g.Restore(st);
        }
        using (var outer = new Pen(Dark ? Color.FromArgb(70, 0, 0, 0) : Color.FromArgb(30, 40, 60, 90))) g.DrawPath(outer, p);
        using var edge = new Pen(Color.FromArgb(Dark ? 45 : 235, 255, 255, 255));
        using var inner = Round(new RectangleF(q.X + 1, q.Y + 1, q.Width - 2, q.Height - 2), radius - 1);
        g.DrawPath(edge, inner);
    }

    /// <summary>Glass track with a filled accent pill for the chosen item.</summary>
    public static void PaintPill(Graphics g, RectangleF r, bool on, bool hot = false)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using var p = Round(r, r.Height / 2);
        if (on)
        {
            using var lg = new LinearGradientBrush(r, Color.FromArgb(16, 160, 112), Color.FromArgb(0, 106, 78), 90f);
            g.FillPath(lg, p);
            using var e = new Pen(Color.FromArgb(120, 255, 255, 255)); g.DrawPath(e, p);
        }
        else if (hot)
        {
            using var b = new SolidBrush(Color.FromArgb(Dark ? 28 : 120, 255, 255, 255)); g.FillPath(b, p);
        }
    }

    static Theme()
    {
        FontManager.Load();
        SetFont("Inter");
        Apply("Auto");
    }
}
