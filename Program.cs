using System.Diagnostics;
using System.Drawing.Drawing2D;

namespace BDMeter;

static partial class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        if (args.Length > 1 && args[0] == "--makeicon") { ApplicationConfiguration.Initialize(); IconFactory.WriteIco(args[1]); return; }
        if (args.Length > 0 && args[0] == "--uninstall-cleanup") { MeterWindow.SetStartup(false); if (AdminMode.Exists()) AdminMode.Disable(); return; }
        if (args.Length > 1 && args[0] == "--makeassets") { IconFactory.WriteAssets(args[1]); return; }
        if (args.Length > 2 && args[0] == "--realtest") { RealTest.Run(args[1], args[2]); return; }
        if (args.Length > 0 && args[0] == "--updatetest") { UpdateCheck.CheckAsync().GetAwaiter().GetResult(); File.WriteAllText(args.Length > 1 ? args[1] : "update.txt", UpdateCheck.Describe()); return; }
        if (args.Length > 1 && args[0] == "--storeshots") { SelfTest.StoreShots(args[1]); return; }
        if (args.Length > 1 && args[0] == "--langshots") { SelfTest.LangShots(args[1]); return; }
        if (args.Length > 1 && args[0] == "--fonttest") { SelfTest.OnScreen = args.Contains("--onscreen"); SelfTest.FontTest(args[1]); return; }
        if (args.Length > 1 && args[0] == "--themetest") { SelfTest.ThemeTest(args[1]); return; }
        if (args.Length > 1 && args[0] == "--selftest") { SelfTest.Run(args[1]); return; }
        bool elevatedRestart = args.Contains("--elevated");
        // the old DHK Meter must not run next to BD Meter: two meters on one taskbar
        if (OldAppRunning())
            {
                MessageBox.Show("The old DHK Meter is still running.\n\nRight-click its icon in the tray, choose Exit, then start BD Meter again.",
                                "BD Meter", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
        Settings.MigrateFromOldName();
        using var mutex = new Mutex(true, @"Local\BDMeter.SingleInstance", out bool created);
        if (!created && elevatedRestart)
        {
            // the normal-rights instance is shutting down; wait for it
            for (int i = 0; i < 20 && !created; i++) { Thread.Sleep(250); created = mutex.WaitOne(0); }
        }
        if (!created) return;
        ApplicationConfiguration.Initialize();
        // a mistake in one screen must never take the whole meter down: log it and keep running
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (_, e) => LogError(e.Exception);
        AppDomain.CurrentDomain.UnhandledException += (_, e) => LogError(e.ExceptionObject as Exception);
        Application.Run(new MeterContext(args.Contains("--minimized") || Packaging.StartedAtSignIn()));
    }

    static bool OldAppRunning()
    {
        try
        {
            using var m = new Mutex(false, @"Local\DHKMeter.SingleInstance", out bool createdNew);
            if (createdNew) return false;
            if (m.WaitOne(0)) { m.ReleaseMutex(); return false; }
            return true;
        }
        catch (AbandonedMutexException) { return false; }
        catch { return false; }
    }
}

