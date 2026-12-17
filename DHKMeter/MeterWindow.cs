using System.Drawing.Drawing2D;
using Microsoft.Win32;

namespace BDMeter;

public sealed class MeterWindow : Form, IGlassHost
{
    static Color Bg => Theme.Bg;
    static Color Card => Theme.Card;
    static Color TextC => Theme.Text;
    static Color Muted => Theme.Muted;
    static Color Line => Theme.Line;
    static Color Accent => Theme.Accent;
    static Color DownC => Palette.Down;
    static Color UpC => Palette.Up;
    const double GB = 1024.0 * 1024 * 1024;

    readonly Sampler _sampler;
    readonly UsageStore _store;
    readonly Settings _s;
    readonly AppTracker _tracker;
    readonly Action _onSettingsChanged;
    readonly Action _restartAsAdmin;
    readonly Func<bool, bool> _setAdminMode;
    readonly Action _onThemeChanged;

    public const int PageCount = 6;
    static readonly string[] PageNames = { "Overview", "Apps", "Connections", "Reports", "Limits", "Settings" };
    readonly Panel[] _pages = new Panel[PageCount];
    readonly NavItem[] _tabs = new NavItem[PageCount];
    int _page;
    bool _loading = true, _themePending;
    internal bool ForceClose;
    public int CurrentPage => _page;

    // overview
    Label _downVal = null!, _upVal = null!, _todayLbl = null!, _monthLbl = null!, _sessionLbl = null!, _lanLbl = null!;
    GraphControl _graph = null!;
    Segmented _segStyle = null!, _segSep = null!;
    WidgetPreview _preview = null!;
    // apps
    DataGridView _grid = null!;
    ComboBox _period = null!;
    Banner _appsBanner = null!, _connBanner = null!;
    Dictionary<string, (double d, double u)> _live = new();
    // connections
    DataGridView _connGrid = null!;
    ComboBox _connFilter = null!;
    // reports
    ComboBox _range = null!;
    BarChart _chart = null!;
    DataGridView _repGrid = null!;
    Label _repDown = null!, _repUp = null!, _repAvg = null!, _repPeak = null!;
    bool _reportDirty = true;
    int _repTick;
    // limits
    LimitMeter _meter = null!;
    // chrome
    Panel _side = null!;
    TitleBar _title = null!;
    Label _adminState = null!, _updateLink = null!;
    readonly List<RoundButton> _colorButtons = new();

    sealed class Banner { public GlassPanel P = null!; public Label T = null!; public Button B = null!; }

    public MeterWindow(Sampler sampler, UsageStore store, Settings s, AppTracker tracker,
                    Action onSettingsChanged, Action restartAsAdmin, Func<bool, bool> setAdminMode, Action onThemeChanged)
    {
        _sampler = sampler; _store = store; _s = s; _tracker = tracker;
        _onSettingsChanged = onSettingsChanged; _restartAsAdmin = restartAsAdmin; _setAdminMode = setAdminMode;
        _onThemeChanged = onThemeChanged;

        Text = "BD Meter";
        BackColor = Bg; ForeColor = TextC;
        Font = Theme.Font(9.5f);
        ClientSize = new Size(900, 600);
        MinimumSize = new Size(780, 520);
        StartPosition = FormStartPosition.CenterScreen;
        Icon = IconFactory.Make();
        DoubleBuffered = true;

        _pages[0] = BuildOverview();
        _pages[1] = BuildApps();
        _pages[2] = BuildConnections();
        _pages[3] = BuildReports();
        _pages[4] = BuildLimits();
        _pages[5] = BuildSettings();
        foreach (var p in _pages) { p.Dock = DockStyle.Fill; Controls.Add(p); }
        BuildSide();
        _title = new TitleBar(this);
        Controls.Add(_title);
        Controls.SetChildIndex(_title, Controls.Count - 1);  // docked first: full width along the top
        Controls.SetChildIndex(_side, Controls.Count - 2);   // then the sidebar, so it never covers the pages
        Activated += (_, _) => _title.Invalidate(); Deactivate += (_, _) => _title.Invalidate();
        TextChanged += (_, _) => _title.Invalidate();
        Resize += (_, _) => Invalidate(true);
        ShowPage(0);
        _loading = false;
    }

    // ---------- chrome ----------

    void BuildSide()
    {
        _side = new GlassSide { Dock = DockStyle.Left, Width = 200, Padding = new Padding(12, 16, 12, 12) };
        var title = new BLabel
        {
            Text = "BD Meter", AutoSize = false, Height = 52, Dock = DockStyle.Top, ForeColor = TextC,
            Font = Theme.Font(14f, true), TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(46, 0, 0, 6), BackColor = Color.Transparent
        };
        title.Controls.Add(new PictureBox { Image = IconFactory.Draw(64), SizeMode = PictureBoxSizeMode.Zoom, Size = new Size(34, 34), Location = new Point(4, 6), BackColor = Color.Transparent });
        _adminState = new BLabel
        {
            AutoSize = false, Height = 40, Dock = DockStyle.Bottom, ForeColor = Muted, Font = Theme.Font(8.5f),
            TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(10, 0, 0, 0), BackColor = Color.Transparent
        };
        _updateLink = new BLabel
        {
            AutoSize = false, Height = 44, Dock = DockStyle.Bottom, ForeColor = Theme.Accent, Font = Theme.Font(8.5f, true),
            TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(10, 0, 6, 0), BackColor = Color.Transparent,
            Cursor = Cursors.Hand, Visible = false
        };
        _updateLink.Click += (_, _) => UpdateCheck.OpenDownloadPage();
        var nav = new BPanel { Dock = DockStyle.Fill, BackColor = Color.Transparent, Padding = new Padding(0, 8, 0, 0) };
        for (int i = PageCount - 1; i >= 0; i--)
        {
            int idx = i;
            var b = new NavItem { Text = Lang.T(PageNames[i]), Dock = DockStyle.Top };
            b.Click += (_, _) => ShowPage(idx);
            _tabs[i] = b; nav.Controls.Add(b);
        }
        _side.Controls.Add(nav);
        _side.Controls.Add(_adminState);
        _side.Controls.Add(_updateLink);
        _side.Controls.Add(title);
        Controls.Add(_side);
    }

    protected override CreateParams CreateParams
    {
        get { return base.CreateParams; }
    }

    protected override void OnPaintBackground(PaintEventArgs e) => e.Graphics.DrawImageUnscaled(Theme.Backdrop(ClientSize), 0, 0);