static partial class Program
{
    internal static void LogError(Exception? ex)
    {
        try { File.AppendAllText(Path.Combine(Settings.Dir, "error.log"), $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {ex}\r\n\r\n"); } catch { }
    }
}

public static class IconFactory
{
    /// <summary>The BD Meter logo: a gauge arc going from blue to amber with a white needle.</summary>
    public static Bitmap Draw(int size)
    {
        var bmp = new Bitmap(size, size);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Color.Transparent);
        float k = size / 96f;
        using (var path = new GraphicsPath())
        {
            float r = 22 * k, d = r * 2, w = size - 1;
            path.AddArc(0, 0, d, d, 180, 90); path.AddArc(w - d, 0, d, d, 270, 90);
            path.AddArc(w - d, w - d, d, d, 0, 90); path.AddArc(0, w - d, d, d, 90, 90);
            path.CloseFigure();
            using var bg = new LinearGradientBrush(new PointF(0, 0), new PointF(size, size), Color.FromArgb(0, 135, 95), Color.FromArgb(0, 74, 54));
            g.FillPath(bg, path);
        }
        using (var lg = new LinearGradientBrush(new PointF(18 * k, 20 * k), new PointF(78 * k, 74 * k), Color.FromArgb(167, 243, 208), Color.FromArgb(244, 42, 65)))
        using (var pen = new Pen(lg, 9 * k) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            g.DrawArc(pen, 18 * k, 25 * k, 60 * k, 60 * k, 150, 240);
        using (var np = new Pen(Color.White, 6 * k) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            g.DrawLine(np, 48 * k, 56 * k, 62 * k, 36 * k);
        using (var sun = new SolidBrush(Color.FromArgb(244, 42, 65))) g.FillEllipse(sun, 41 * k, 49 * k, 14 * k, 14 * k);
        using (var ring = new Pen(Color.White, Math.Max(1, 2 * k))) g.DrawEllipse(ring, 41 * k, 49 * k, 14 * k, 14 * k);
        return bmp;
    }

    public static Icon Make()
    {
        using var bmp = Draw(32);
        return Icon.FromHandle(bmp.GetHicon());
    }

    /// <summary>Writes a multi-size .ico (PNG entries) for the exe icon.</summary>
    /// <summary>Store and Start-menu pictures for the MSIX package, at every scale Windows asks for.</summary>
    public static void WriteAssets(string dir)
    {
        Directory.CreateDirectory(dir);
        void Save(string name, int w, int h, float logo)
        {
            using var bmp = new Bitmap(w, h);
            using (var g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.Transparent);
                int s = (int)Math.Round(Math.Min(w, h) * logo);
                using var l = Draw(s);
                g.DrawImage(l, (w - s) / 2, (h - s) / 2, s, s);
            }
            bmp.Save(Path.Combine(dir, name), System.Drawing.Imaging.ImageFormat.Png);
        }
        foreach (var (q, f) in new[] { ("100", 1f), ("125", 1.25f), ("150", 1.5f), ("200", 2f), ("400", 4f) })
        {
            Save($"Square150x150Logo.scale-{q}.png", (int)(150 * f), (int)(150 * f), 0.66f);
            Save($"Square44x44Logo.scale-{q}.png", (int)(44 * f), (int)(44 * f), 1f);
            Save($"Wide310x150Logo.scale-{q}.png", (int)(310 * f), (int)(150 * f), 0.66f);
            Save($"StoreLogo.scale-{q}.png", (int)(50 * f), (int)(50 * f), 1f);
        }
        foreach (var t in new[] { 16, 20, 24, 30, 32, 36, 40, 48, 60, 64, 72, 80, 96, 256 })
        {
            Save($"Square44x44Logo.targetsize-{t}.png", t, t, 1f);
            Save($"Square44x44Logo.targetsize-{t}_altform-unplated.png", t, t, 1f);
            Save($"Square44x44Logo.targetsize-{t}_altform-lightunplated.png", t, t, 1f);
        }
    }

    public static void WriteIco(string path)
    {
        int[] sizes = { 16, 24, 32, 48, 64, 128, 256 };
        var pngs = sizes.Select(sz => { using var b = Draw(sz); using var ms = new MemoryStream(); b.Save(ms, System.Drawing.Imaging.ImageFormat.Png); return ms.ToArray(); }).ToList();
        using var f = new BinaryWriter(File.Create(path));
        f.Write((short)0); f.Write((short)1); f.Write((short)sizes.Length);
        int offset = 6 + 16 * sizes.Length;
        for (int i = 0; i < sizes.Length; i++)
        {
            f.Write((byte)(sizes[i] == 256 ? 0 : sizes[i])); f.Write((byte)(sizes[i] == 256 ? 0 : sizes[i]));
            f.Write((byte)0); f.Write((byte)0); f.Write((short)1); f.Write((short)32);
            f.Write(pngs[i].Length); f.Write(offset); offset += pngs[i].Length;
        }
        foreach (var p in pngs) f.Write(p);
    }
}

public sealed class MeterContext : ApplicationContext
{
    readonly Settings _s = Settings.Load();
    readonly UsageStore _store = UsageStore.Load();
    readonly Sampler _sampler;
    readonly AppTracker _tracker = new();
    readonly TaskbarWidget _widget;
    readonly PopupForm _popup;
    readonly System.Windows.Forms.Timer _hoverTimer = new() { Interval = 350 };
    MeterWindow _main;
    readonly FloatingMeter _float;
    readonly FlyoutForm _fly;
    // A hidden window made on the UI thread. Work from other threads (system theme change) and delayed work
    // (window rebuild) is always sent through it, so windows are only ever made on the UI thread.
    readonly Control _uiInvoker = new();
    bool _rebuildQueued;
    bool _cutPending;
    string _forecastKey = "";
    readonly NotifyIcon _tray;
    int _ticks;
    Dictionary<string, (double d, double u)> _live = new();
    string _dailyAlertDay = "", _monthlyAlertKey = "";

    public MeterContext(bool minimized)
    {
        _uiInvoker.CreateControl();
        _ = _uiInvoker.Handle;
        if (_s.ColorVersion < 1)
        {
            if (_s.DownColor is "#0EA5E9" && _s.UpColor is "#F58A1F") { _s.DownColor = "#00A36C"; _s.UpColor = "#F42A41"; }
            if (!_s.StartWithWindows) _s.StartWithWindows = true;   // on by default from this version
            _s.ColorVersion = 1; _s.Save();
        }
        if (_s.FontVersion < 2) { if (_s.FontName is "Hind Siliguri" or "Poppins" or "") _s.FontName = "Inter"; _s.FontVersion = 2; _s.Save(); }
        Lang.Set(_s.Language);
        Theme.SetFont(_s.FontName);
        Theme.Apply(_s.ThemeMode);
        Palette.Apply(_s);
        _store.BillingDay = _s.BillingDay; _store.MeteredOn = _s.LimitAdapter != "All";
        _sampler = new Sampler(_s);
        _float = new FloatingMeter(_s);
        _fly = new FlyoutForm(_s, _store, _tracker.PathOf, p => ShowMain(p));
        _widget = new TaskbarWidget(_s);
        _popup = new PopupForm(_s, _store, _tracker.PathOf);
        _main = BuildMain();

        var menu = _menu;
        FillMenu();
        _widget.ContextMenuStrip = menu;
        _float.ContextMenuStrip = menu;
        _float.DoubleClick += (_, _) => ShowMain();

        _tray = new NotifyIcon { Icon = IconFactory.Make(), Text = "BD Meter", Visible = true, ContextMenuStrip = menu };
        _tray.DoubleClick += (_, _) => ShowMain();
        _tray.BalloonTipClicked += (_, _) => { if (UpdateCheck.NewVersion != null && _updateBalloon) UpdateCheck.OpenDownloadPage(); _updateBalloon = false; };
        _widget.DoubleClick += (_, _) => ShowMain();
        _hoverTimer.Tick += (_, _) =>
        {
            _hoverTimer.Stop();
            if (_widget.Visible) _popup.ShowAbove(_widget.LastRect, _widget.TaskbarTop);
        };
        _widget.Click += (_, e) =>
        {
            if (e is MouseEventArgs { Button: not MouseButtons.Left } || _widget.JustDragged) return;
            _hoverTimer.Stop(); _popup.HideAnimated();
            if (_fly.JustClosed) return;
            _fly.SetData(_sampler.Down, _sampler.Up, _sampler.DownHistory, _sampler.UpHistory, _live);
            _fly.Toggle(_widget.LastRect, _widget.TaskbarTop);
        };
        _widget.MouseEnter += (_, _) => { if (_fly.Visible) return; _popup.SetLive(_live); _hoverTimer.Start(); };
        _widget.MouseLeave += (_, _) => { _hoverTimer.Stop(); _popup.HideAnimated(); };

        _adminTask = AdminMode.Exists();
        MeterWindow.SetStartup(_s.StartWithWindows && !_adminTask);
        _sampler.Tick += OnTick;
        _sampler.Start();
        if (_s.TrackApps) _tracker.Start();
        if (!minimized) ShowMain();
        _widget.SetRates(0, 0);
        _float.ApplySettings();
        Microsoft.Win32.SystemEvents.UserPreferenceChanged += (_, e) =>
        {
            if (e.Category == Microsoft.Win32.UserPreferenceCategory.General && _s.ThemeMode == "Auto" && Theme.SystemLight() == Theme.Dark)
                QueueRebuild();
        };
        Application.ApplicationExit += (_, _) => { _store.Save(); _tracker.Dispose(); _tray.Visible = false; };
    }

    readonly ContextMenuStrip _menu = new();
    bool _updateBalloon;
    void FillMenu()
    {
        _menu.Items.Clear();
        _menu.Items.Add(Lang.T("Open BD Meter"), null, (_, _) => ShowMain());
        _menu.Items.Add(Lang.T("Show speed on the taskbar"), null, (_, _) => { _s.ShowTaskbar = !_s.ShowTaskbar; _s.Save(); _widget.Refresh(); });
        _menu.Items.Add(Lang.T("Show floating meter"), null, (_, _) => { _s.FloatOn = !_s.FloatOn; _s.Save(); _float.ApplySettings(); });
        _menu.Items.Add(Lang.T("Reconnect network"), null, (_, _) => NetCut.Restore(_s));
        _menu.Items.Add(new ToolStripSeparator());
        _menu.Items.Add(Lang.T("Exit"), null, (_, _) => Exit());
    }

    MeterWindow BuildMain() => new(_sampler, _store, _s, _tracker, ApplySettings, RestartAsAdmin, SetAdminMode, QueueRebuild);

    /// <summary>Rebuilds the window a moment later on the UI thread, once the click that asked for it has finished (several requests become one).</summary>
    void QueueRebuild()
    {
        if (_uiInvoker.InvokeRequired) { try { _uiInvoker.BeginInvoke(QueueRebuild); } catch { } return; }
        if (_rebuildQueued) return;
        _rebuildQueued = true;
        var t = new System.Windows.Forms.Timer { Interval = 60 };
        t.Tick += (_, _) =>
        {
            // wait while a drop-down list is still open or the mouse is still held down
            if (Control.MouseButtons != MouseButtons.None || AnyDropDownOpen(_main)) return;
            t.Stop(); t.Dispose(); _rebuildQueued = false;
            try { RebuildMain(); } catch (Exception ex) { Program.LogError(ex); }
        };
        t.Start();
    }

    static bool AnyDropDownOpen(Control c)
    {
        foreach (Control k in c.Controls)
            if ((k is ComboBox cb && cb.IsHandleCreated && cb.DroppedDown) || AnyDropDownOpen(k)) return true;
        return false;
    }

    void RebuildMain()
    {
        var old = _main;
        bool max = old.WindowState == FormWindowState.Maximized;
        var bounds = max || old.WindowState == FormWindowState.Minimized ? old.RestoreBounds : old.Bounds;
        int page = old.CurrentPage; bool vis = old.Visible;
        Lang.Set(_s.Language);
        FillMenu();
        Theme.SetFont(_s.FontName);
        Theme.Apply(_s.ThemeMode);
        _main = BuildMain();
        _main.StartPosition = FormStartPosition.Manual; _main.Bounds = bounds;
        if (max) _main.WindowState = FormWindowState.Maximized;
        if (vis) { _main.Show(); _main.ShowPage(page); _main.Activate(); }
        old.ForceClose = true; old.Close(); old.Dispose();
    }

    void ShowMain(int page = -1)
    {
        _main.Show();
        if (_main.WindowState == FormWindowState.Minimized) _main.WindowState = FormWindowState.Normal;
        _main.Activate();
        if (page >= 0) _main.ShowPage(page);
        _main.UpdateView();
    }

    bool _adminTask;

    void ApplySettings()
    {
        Palette.Apply(_s);
        Theme.SetFont(_s.FontName);
        _store.BillingDay = _s.BillingDay; _store.MeteredOn = _s.LimitAdapter != "All";
        _float.ApplySettings();
        MeterWindow.SetStartup(_s.StartWithWindows && !_adminTask);
        if (_s.TrackApps) _tracker.Start();
        _widget.SetRates(_sampler.Down, _sampler.Up);
    }

    void OnTick(long dDown, long dUp)
    {
        _store.Add(dDown, dUp);
        if (_s.LimitAdapter != "All") _store.AddMetered(_sampler.MeteredDown, _sampler.MeteredUp);
        var lan = _tracker.TakeLan();
        _store.AddLan(lan.d, lan.u);

        var snap = _tracker.Snapshot();
        var live = new Dictionary<string, (double d, double u)>(StringComparer.OrdinalIgnoreCase);
        foreach (var (name, v) in snap)
        {
            _store.AddApp(name, v.d, v.u);
            live[name] = (v.d, v.u);
        }
        _live = live;
        _main.SetLive(live);
        if (_popup.Visible) _popup.SetLive(live);
        if (_fly.Visible) _fly.SetData(_sampler.Down, _sampler.Up, _sampler.DownHistory, _sampler.UpHistory, live);

        _tray.Text = Trim($"BD Meter\n↓ {Fmt.RateText(_sampler.Down, _s.UseBits)}  ↑ {Fmt.RateText(_sampler.Up, _s.UseBits)}");
        _widget.SetRates(_sampler.Down, _sampler.Up, _sampler.DownHistory, _sampler.UpHistory);
        _float.SetRates(_sampler.Down, _sampler.Up);
        _main.UpdateView();

        if (++_ticks % 60 == 0) _store.Save();
        // update news: look 20 seconds after start, then once a day
        if (UpdateCheck.Enabled && _s.CheckUpdates && (_ticks == 20 || _ticks % 86400 == 0)) _ = UpdateCheck.CheckAsync();
        if (UpdateCheck.NeedsNotice && UpdateCheck.NewVersion != null)
        {
            UpdateCheck.NeedsNotice = false; _updateBalloon = true;
            _tray.ShowBalloonTip(8000, "BD Meter", Lang.F("Update available: version {0}. Click to download.", UpdateCheck.NewVersion), ToolTipIcon.Info);
        }
        CheckLimits();
    }

    static string Trim(string s) => s.Length > 63 ? s[..63] : s;

    void CheckLimits()
    {
        const double GB = 1024.0 * 1024 * 1024;
        var today = UsageStore.Key(DateTime.Now);
        if (_s.DailyLimitGB > 0 && _dailyAlertDay != today && _store.Today().Total >= _s.DailyLimitGB * GB)
        {
            _dailyAlertDay = today;
            LimitHit(Lang.F("You have used your daily limit of {0} GB.", $"{_s.DailyLimitGB:0.#}"));
        }
        if (_s.MonthlyLimitGB <= 0) return;
        string pk = UsageStore.Key(_store.PeriodStart());
        double limit = _s.MonthlyLimitGB * GB;
        long used = _store.Month().Total;
        if (_monthlyAlertKey != pk && used >= limit)
        {
            _monthlyAlertKey = pk;
            LimitHit(Lang.F("You have used your limit of {0} GB for this period.", $"{_s.MonthlyLimitGB:0.#}"));
        }
        else if (_s.AlertForecast && _forecastKey != pk && used < limit && DateTime.Now.Minute % 5 == 0)
        {
            var f = _store.Forecast();
            if (f.ElapsedDays >= 3 && f.Projected > limit)
            {
                _forecastKey = pk;
                if (_s.AlertNotify)
                    _tray.ShowBalloonTip(6000, "BD Meter", Lang.F("At this pace you will use about {0} by {1}, over your {2} GB limit.", Fmt.Size(f.Projected), $"{f.End:d MMM}", $"{_s.MonthlyLimitGB:0.#}"), ToolTipIcon.Warning);
            }
        }
    }

    void LimitHit(string message)
    {
        if (_s.AlertNotify) _tray.ShowBalloonTip(6000, "BD Meter", message, ToolTipIcon.Warning);
        if (_s.AlertDisconnect && !_cutPending)
        {
            if (!AppTracker.IsAdmin) { _tray.ShowBalloonTip(6000, "BD Meter", Lang.T("Cannot disconnect: turn on admin mode first."), ToolTipIcon.Error); return; }
            _cutPending = true;
            new CountdownForm(message, 30, () => { NetCut.Cut(_s); _cutPending = false; }, () => _cutPending = false).Show();
        }
    }

    bool SetAdminMode(bool on)
    {
        if (on)
        {
            if (!AdminMode.Enable()) return false;
            _adminTask = true;
            MeterWindow.SetStartup(false); // the scheduled task starts the app now
            if (!AppTracker.IsAdmin) { _store.Save(); if (AdminMode.RunNow()) Exit(); }
            return true;
        }
        if (!AdminMode.Disable()) return false;
        _adminTask = false;
        MeterWindow.SetStartup(_s.StartWithWindows);
        return true;
    }

    void RestartAsAdmin()
    {
        if (AppTracker.IsAdmin) return;
        if (Packaging.IsPackaged) { _store.Save(); if (Packaging.RestartElevated()) Exit(); return; }
        if (!_adminTask && !SetAdminMode(true)) return;  // asks for permission once, restarts as admin
        if (_adminTask) { _store.Save(); if (AdminMode.RunNow()) Exit(); }
    }

    void Exit()
    {
        _tray.Visible = false;
        _popup.Close();
        _float.Close();
        _fly.Close();
        _widget.Close();
        Application.Exit();
    }
}