    static void StyleCombo(ComboBox c)
    {
        c.DrawMode = DrawMode.OwnerDrawFixed; c.ItemHeight = 28; c.FlatStyle = FlatStyle.Flat;
        c.BackColor = Card; c.ForeColor = TextC;
        c.DrawItem += (_, e) =>
        {
            if (e.Index < 0 || (e.State & DrawItemState.ComboBoxEdit) != 0) return;   // the closed box is drawn by RoundCombo
            bool hot = (e.State & DrawItemState.Selected) != 0 && (e.State & DrawItemState.ComboBoxEdit) == 0;
            using var bg = new SolidBrush(hot ? Theme.SelRow : Card);
            e.Graphics.FillRectangle(bg, e.Bounds);
            TextRenderer.DrawText(e.Graphics, c.Items[e.Index]?.ToString(), c.Font,
                new Rectangle(e.Bounds.X + 10, e.Bounds.Y, e.Bounds.Width - 8, e.Bounds.Height), TextC,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
        };
    }

    internal void ShowPage(int i)
    {
        _page = i;
        for (int k = 0; k < PageCount; k++)
        {
            _pages[k].Visible = k == i;
            _tabs[k].Selected = k == i;
        }
        _reportDirty = true;
        UpdateView();
    }

    static Label L(string t, float size = 9.5f, Color? c = null, bool semibold = false, int maxW = 0) => new BLabel
    {
        Text = Lang.T(t), AutoSize = true, ForeColor = c ?? TextC, Font = Theme.Font(size, semibold), BackColor = Color.Transparent,
        MaximumSize = new Size(maxW, 0)
    };

    Panel MakeCard(string title, out Label value, float valueSize, Color valueColor)
    {
        var p = new GlassPanel { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 10, 4), Padding = new Padding(16, 12, 16, 8) };
        var t = L(title, 8.5f, Muted, true); t.Location = new Point(16, 12);
        value = L("-", valueSize, valueColor, true); value.Location = new Point(16, 32);
        p.Controls.Add(t); p.Controls.Add(value);
        var v = value;
        p.Resize += (_, _) => v.MaximumSize = new Size(Math.Max(40, p.Width - 32), 0);
        value.MaximumSize = new Size(150, 0);
        return p;
    }

    Panel NewPage() => new WashPanel { Padding = new Padding(22, 20, 22, 16) };

    void RefreshChips()
    {
        if (_segStyle == null) return;
        _segStyle.SelectedIndex = _s.GraphStyle == "Bars" ? 1 : 0;
        _segSep.SelectedIndex = _s.GraphSeparate ? 1 : 0;
    }

    // ---------- overview ----------

    Panel BuildOverview()
    {
        var page = NewPage();
        var table = new BTable { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, BackColor = Color.Transparent };
        table.RowStyles.Add(new RowStyle(SizeType.Absolute, 92));
        table.RowStyles.Add(new RowStyle(SizeType.Absolute, 50));
        table.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        table.RowStyles.Add(new RowStyle(SizeType.Absolute, 104));

        var top = new BTable { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, BackColor = Color.Transparent };
        top.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        top.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        top.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        top.Controls.Add(MakeCard("↓  DOWNLOAD", out _downVal, 21f, DownC), 0, 0);
        top.Controls.Add(MakeCard("↑  UPLOAD", out _upVal, 21f, UpC), 1, 0);
        table.Controls.Add(top, 0, 0);

        var chips = new BFlow { Dock = DockStyle.Fill, BackColor = Color.Transparent, WrapContents = false, Padding = new Padding(0, 6, 0, 0) };
        _segStyle = new Segmented(new[] { "Area", "Bars" }, _s.GraphStyle == "Bars" ? 1 : 0) { Margin = new Padding(0, 0, 12, 0) };
        _segStyle.Changed += i => { _s.GraphStyle = i == 1 ? "Bars" : "Area"; _s.Save(); _onSettingsChanged(); UpdateView(); };
        _segSep = new Segmented(new[] { "Together", "Separate" }, _s.GraphSeparate ? 1 : 0);
        _segSep.Changed += i => { _s.GraphSeparate = i == 1; _s.Save(); _onSettingsChanged(); UpdateView(); };
        chips.Controls.Add(_segStyle); chips.Controls.Add(_segSep);
        table.Controls.Add(chips, 0, 1);

        _graph = new GraphControl { Dock = DockStyle.Fill, Margin = new Padding(0, 4, 0, 10) };
        table.Controls.Add(_graph, 0, 2);

        var bottom = new BTable { Dock = DockStyle.Fill, ColumnCount = 4, RowCount = 1, BackColor = Color.Transparent };
        bottom.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        for (int i = 0; i < 4; i++) bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25));
        bottom.Controls.Add(MakeCard("TODAY", out _todayLbl, 10.5f, TextC), 0, 0);
        bottom.Controls.Add(MakeCard("THIS PERIOD", out _monthLbl, 10.5f, TextC), 1, 0);
        bottom.Controls.Add(MakeCard("THIS SESSION", out _sessionLbl, 10.5f, TextC), 2, 0);
        bottom.Controls.Add(MakeCard("LAN TODAY", out _lanLbl, 10.5f, TextC), 3, 0);
        table.Controls.Add(bottom, 0, 3);

        page.Controls.Add(table);
        RefreshChips();
        return page;
    }

    // ---------- shared pieces ----------

    Banner MakeBanner()
    {
        var b = new Banner();
        b.P = new GlassPanel { Dock = DockStyle.Top, Height = 52, Padding = new Padding(14, 0, 14, 0) };
        b.T = L("", 9.5f, TextC); b.T.Location = new Point(14, 16);
        b.B = new RoundButton
        {
            Text = Lang.T("Turn on admin mode"), Primary = true,
            Height = 32, Width = 190, Anchor = AnchorStyles.Top | AnchorStyles.Right
        };
        b.B.Click += (_, _) => _restartAsAdmin();
        b.B.Location = new Point(560, 10);
        var bn = b;
        bn.P.Resize += (_, _) => bn.B.Left = bn.P.Width - bn.B.Width - 14;
        b.P.Controls.Add(b.T); b.P.Controls.Add(b.B);
        return b;
    }

    void UpdateBanner(Banner b)
    {
        if (!_s.TrackApps) { b.P.Visible = true; b.T.Text = Lang.T("Per-app tracking is switched off in Settings."); b.B.Visible = false; }
        else if (!AppTracker.IsAdmin) { b.P.Visible = true; b.T.Text = Lang.T("Per-app details and connections need administrator rights."); b.B.Visible = true; }
        else if (!_tracker.Running && _tracker.Error != null) { b.P.Visible = true; b.T.Text = Lang.F("Tracking error: {0}", _tracker.Error); b.B.Visible = false; }
        else b.P.Visible = false;
    }

    DataGridView MakeGrid((string h, int w, bool right)[] cols)
    {
        var g = new DataGridView
        {
            Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false, AllowUserToDeleteRows = false,
            AllowUserToResizeRows = false, RowHeadersVisible = false, BorderStyle = BorderStyle.None,
            BackgroundColor = Card, GridColor = Line, EnableHeadersVisualStyles = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect, MultiSelect = false,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill, CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal,
            ColumnHeadersHeight = 34, RowTemplate = { Height = 30 },
            ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None
        };
        g.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
        { BackColor = Card, ForeColor = Muted, SelectionBackColor = Card, SelectionForeColor = Muted, Font = Theme.Font(9f, true) };
        g.DefaultCellStyle = new DataGridViewCellStyle
        { BackColor = Card, ForeColor = TextC, SelectionBackColor = Theme.SelRow, SelectionForeColor = TextC, Font = Theme.Font(9.5f) };
        typeof(DataGridView).GetProperty("DoubleBuffered", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)?.SetValue(g, true);
        g.AlternatingRowsDefaultCellStyle = new DataGridViewCellStyle { BackColor = Theme.Dark ? Color.FromArgb(34, 38, 46) : Color.FromArgb(249, 251, 254) };
        g.DefaultCellStyle.Padding = new Padding(6, 0, 6, 0);
        g.ColumnHeadersDefaultCellStyle.Padding = new Padding(6, 0, 6, 0);
        foreach (var (h, w, right) in cols)
        {
            var c = new DataGridViewTextBoxColumn { HeaderText = Lang.T(h), FillWeight = w };
            if (right) { c.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight; c.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleRight; }
            g.Columns.Add(c);
        }
        return g;
    }

    /// <summary>Puts a table on a solid glass card with an optional heading.</summary>
    static Control GridCard(DataGridView g, string? title = null)
    {
        var card = new GlassPanel { Solid = true, Dock = DockStyle.Fill, Padding = new Padding(14, title == null ? 10 : 6, 14, 14), Margin = new Padding(0, 4, 0, 0) };
        card.Controls.Add(g);
        if (title != null)
            card.Controls.Add(new BLabel { Text = Lang.T(title), Dock = DockStyle.Top, Height = 34, Font = Theme.Font(10.5f, true), ForeColor = Theme.Text, BackColor = Color.Transparent, TextAlign = ContentAlignment.MiddleLeft });
        return card;
    }

    static void FillGrid(DataGridView grid, List<string[]> rows)
    {
        int first = grid.FirstDisplayedScrollingRowIndex;
        grid.SuspendLayout();
        if (grid.Rows.Count != rows.Count) { grid.Rows.Clear(); foreach (var _ in rows) grid.Rows.Add(); }
        for (int i = 0; i < rows.Count; i++)
            for (int c = 0; c < rows[i].Length; c++)
            {
                var cell = grid.Rows[i].Cells[c];
                if (!Equals(cell.Value, rows[i][c])) cell.Value = rows[i][c];
            }
        if (first >= 0 && first < grid.Rows.Count) try { grid.FirstDisplayedScrollingRowIndex = first; } catch { }
        grid.ResumeLayout();
    }

    ComboBox BarCombo(Panel bar, string label, string[] items, int sel, int comboLeft, int width, EventHandler changed)
    {
        var lbl = L(label, 9.5f, Muted); lbl.Location = new Point(0, 12);
        var c = new RoundCombo { Width = width + 20, Location = new Point(comboLeft, 4), BackColor = Card, ForeColor = TextC };
        StyleCombo(c);
        c.Items.AddRange(items.Select(Lang.T).ToArray()); c.SelectedIndex = sel;
        c.SelectedIndexChanged += changed;
        bar.Controls.Add(lbl); bar.Controls.Add(c);
        return c;
    }

    // ---------- apps ----------

    Panel BuildApps()
    {
        var page = NewPage();
        _appsBanner = MakeBanner();
        var bar = new BPanel { Dock = DockStyle.Top, Height = 44, BackColor = Color.Transparent };
        _period = BarCombo(bar, "Show usage for:", new[] { "Last 24 hours", "Today", "Last 7 days", "This billing period", "Last 30 days" }, 1, 112, 170, (_, _) => UpdateApps());
        _grid = MakeGrid(new[] { ("Application", 160, false), ("↓ Now", 80, true), ("↑ Now", 80, true), ("↓ Total", 80, true), ("↑ Total", 80, true) });
        page.Controls.Add(GridCard(_grid)); page.Controls.Add(bar); page.Controls.Add(_appsBanner.P);
        return page;
    }

    Dictionary<string, Usage> AppsData(int idx)
    {
        var today = DateTime.Now.Date;
        return idx switch
        {
            0 => _store.AppsSince(DateTime.Now.AddHours(-24)),
            2 => _store.AppsRange(today.AddDays(-6)),
            3 => _store.AppsRange(_store.PeriodStart()),
            4 => _store.AppsRange(today.AddDays(-29)),
            _ => _store.AppsRange(today)
        };
    }

    void UpdateApps()
    {
        UpdateBanner(_appsBanner);
        var data = AppsData(_period.SelectedIndex);
        foreach (var k in _live.Keys) if (!data.ContainsKey(k)) data[k] = new Usage();
        var rows = data.OrderByDescending(kv => kv.Value.Total + (_live.TryGetValue(kv.Key, out var l) ? l.d + l.u : 0))
                       .Take(200)
                       .Select(kv =>
                       {
                           _live.TryGetValue(kv.Key, out var lv);
                           return new[] { kv.Key, lv.d > 0 ? Fmt.RateText(lv.d, _s.UseBits) : "", lv.u > 0 ? Fmt.RateText(lv.u, _s.UseBits) : "",
                                          Fmt.Size(kv.Value.Down), Fmt.Size(kv.Value.Up) };
                       }).ToList();
        FillGrid(_grid, rows);
    }

    // ---------- connections ----------

    Panel BuildConnections()
    {
        var page = NewPage();
        _connBanner = MakeBanner();
        var bar = new BPanel { Dock = DockStyle.Top, Height = 44, BackColor = Color.Transparent };
        _connFilter = BarCombo(bar, "Show:", new[] { "Active in the last 30 seconds", "Everything this session" }, 0, 52, 240, (_, _) => UpdateConns());
        _connGrid = MakeGrid(new[] { ("Application", 130, false), ("Remote server", 220, false), ("Port", 45, true), ("↓ Received", 80, true), ("↑ Sent", 80, true), ("Last active", 80, true) });
        page.Controls.Add(GridCard(_connGrid)); page.Controls.Add(bar); page.Controls.Add(_connBanner.P);
        return page;
    }

    void UpdateConns()
    {
        UpdateBanner(_connBanner);
        var within = _connFilter.SelectedIndex == 0 ? TimeSpan.FromSeconds(30) : (TimeSpan?)null;
        var rows = _tracker.Connections(within).OrderByDescending(c => c.Down + c.Up).Take(300)
            .Select(c => new[]
            {
                c.App, _tracker.HostOf(c.Ip), c.Port.ToString(), Fmt.Size(c.Down), Fmt.Size(c.Up),
                (DateTime.Now - c.Last).TotalSeconds < 5 ? "now" : c.Last.ToString("HH:mm:ss")
            }).ToList();
        FillGrid(_connGrid, rows);
    }

    // ---------- reports ----------

    Panel BuildReports()
    {
        var page = NewPage();
        var table = new BTable { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, BackColor = Color.Transparent };
        table.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
        table.RowStyles.Add(new RowStyle(SizeType.Absolute, 100));
        table.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
        table.RowStyles.Add(new RowStyle(SizeType.Percent, 50));

        var bar = new BPanel { Dock = DockStyle.Fill, BackColor = Color.Transparent };
        _range = BarCombo(bar, "Show:", new[] { "Last 24 hours", "Last 7 days", "Last 30 days", "Last 12 weeks", "Last 12 months" }, 2, 52, 170, (_, _) => { _reportDirty = true; UpdateReports(); });
        table.Controls.Add(bar, 0, 0);

        var cards = new BTable { Dock = DockStyle.Fill, ColumnCount = 4, RowCount = 1, BackColor = Color.Transparent };
        cards.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        for (int i = 0; i < 4; i++) cards.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25));
        cards.Controls.Add(MakeCard("↓  DOWNLOADED", out _repDown, 12f, DownC), 0, 0);
        cards.Controls.Add(MakeCard("↑  UPLOADED", out _repUp, 12f, UpC), 1, 0);
        cards.Controls.Add(MakeCard("AVERAGE", out _repAvg, 12f, TextC), 2, 0);
        cards.Controls.Add(MakeCard("BUSIEST", out _repPeak, 12f, TextC), 3, 0);
        table.Controls.Add(cards, 0, 1);

        _chart = new BarChart { Dock = DockStyle.Fill, Margin = new Padding(0, 10, 0, 8) };
        table.Controls.Add(_chart, 0, 2);
        _repGrid = MakeGrid(new[] { ("Application", 150, false), ("Share", 130, false), ("↓ Down", 80, true), ("↑ Up", 80, true), ("Total", 80, true) });
        _repGrid.CellPainting += (_, e) =>
        {
            if (e.RowIndex < 0 || e.ColumnIndex != 1 || e.Graphics == null) return;
            e.PaintBackground(e.CellBounds, true);
            if (e.Value is string sv && double.TryParse(sv, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var fr))
            {
                var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
                var cb = e.CellBounds;
                var track = new RectangleF(cb.X + 8, cb.Y + cb.Height / 2f - 4, cb.Width - 60, 8);
                using (var tp = Theme.RoundPath(track, 4)) using (var tb = new SolidBrush(Theme.Dark ? Color.FromArgb(50, 255, 255, 255) : Color.FromArgb(226, 232, 240))) g.FillPath(tb, tp);
                var fill = new RectangleF(track.X, track.Y, Math.Max(8, track.Width * (float)fr), 8);
                using (var fp = Theme.RoundPath(fill, 4)) using (var fb = new System.Drawing.Drawing2D.LinearGradientBrush(new RectangleF(track.X, track.Y, track.Width, 8), Palette.Down, Palette.Up, 0f)) g.FillPath(fb, fp);
                TextRenderer.DrawText(g, $"{fr * 100:0}%", e.CellStyle!.Font, new Rectangle((int)track.Right + 6, cb.Y, 48, cb.Height), Theme.Muted, TextFormatFlags.VerticalCenter | TextFormatFlags.Left);
            }
            e.Handled = true;
        };
        table.Controls.Add(GridCard(_repGrid, "Top apps"), 0, 3);
        page.Controls.Add(table);
        return page;
    }

    static DateTime Monday(DateTime d) => d.Date.AddDays(-(((int)d.DayOfWeek + 6) % 7));

    void UpdateReports()
    {
        _reportDirty = false;
        var now = DateTime.Now; var today = now.Date;
        var data = new List<(string, long, long)>();
        string unit; Dictionary<string, Usage> apps;
        switch (_range.SelectedIndex)
        {
            case 0:
                foreach (var (h, u) in _store.HoursRange(24)) data.Add((h.ToString("HH") + ":00", u.Down, u.Up));
                unit = "per hour"; apps = _store.AppsSince(now.AddHours(-24)); break;
            case 1:
            case 2:
            {
                int n = _range.SelectedIndex == 1 ? 7 : 30;
                foreach (var (d, u) in _store.DaysRange(today.AddDays(-(n - 1)), today))
                    data.Add((n == 7 ? d.ToString("ddd d") : d.ToString("d MMM"), u.Down, u.Up));
                unit = "per day"; apps = _store.AppsRange(today.AddDays(-(n - 1))); break;
            }
            case 3:
            {
                var start = Monday(today).AddDays(-7 * 11);
                var days = _store.DaysRange(start, today);
                for (int w = 0; w < 12; w++)
                {
                    var ws = start.AddDays(7 * w); long dn = 0, up = 0;
                    foreach (var (d, u) in days) if (d >= ws && d < ws.AddDays(7)) { dn += u.Down; up += u.Up; }
                    data.Add((ws.ToString("d MMM"), dn, up));
                }
                unit = "per week"; apps = _store.AppsRange(start); break;
            }
            default:
            {
                var start = new DateTime(today.Year, today.Month, 1).AddMonths(-11);
                var days = _store.DaysRange(start, today);
                for (int m = 0; m < 12; m++)
                {
                    var ms = start.AddMonths(m); long dn = 0, up = 0;
                    foreach (var (d, u) in days) if (d.Year == ms.Year && d.Month == ms.Month) { dn += u.Down; up += u.Up; }
                    data.Add((ms.ToString("MMM"), dn, up));
                }
                unit = "per month"; apps = _store.AppsRange(start); break;
            }
        }
        _chart.Data = data; _chart.Invalidate();
        long td = data.Sum(x => x.Item2), tu = data.Sum(x => x.Item3);
        _repDown.Text = Fmt.Size(td);
        _repUp.Text = Fmt.Size(tu);
        _repAvg.Text = Fmt.Size(data.Count == 0 ? 0 : (td + tu) / data.Count) + "\n" + Lang.T(unit);
        var peak = data.OrderByDescending(x => x.Item2 + x.Item3).First();
        _repPeak.Text = peak.Item2 + peak.Item3 == 0 ? "-" : $"{peak.Item1}\n{Fmt.Size(peak.Item2 + peak.Item3)}";
        double all = Math.Max(1, apps.Values.Sum(u => (double)u.Total));
        FillGrid(_repGrid, apps.OrderByDescending(kv => kv.Value.Total).Take(100)
            .Select(kv => new[] { kv.Key, (kv.Value.Total / all).ToString("0.000", System.Globalization.CultureInfo.InvariantCulture), Fmt.Size(kv.Value.Down), Fmt.Size(kv.Value.Up), Fmt.Size(kv.Value.Total) }).ToList());
    }

    // ---------- settings-style pages ----------

    FlowLayoutPanel? _sec;
    readonly List<(Panel page, GlassPanel card)> _secCards = new();

    // width never depends on whether the scrollbar is showing, so layout cannot rock back and forth
    static int CardWidth(Panel page) => Math.Max(300, page.Width - page.Padding.Horizontal - SystemInformation.VerticalScrollBarWidth - 4);

    FlowLayoutPanel T(FlowLayoutPanel flow) => _sec ?? flow;
    void Add(FlowLayoutPanel flow, Control c)
    {
        var target = T(flow);
        target.Controls.Add(c);
        // notes wrap inside their card, whatever the language makes their length
        if (c is Label l && l.AutoSize)
        {
            int want = l.MaximumSize.Width;
            // the section's inner panel sizes itself to its content, so measure the card around it
            Control box = target.AutoSize && target.Parent != null ? target.Parent : target;
            void Fit()
            {
                int room = Math.Max(160, box.ClientSize.Width - box.Padding.Horizontal - l.Margin.Horizontal - 4);
                int w = want > 0 ? Math.Min(want, room) : room;
                if (l.MaximumSize.Width != w) l.MaximumSize = new Size(w, 0);
            }
            Fit();
            box.Resize += (_, _) => Fit();
        }
    }

    FlowLayoutPanel NewFlow(Panel page)
    {
        _sec = null;
        page.AutoScroll = true;
        page.Resize += (_, _) =>
        {
            foreach (var (p, card) in _secCards) if (p == page && card.Width != CardWidth(page)) card.Width = CardWidth(page);
        };
        var flow = new BFlow { Dock = DockStyle.Top, AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, BackColor = Color.Transparent };
        page.Controls.Add(flow);
        return flow;
    }

    /// <summary>Starts a new glass card on a settings-style page; following rows go inside it.</summary>
    void Section(FlowLayoutPanel flow, string t)
    {
        var card = new GlassPanel { Padding = new Padding(20, 14, 20, 16), Margin = new Padding(0, 0, 0, 14) };
        var inner = new BFlow { AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, BackColor = Color.Transparent, Location = new Point(20, 14), Margin = Padding.Empty };
        var l = L(t, 11f, TextC, true); l.Margin = new Padding(0, 0, 0, 8); inner.Controls.Add(l);
        card.Controls.Add(inner);
        void Fit() { int b = 0; foreach (Control c in inner.Controls) if (c.Visible) b = Math.Max(b, c.Bottom + c.Margin.Bottom); int h = inner.Top + b + 18; if (card.Height != h) card.Height = h; }
        inner.Layout += (_, _) => Fit(); inner.SizeChanged += (_, _) => Fit();
        flow.Controls.Add(card);
        var page = (Panel)flow.Parent!;
        _secCards.Add((page, card));
        card.Width = CardWidth(page);
        _sec = inner;
    }

    CheckBox Check(FlowLayoutPanel flow, string text, bool val, Action<bool> set)
    {
        var c = new BCheck { Text = Lang.T(text), Checked = val, AutoSize = true, ForeColor = TextC, Margin = new Padding(0, 3, 0, 3), FlatStyle = FlatStyle.Flat };
        c.FlatAppearance.BorderColor = Muted; c.FlatAppearance.CheckedBackColor = Accent;
        c.CheckedChanged += (_, _) => { if (_loading) return; set(c.Checked); Commit(); };
        Add(flow, c); return c;
    }

    FlowLayoutPanel Row(FlowLayoutPanel flow, string label, Control ctl)
    {
        var r = new BFlow { AutoSize = true, WrapContents = false, BackColor = Color.Transparent, Margin = new Padding(0, 3, 0, 3) };
        var l = L(label); l.Margin = new Padding(0, 6, 12, 0); l.MinimumSize = new Size(210, 0);
        r.Controls.Add(l); r.Controls.Add(ctl); Add(flow, r); return r;
    }

    ComboBox Combo(string[] items, string sel, Action<string> set, int w = 220)
    {
        // the list shows translated text; the setting keeps the original value
        var c = new RoundCombo { Width = w + 20, BackColor = Card, ForeColor = TextC };
        StyleCombo(c);
        c.Items.AddRange(items.Select(Lang.T).ToArray());
        c.SelectedIndex = Math.Max(0, Array.IndexOf(items, sel));
        c.SelectedIndexChanged += (_, _) => { if (_loading || c.SelectedIndex < 0) return; set(items[c.SelectedIndex]); Commit(); };
        return c;
    }

    /// <summary>Font picker that shows every name in its own font.</summary>
    ComboBox FontCombo()
    {
        var fams = FontManager.AllFamilies();
        var c = new RoundCombo { Width = 300, BackColor = Card, ForeColor = TextC, ItemHeight = 30, MaxDropDownItems = 14 };
        var cache = new Dictionary<string, Font>();
        c.DrawItem += (_, e) =>
        {
            if (e.Index < 0 || (e.State & DrawItemState.ComboBoxEdit) != 0) return;   // the closed box is drawn by RoundCombo
            var name = (string)c.Items[e.Index]!;
            bool hot = (e.State & DrawItemState.Selected) != 0 && (e.State & DrawItemState.ComboBoxEdit) == 0;
            using var bg = new SolidBrush(hot ? Theme.SelRow : Card);
            e.Graphics.FillRectangle(bg, e.Bounds);
            e = new DrawItemEventArgs(e.Graphics, e.Font, new Rectangle(e.Bounds.X + 4, e.Bounds.Y, e.Bounds.Width - 4, e.Bounds.Height), e.Index, e.State);
            Font f;
            if (e.Index >= FontManager.Bundled.Length) f = c.Font;
            else if (!cache.TryGetValue(name, out f!)) { try { f = Theme.FontOf(name, 11f); } catch { f = c.Font; } cache[name] = f; }
            TextRenderer.DrawText(e.Graphics, name, f, new Rectangle(e.Bounds.X + 8, e.Bounds.Y, e.Bounds.Width - 70, e.Bounds.Height), TextC,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
            if (e.Index < FontManager.Bundled.Length)
                TextRenderer.DrawText(e.Graphics, "Google", c.Font, new Rectangle(e.Bounds.Right - 62, e.Bounds.Y, 56, e.Bounds.Height), Muted,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.Right);
        };
        c.DrawValue = (g, r) =>
        {
            var name = c.SelectedItem?.ToString() ?? "";
            int i = Array.IndexOf(FontManager.Bundled, name);
            var f = i >= 0 && cache.TryGetValue(name, out var cf) ? cf : c.Font;
            if (i >= 0 && f == c.Font) { try { f = cache[name] = Theme.FontOf(name, 11f); } catch { } }
            TextRenderer.DrawText(g, name, f, new Rectangle(r.X, r.Y, r.Width - 56, r.Height), TextC, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
            if (i >= 0) TextRenderer.DrawText(g, "Google", c.Font, new Rectangle(r.Right - 56, r.Y, 52, r.Height), Muted, TextFormatFlags.VerticalCenter | TextFormatFlags.Right);
        };
        c.Items.AddRange(fams.ToArray());
        c.SelectedItem = _s.FontName; if (c.SelectedIndex < 0) c.SelectedItem = Theme.Family; if (c.SelectedIndex < 0) c.SelectedIndex = 0;
        c.SelectedIndexChanged += (_, _) => { if (_loading) return; _s.FontName = (string)c.SelectedItem!; _themePending = true; Commit(); };
        return c;
    }

    RoundNumber Num(decimal min, decimal max, decimal val, decimal inc, int dec, Action<decimal> set)
    {
        var n = new RoundNumber { Minimum = min, Maximum = max, Increment = inc, DecimalPlaces = dec, Width = 120 };
        n.Value = Math.Min(max, Math.Max(min, val));
        n.ValueChanged += (_, _) => { if (_loading) return; set(n.Value); Commit(); };
        return n;
    }

    CheckBox ToggleBox(bool val, Action<bool> set)
    {
        var c = new BCheck { Checked = val, AutoSize = true, ForeColor = TextC, Text = "" };
        c.CheckedChanged += (_, _) => { if (_loading) return; set(c.Checked); Commit(); };
        return c;
    }

    Button ColorBtn(bool isDown, Func<Color> get, Action<Color> set)
    {
        var b = new RoundButton { Width = 72, Height = 32, Swatch = get(), Tag = isDown };
        b.Click += (_, _) =>
        {
            using var d = new ColorDialog { Color = get(), FullOpen = true };
            if (d.ShowDialog(this) != DialogResult.OK) return;
            set(d.Color); Palette.Apply(_s); b.Swatch = d.Color; b.Invalidate(); Commit();
        };
        _colorButtons.Add(b);
        return b;
    }

    Button TextButton(string text, int w, Action click)
    {
        var b = new RoundButton { Text = Lang.T(text), Height = 34, Width = w + 10, Margin = new Padding(0, 6, 0, 0) };
        b.Click += (_, _) => click();
        return b;
    }

    (string[] names, string[] ids) AdapterChoices(string allLabel)
    {
        var names = new List<string> { allLabel }; var ids = new List<string> { "All" };
        foreach (var n in Sampler.Candidates()) { names.Add(n.Name); ids.Add(n.Id); }
        return (names.ToArray(), ids.ToArray());
    }

    // ---------- limits ----------

    Panel BuildLimits()
    {
        var page = NewPage();
        var flow = NewFlow(page);
        _meter = new LimitMeter { Width = 600, Margin = new Padding(0, 0, 0, 4) };
        page.Resize += (_, _) => { int w = CardWidth(page); if (_meter.Width != w) _meter.Width = w; };
        flow.Controls.Add(_meter); _meter.Margin = new Padding(0, 0, 0, 14);

        Section(flow, "Monthly limit");
        Row(flow, "Monthly limit (GB, 0 = off)", Num(0, 1000000, (decimal)_s.MonthlyLimitGB, 10, 1, v => _s.MonthlyLimitGB = (double)v));
        Row(flow, "Billing period starts on day", Num(1, 28, _s.BillingDay, 1, 0, v => _s.BillingDay = (int)v));
        var (names, ids) = AdapterChoices("All connections");
        int sel = Math.Max(0, Array.IndexOf(ids, _s.LimitAdapter));
        Row(flow, "Count only data from", Combo(names, names[sel], v => _s.LimitAdapter = ids[Array.IndexOf(names, v)], 260));
        var n1 = L("Pick your hotspot or mobile connection to count only its data. Everything else is still measured.", 8.5f, Muted);
        Add(flow, n1);

        Section(flow, "Daily limit");
        Row(flow, "Daily limit (GB, 0 = off)", Num(0, 100000, (decimal)_s.DailyLimitGB, 1, 1, v => _s.DailyLimitGB = (double)v));

        Section(flow, "When a limit is reached");
        Check(flow, "Show a notification", _s.AlertNotify, v => _s.AlertNotify = v);
        Check(flow, "Warn me early if I am on track to go over the monthly limit", _s.AlertForecast, v => _s.AlertForecast = v);
        Check(flow, "Disconnect the network (with a 30-second warning, needs admin mode)", _s.AlertDisconnect, v => _s.AlertDisconnect = v);
        Add(flow, TextButton("Reconnect network now", 190, () => NetCut.Restore(_s)));
        return page;
    }

    void UpdateLimits()
    {
        var f = _store.Forecast();
        double limit = _s.MonthlyLimitGB * GB;
        int left = (f.End.Date - DateTime.Now.Date).Days + 1;
        _meter.Used = f.Used; _meter.Limit = (long)limit; _meter.Projected = f.Projected;
        _meter.Period = Lang.F("Billing period {0} – {1}", $"{_store.PeriodStart():d MMM}", $"{f.End:d MMM}") + "   ·   " + (left == 1 ? Lang.T("1 day left") : Lang.F("{0} days left", left));
        if (limit > 0)
        {
            _meter.Bad = f.Projected > limit;
            _meter.Note = Lang.F("At this pace: about {0} by {1}", Fmt.Size(f.Projected), $"{f.End:d MMM}") + "  —  " + Lang.T(_meter.Bad ? "may exceed your limit" : "on track");
        }
        else { _meter.Bad = false; _meter.Note = Lang.T("Set a monthly limit below to see your forecast."); }
        _meter.Invalidate();
    }

    // ---------- settings ----------

    Panel BuildSettings()
    {
        var page = NewPage();
        var flow = NewFlow(page);

        Section(flow, "Appearance");
        string[] tv = { "Auto", "Light", "Dark" };
        var theme = new Segmented(new[] { "System default", "Light", "Dark" }, Math.Max(0, Array.IndexOf(tv, _s.ThemeMode))) { Margin = new Padding(0, 2, 0, 2) };
        theme.Changed += i => { _s.ThemeMode = tv[i]; _themePending = true; Commit(); };
        Row(flow, "Window theme", theme);
        Row(flow, "Font", FontCombo());
        var langCodes = Lang.Choices.Select(x => x.code).ToArray();
        var langNames = Lang.Choices.Select(x => x.code == "auto" ? Lang.T(x.name) : x.name).ToArray();
        var langBox = new RoundCombo { Width = 240, BackColor = Card, ForeColor = TextC };
        StyleCombo(langBox);
        langBox.Items.AddRange(langNames);
        langBox.SelectedIndex = Math.Max(0, Array.IndexOf(langCodes, _s.Language));
        langBox.SelectedIndexChanged += (_, _) => { if (_loading || langBox.SelectedIndex < 0) return; _s.Language = langCodes[langBox.SelectedIndex]; _themePending = true; Commit(); };
        Row(flow, "Language", langBox);
        Add(flow, L("Inter, Fira Sans, Manrope, Plus Jakarta Sans, DM Sans, Figtree, Poppins and Hind Siliguri are Google fonts built into BD Meter. Fonts installed on your PC are listed after them.", 8.5f, Muted, false, 620));

        Section(flow, "Taskbar");
        Check(flow, "Show speed on the taskbar", _s.ShowTaskbar, v => _s.ShowTaskbar = v);
        string[] pn = { "Next to the system tray", "Left end of the taskbar", "Middle of the taskbar" }, pv = { "Tray", "Left", "Center" };
        Row(flow, "Where to show it", Combo(pn, pn[Math.Max(0, Array.IndexOf(pv, _s.TaskbarPlacement))], v => _s.TaskbarPlacement = pv[Array.IndexOf(pn, v)], 240));
        Add(flow, L("Hold Ctrl and drag the speed on the taskbar to put it anywhere you like.", 8.5f, Muted));
        Add(flow, TextButton("Reset position", 130, () => { _s.OffsetX = 0; _s.OffsetY = 0; Commit(); }));
        float[] sizes = { 8f, 9f, 10.5f, 12f };
        int si = Array.FindIndex(sizes, z => Math.Abs(z - _s.FontSize) < 0.01f);
        RoundNumber fineSize = null!;
        var sizeSeg = new Segmented(new[] { "Small", "Medium", "Large", "Extra large" }, si < 0 ? 1 : si) { Margin = new Padding(0, 2, 0, 2) };
        sizeSeg.Changed += i => { _s.FontSize = sizes[i]; _loading = true; fineSize.Value = (decimal)sizes[i]; _loading = false; Commit(); };
        Row(flow, "Text size", sizeSeg);
        fineSize = Num(7, 13, (decimal)_s.FontSize, 0.5m, 1, v => _s.FontSize = (float)v);
        Row(flow, "Exact size (pt)", fineSize);
        Check(flow, "Bold numbers", _s.WidgetBold, v => _s.WidgetBold = v);
        _preview = new WidgetPreview { Margin = new Padding(0, 8, 0, 4), FontSize = _s.FontSize, Bold = _s.WidgetBold };
        Add(flow, _preview);
        Row(flow, "Text colour", Combo(new[] { "Auto", "Light", "Dark" }, _s.TextTheme, v => _s.TextTheme = v, 120));
        Row(flow, "Move left / right (px)", Num(-3000, 3000, _s.OffsetX, 2, 0, v => _s.OffsetX = (int)v));
        Row(flow, "Move up / down (px)", Num(-100, 100, _s.OffsetY, 1, 0, v => _s.OffsetY = (int)v));
        Row(flow, "Show graph behind the text", ToggleBox(_s.ShowGraph, v => _s.ShowGraph = v));
        Row(flow, "Graph strength (%)", Num(10, 100, _s.GraphStrength, 5, 0, v => _s.GraphStrength = (int)v));
        Row(flow, "Graph length (seconds)", Num(30, 120, _s.GraphSeconds, 10, 0, v => _s.GraphSeconds = (int)v));

        Section(flow, "Floating meter");
        Check(flow, "Show a floating speed meter (stays on top, also over full-screen apps)", _s.FloatOn, v => _s.FloatOn = v);
        Row(flow, "Opacity (%)", Num(30, 100, _s.FloatOpacity, 5, 0, v => _s.FloatOpacity = (int)v));
        Check(flow, "Click-through (mouse clicks go to the window behind it)", _s.FloatClickThrough, v => _s.FloatClickThrough = v);
        Add(flow, TextButton("Reset position", 130, () => { _s.FloatX = -1; _s.FloatY = -1; Commit(); }));

        Section(flow, "Live graph");
        Row(flow, "Style", Combo(new[] { "Area", "Bars" }, _s.GraphStyle, v => _s.GraphStyle = v, 120));
        Check(flow, "Show download and upload in separate graphs", _s.GraphSeparate, v => _s.GraphSeparate = v);

        Section(flow, "Colours");
        Row(flow, "Download colour", ColorBtn(true, () => Palette.Down, c => _s.DownColor = ColorTranslator.ToHtml(c)));
        Row(flow, "Upload colour", ColorBtn(false, () => Palette.Up, c => _s.UpColor = ColorTranslator.ToHtml(c)));
        Add(flow, L("Pick any colour you like. The default green and red come from the Bangladesh flag.", 8.5f, Muted));
        Add(flow, TextButton("Reset colours", 130, () =>
        {
            _s.DownColor = "#00A36C"; _s.UpColor = "#F42A41";
            Commit();
            foreach (var b in _colorButtons) { b.Swatch = b.Tag is bool down && down ? Palette.Down : Palette.Up; b.Invalidate(); }
        }));

        Section(flow, "Units");
        Row(flow, "Show speed as", Combo(new[] { "Bits per second (kbps, Mbps)", "Bytes per second (KB/s, MB/s)" },
            _s.UseBits ? "Bits per second (kbps, Mbps)" : "Bytes per second (KB/s, MB/s)", v => _s.UseBits = v.StartsWith("Bits"), 260));

        Section(flow, "Network");
        var (names, ids) = AdapterChoices("All connections");
        int selIdx = Math.Max(0, Array.IndexOf(ids, _s.Adapter));
        Row(flow, "Network to measure", Combo(names, names[selIdx], v => _s.Adapter = ids[Array.IndexOf(names, v)], 260));
        Check(flow, "Track traffic per app (needs admin mode)", _s.TrackApps, v => _s.TrackApps = v);

        Section(flow, "General");
        if (Packaging.IsPackaged)
        {
            Add(flow, L("Windows decides which apps start with it. Turn BD Meter on or off in Startup apps.", 9f, TextC));
            Add(flow, TextButton("Open Startup apps", 170, Packaging.OpenStartupSettings));
            var adminNote = L("Per-app details need administrator rights. Use the button at the top of the Apps page; Windows asks each time.", 8.5f, Muted);
            adminNote.Margin = new Padding(0, 6, 0, 0); Add(flow, adminNote);
            return page;
        }
        Check(flow, "Start BD Meter with Windows", _s.StartWithWindows, v => _s.StartWithWindows = v);
        if (UpdateCheck.Enabled)
        {
            Check(flow, "Tell me when a new version is available", _s.CheckUpdates, v => { _s.CheckUpdates = v; if (v) _ = UpdateCheck.CheckAsync(); });
            var ver = L(Lang.F("You have version {0}. Checking asks GitHub once a day; nothing else is sent.", UpdateCheck.CurrentText), 8.5f, Muted);
            ver.Margin = new Padding(22, 0, 0, 6); Add(flow, ver);
        }
        var adminCb = new BCheck
        {
            Text = Lang.T("Always start in admin mode, without prompts (needed for per-app details)"),
            Checked = AdminMode.Exists(), AutoSize = true, ForeColor = TextC, Margin = new Padding(0, 3, 0, 3)
        };
        adminCb.CheckedChanged += (_, _) =>
        {
            if (_loading) return;
            if (!_setAdminMode(adminCb.Checked))
            {
                _loading = true; adminCb.Checked = !adminCb.Checked; _loading = false;
            }
        };
        Add(flow, adminCb);
        var note = L("Windows asks for permission once. After that BD Meter starts as administrator by itself.", 8.5f, Muted);
        note.Margin = new Padding(22, 0, 0, 0); Add(flow, note);
        return page;
    }

    void Commit()
    {
        _s.Save();
        _onSettingsChanged();
        if (_themePending) { _themePending = false; _onThemeChanged(); return; }
        RefreshChips();
        if (_preview != null) { _preview.FontSize = _s.FontSize; _preview.Bold = _s.WidgetBold; _preview.Invalidate(); }
        UpdateView();
    }

    // ---------- live updates ----------

    public void SetLive(Dictionary<string, (double d, double u)> live) => _live = live;

    public void UpdateView()
    {
        if (!Visible || IsDisposed) return;
        _adminState.Text = Lang.T(AppTracker.IsAdmin ? "Admin mode: on" : "Admin mode: off");
        _updateLink.Visible = UpdateCheck.NewVersion != null;
        if (_updateLink.Visible) _updateLink.Text = Lang.F("Update available: version {0}. Click to download.", UpdateCheck.NewVersion!);
        switch (_page)
        {
            case 0: UpdateOverview(); break;
            case 1: UpdateApps(); break;
            case 2: UpdateConns(); break;
            case 3: if (_reportDirty || ++_repTick % 5 == 0) UpdateReports(); break;
            case 4: UpdateLimits(); break;
        }
    }

    void UpdateOverview()
    {
        var (dv, du) = Fmt.Rate(_sampler.Down, _s.UseBits);
        var (uv, uu) = Fmt.Rate(_sampler.Up, _s.UseBits);
        _downVal.ForeColor = DownC; _upVal.ForeColor = UpC;
        _downVal.Text = $"{dv} {du}";
        _upVal.Text = $"{uv} {uu}";
        _graph.Bits = _s.UseBits; _graph.Style = _s.GraphStyle; _graph.Separate = _s.GraphSeparate;
        _graph.Down = _sampler.DownHistory.ToList();
        _graph.Up = _sampler.UpHistory.ToList();
        _graph.Invalidate();
        var t = _store.Today(); var m = _store.Month(); var lan = _store.LanToday();
        _todayLbl.Text = $"↓ {Fmt.Size(t.Down)}\n↑ {Fmt.Size(t.Up)}";
        _monthLbl.Text = $"↓ {Fmt.Size(m.Down)}\n↑ {Fmt.Size(m.Up)}";
        _sessionLbl.Text = $"↓ {Fmt.Size(_sampler.SessionDown)}\n↑ {Fmt.Size(_sampler.SessionUp)}";
        _lanLbl.Text = AppTracker.IsAdmin ? $"↓ {Fmt.Size(lan.Down)}\n↑ {Fmt.Size(lan.Up)}" : Lang.T("Needs admin mode");
    }

    [System.Runtime.InteropServices.DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern int GetSystemMetricsForDpi(int index, uint dpi);
    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    struct RECT { public int Left, Top, Right, Bottom; }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x83 && m.WParam != IntPtr.Zero)   // WM_NCCALCSIZE: hide the system caption, keep the borders
        {
            var before = System.Runtime.InteropServices.Marshal.PtrToStructure<RECT>(m.LParam);
            base.WndProc(ref m);
            var after = System.Runtime.InteropServices.Marshal.PtrToStructure<RECT>(m.LParam);
            after.Top = before.Top;
            if (WindowState == FormWindowState.Maximized)
                after.Top += GetSystemMetricsForDpi(33, (uint)DeviceDpi) + GetSystemMetricsForDpi(92, (uint)DeviceDpi);   // SM_CYFRAME + SM_CXPADDEDBORDER
            System.Runtime.InteropServices.Marshal.StructureToPtr(after, m.LParam, false);
            m.Result = IntPtr.Zero;
            return;
        }
        base.WndProc(ref m);
        if (m.Msg == 0x84 && (int)m.Result == 1 && WindowState == FormWindowState.Normal)   // top edge resizes
        {
            var p = PointToClient(new Point(unchecked((short)(long)m.LParam), unchecked((short)((long)m.LParam >> 16))));
            int edge = (int)(6 * DeviceDpi / 96f);
            if (p.Y < edge) m.Result = (IntPtr)(p.X < edge * 2 ? 13 : p.X > ClientSize.Width - edge * 2 ? 14 : 12);
        }
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        SetWindowPos(Handle, IntPtr.Zero, 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0004 | 0x0020);   // apply the new frame
        int on = Theme.Dark ? 1 : 0;
        DwmSetWindowAttribute(Handle, 20, ref on, sizeof(int));
        int mica = 1;   // no system backdrop: BD Meter paints its own glass
        DwmSetWindowAttribute(Handle, 38, ref mica, sizeof(int));
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (!ForceClose && e.CloseReason == CloseReason.UserClosing) { e.Cancel = true; Hide(); return; }
        base.OnFormClosing(e);
    }

    public static void SetStartup(bool on)
    {
        if (Packaging.IsPackaged) return;   // the package's startup task does this
        try
        {
            using var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", true);
            if (k == null) return;
            k.DeleteValue("DHKMeter", false);   // entry from the old name
            if (on) k.SetValue("BDMeter", $"\"{Application.ExecutablePath}\" --minimized");
            else k.DeleteValue("BDMeter", false);
        }
        catch { }
    }
}

/// <summary>Card showing the data used this billing period against the limit, with a forecast marker.</summary>
internal sealed class LimitMeter : Control
{
    public long Used, Limit, Projected;
    public string Period = "", Note = "";
    public bool Bad;

    public LimitMeter()
    {
        DoubleBuffered = true; Height = 128; SetStyle(ControlStyles.SupportsTransparentBackColor, true); BackColor = Color.Transparent;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
        Theme.PaintGlass(g, this, e.ClipRectangle);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        float k = DeviceDpi / 96f;
        float x0 = 18 * k, x1 = Width - 18 * k;
        using var mutedB = new SolidBrush(Theme.Muted);
        using var textB = new SolidBrush(Theme.Text);
        using var small = Theme.Font(8.5f);
        using var big = Theme.Font(15f, true);
        g.DrawString(Period, small, mutedB, x0, 12 * k);
        string main = Limit > 0 ? Lang.F("{0} of {1}", Fmt.Size(Used), Fmt.Size(Limit)) + $"   ({Math.Min(999, 100.0 * Used / Limit):0}%)" : Lang.F("{0} used", Fmt.Size(Used));
        g.DrawString(main, big, textB, x0, 30 * k);
        float by = 70 * k, bh = 10 * k;
        using (var tb = new SolidBrush(Theme.Dark ? Color.FromArgb(50, 255, 255, 255) : Color.FromArgb(200, 214, 224, 236)))
        using (var tp = Theme.RoundPath(new RectangleF(x0, by, x1 - x0, bh), bh / 2)) g.FillPath(tb, tp);
        if (Limit > 0)
        {
            double fr = Math.Min(1, (double)Used / Limit);
            var fillR = new RectangleF(x0, by, Math.Max(bh, (float)((x1 - x0) * fr)), bh);
            using var fb = new LinearGradientBrush(new RectangleF(x0, by, x1 - x0, bh), Palette.Down, fr >= 0.9 ? Palette.Up : Color.FromArgb(52, 211, 153), 0f);
            using (var fp = Theme.RoundPath(fillR, bh / 2)) g.FillPath(fb, fp);
            double pf = Math.Min(1, (double)Projected / Limit);
            float mx = x0 + (float)((x1 - x0) * pf);
            using var mp = new Pen(Theme.Text, Math.Max(2, 2 * k));
            g.DrawLine(mp, mx, by - 4 * k, mx, by + bh + 4 * k);
        }
        using var nb = new SolidBrush(Bad ? Palette.Up : Theme.Muted);
        g.DrawString(Note, small, nb, x0, 92 * k);
    }
}
