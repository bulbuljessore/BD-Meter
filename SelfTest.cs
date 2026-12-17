using System.Drawing.Imaging;

namespace BDMeter;

/// <summary>Offscreen rendering of every screen with fake data, used to check the design without touching the real desktop.</summary>
static class SelfTest
{
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool PrintWindow(IntPtr hwnd, IntPtr hdc, uint flags);

    /// <summary>Captures the window the way Windows itself draws it (real paint path, not DrawToBitmap).</summary>
    static Bitmap Capture(Form f)
    {
        var bmp = new Bitmap(f.Width, f.Height);
        using var g = Graphics.FromImage(bmp);
        var hdc = g.GetHdc();
        try { PrintWindow(f.Handle, hdc, 2); } finally { g.ReleaseHdc(hdc); }
        return bmp;
    }

    /// <summary>Switches the theme several times like the Settings page does, timing each rebuild.</summary>
    public static void ThemeTest(string outDir)
    {
        Directory.CreateDirectory(outDir);
        ApplicationConfiguration.Initialize();
        var log = new System.Text.StringBuilder();
        var s = new Settings { ShowTaskbar = false };
        var store = new UsageStore(); var sampler = new Sampler(s); var tracker = new AppTracker();
        MeterWindow Make() => new(sampler, store, s, tracker, () => { }, () => { }, _ => true, () => { })
        { StartPosition = FormStartPosition.Manual, Location = new Point(-20000, -20000), ShowInTaskbar = false };
        var w = Make(); w.Show(); w.ShowPage(5); Application.DoEvents();
        foreach (var mode in new[] { "Light", "Dark", "Auto", "Dark", "Light", "Dark", "Light", "Dark" })
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            try
            {
                s.ThemeMode = mode;
                Theme.SetFont(s.FontName); Theme.Apply(mode);
                var old = w; w = Make(); w.Size = old.Size; w.Show(); w.ShowPage(5); Application.DoEvents();
                old.ForceClose = true; old.Close(); old.Dispose(); Application.DoEvents();
                using var bmp = Capture(w);
                log.AppendLine($"{mode}: {sw.ElapsedMilliseconds} ms, GDI {GetGuiResources(System.Diagnostics.Process.GetCurrentProcess().Handle, 0)}, USER {GetGuiResources(System.Diagnostics.Process.GetCurrentProcess().Handle, 1)}");
            }
            catch (Exception ex) { log.AppendLine($"{mode}: FAILED {ex}"); break; }
        }
        // scrolling cost on the settings page
        var page = w.Controls.OfType<Panel>().First(p => p.Visible && p.AutoScroll);
        var t = System.Diagnostics.Stopwatch.StartNew();
        for (int i = 0; i < 20; i++) { page.AutoScrollPosition = new Point(0, i * 30); page.Refresh(); }
        log.AppendLine($"20 scroll steps: {t.ElapsedMilliseconds} ms");
        File.WriteAllText(Path.Combine(outDir, "themetest.txt"), log.ToString());
    }

    /// <summary>Does what the user did: big window, Settings, open the font list, pick another font. Logs each step as it goes.</summary>
    public static bool OnScreen;
    public static void FontTest(string outDir)
    {
        Directory.CreateDirectory(outDir);
        var logPath = Path.Combine(outDir, "fonttest.txt");
        File.WriteAllText(logPath, "");
        var sw = System.Diagnostics.Stopwatch.StartNew();
        void Log(string m) => File.AppendAllText(logPath, $"{sw.ElapsedMilliseconds,6} ms  {m}\r\n");
        ApplicationConfiguration.Initialize();
        var s = new Settings { ShowTaskbar = false, ThemeMode = "Dark" };
        Theme.SetFont("Inter"); Theme.Apply("Dark");
        var store = new UsageStore(); var sampler = new Sampler(s); var tracker = new AppTracker();
        MeterWindow? w = null;
        MeterWindow Make() => new(sampler, store, s, tracker, () => Theme.SetFont(s.FontName), () => { }, _ => true, () => Rebuild())
        { StartPosition = FormStartPosition.Manual, Location = OnScreen ? Point.Empty : new Point(-20000, -20000), ShowInTaskbar = false };
        void Rebuild()
        {
            Log("rebuild: start");
            var old = w!;
            Theme.SetFont(s.FontName); Theme.Apply(s.ThemeMode);
            Log("rebuild: theme set");
            w = Make(); Log("rebuild: new window built");
            w.Size = old.Size; if (OnScreen) w.WindowState = FormWindowState.Maximized; w.Show(); w.ShowPage(5); Log("rebuild: shown");
            old.ForceClose = true; old.Close(); old.Dispose(); Log("rebuild: old closed");
        }
        w = Make(); w.Size = new Size(1936, 1056); if (OnScreen) w.WindowState = FormWindowState.Maximized; w.Show(); w.ShowPage(5); Application.DoEvents();
        Log("window shown on Settings");
        long worst = 0; var last = System.Diagnostics.Stopwatch.StartNew();
        var beat = new System.Windows.Forms.Timer { Interval = 10 };
        beat.Tick += (_, _) => { worst = Math.Max(worst, last.ElapsedMilliseconds); last.Restart(); };
        beat.Start();
        var combo = AllControls(w).OfType<ComboBox>().First(c => c.Items.Contains("Manrope"));
        Log($"font list has {combo.Items.Count} fonts");
        combo.DroppedDown = true; Application.DoEvents(); Log("dropdown opened");
        for (int i = 0; i < Math.Min(combo.Items.Count, 400); i += 7) { combo.SelectedIndex = combo.SelectedIndex; }
        combo.DroppedDown = false; Application.DoEvents(); Log("dropdown closed");
        foreach (var name in new[] { "Manrope", "Fira Sans", "Poppins", "Inter" })
        {
            combo = AllControls(w).OfType<ComboBox>().First(c => c.Items.Contains("Manrope"));
            Log("pick " + name);
            combo.SelectedItem = name;
            for (int i = 0; i < 20; i++) { Application.DoEvents(); Thread.Sleep(10); }
            using var bmp = Capture(w);
            bmp.Save(Path.Combine(outDir, "font_" + name.Replace(" ", "") + ".png"), ImageFormat.Png);
            Log("painted with " + Theme.Family);
        }
        // wheel scrolling on Settings and Limits, in both themes: the animation must always finish
        foreach (var mode in Environment.GetCommandLineArgs().Contains("--profile") ? new[] { "Dark" } : new[] { "Dark", "Light", "Auto" })
        {
            s.ThemeMode = mode; Rebuild();
            foreach (var pg in new[] { 5, 4 })
            {
                w!.ShowPage(pg);
                for (int k = 0; k < 4; k++) Application.DoEvents();
                var page = AllControls(w).OfType<WashPanel>().First(p => p.Visible && p.AutoScroll);
                var t = System.Diagnostics.Stopwatch.StartNew();
                foreach (var dir in new[] { -1, -1, -1, -1, -1, -1, -1, -1, 1, 1, 1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1 })
                {
                    var me = new HandledMouseEventArgs(MouseButtons.None, 0, 10, 10, 120 * dir);
                    typeof(Control).GetMethod("OnMouseWheel", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.Invoke(page, new object[] { me });
                    for (int k = 0; k < 3; k++) { Application.DoEvents(); Thread.Sleep(5); }
                }
                var wait = System.Diagnostics.Stopwatch.StartNew();
                while (page.Animating && wait.ElapsedMilliseconds < 3000) { Application.DoEvents(); Thread.Sleep(5); }
                Log($"{mode} page {pg}: 34 wheel notches in {t.ElapsedMilliseconds} ms, still animating = {page.Animating}, position {-page.AutoScrollPosition.Y}");
                if (pg == 5) { using var b2 = Capture(w); b2.Save(Path.Combine(outDir, "scroll_" + mode + ".png"), ImageFormat.Png); }
            }
        }
        // switch theme while maximized-size, many times in a row
        foreach (var mode in new[] { "Light", "Dark", "Auto", "Light", "Dark", "Auto", "Dark", "Light" }) { s.ThemeMode = mode; Rebuild(); for (int k = 0; k < 5; k++) Application.DoEvents(); }
        Log("8 theme switches finished");
        foreach (var pg in new[] { 0, 3, 5 })
        {
            w!.ShowPage(pg); Application.DoEvents();
            var t = System.Diagnostics.Stopwatch.StartNew();
            for (int i = 0; i < 5; i++) w.Refresh();
            Log($"full repaint page {pg}: {t.ElapsedMilliseconds / 5} ms each");
        }
        if (Environment.GetCommandLineArgs().Contains("--profile"))
        {
            w!.ShowPage(5); Application.DoEvents();
            var page5 = AllControls(w).OfType<WashPanel>().First(p => p.Visible && p.AutoScroll);
            var times = new List<(long, string)>();
            foreach (var c in AllControls(page5).Where(c => c.Visible).ToList())
            {
                var t = System.Diagnostics.Stopwatch.StartNew();
                for (int i = 0; i < 3; i++) { c.Invalidate(); c.Update(); }
                times.Add((t.ElapsedTicks / 3, $"{c.GetType().Name} '{(c.Text.Length > 30 ? c.Text[..30] : c.Text)}' {c.Width}x{c.Height}"));
            }
            foreach (var (tk, name) in times.OrderByDescending(x => x.Item1).Take(15)) Log($"  {tk * 1000.0 / System.Diagnostics.Stopwatch.Frequency:0.00} ms  {name}");
            Log($"  controls on settings: {times.Count}, total {times.Sum(x => x.Item1) * 1000.0 / System.Diagnostics.Stopwatch.Frequency:0} ms");
        }
        // wheel over a drop-down or number box must scroll the page, never change the setting
        {
            s.ThemeMode = "Dark"; Rebuild(); for (int k = 0; k < 5; k++) Application.DoEvents();
            var page = AllControls(w!).OfType<WashPanel>().First(p => p.Visible && p.AutoScroll);
            var combo2 = AllControls(w!).OfType<RoundCombo>().First(c => c.Visible && c.Items.Contains("Next to the system tray"));
            var num = AllControls(w!).OfType<RoundNumber>().First(n => n.Visible);
            object before = combo2.SelectedItem!; decimal nb = num.Value; int pos0 = -page.AutoScrollPosition.Y;
            const int WM_MOUSEWHEEL = 0x020A;
            SendMessage(combo2.Handle, WM_MOUSEWHEEL, (IntPtr)(-120 << 16), IntPtr.Zero);
            typeof(Control).GetMethod("OnMouseWheel", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!
                .Invoke(num, new object[] { new HandledMouseEventArgs(MouseButtons.None, 0, 5, 5, -120) });
            var wt = System.Diagnostics.Stopwatch.StartNew();
            while (wt.ElapsedMilliseconds < 800) { Application.DoEvents(); Thread.Sleep(5); }
            Log($"wheel over fields: drop-down kept '{combo2.SelectedItem}' ({Equals(before, combo2.SelectedItem)}), number kept {num.Value} ({nb == num.Value}), page moved {pos0} -> {-page.AutoScrollPosition.Y}");
            // arrows and typing in the number box
            num.Value = num.Minimum; decimal lo = num.Value; num.Value = num.Value - 5; decimal clamp = num.Value;
            Log($"number box: min {lo}, below min stays {clamp}");
        }
        Log($"longest time the window could not react: {worst} ms");
        Log("done");
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, IntPtr l);
    static IEnumerable<Control> AllControls(Control c) { foreach (Control k in c.Controls) { yield return k; foreach (var d in AllControls(k)) yield return d; } }

    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern int GetGuiResources(IntPtr h, int flags);

    /// <summary>Every page in every language (light theme), including the lower part of Settings, to check that no text is cut off.</summary>
    public static void LangShots(string outDir)
    {
        Directory.CreateDirectory(outDir);
        ApplicationConfiguration.Initialize();
        var s = new Settings { ShowTaskbar = false, MonthlyLimitGB = 600 };
        var store = new UsageStore(); var rnd = new Random(3);
        for (int i = 0; i < 60; i++) store.Days[UsageStore.Key(DateTime.Now.Date.AddDays(-i))] = new Usage { Down = (long)(rnd.NextDouble() * 6e9), Up = (long)(rnd.NextDouble() * 1e9) };
        var sampler = new Sampler(s); var tracker = new AppTracker();
        foreach (var lang in new[] { "bn", "es", "zh", "de" })
        {
            s.Language = lang; Lang.Set(lang); Theme.SetFont("Inter"); Theme.Apply("Light");
            var w = new MeterWindow(sampler, store, s, tracker, () => { }, () => { }, _ => true, () => { })
            { StartPosition = FormStartPosition.Manual, Location = new Point(-20000, -20000), ShowInTaskbar = false };
            w.Show();
            foreach (var pg in new[] { 0, 3, 4, 5 })
            {
                w.ShowPage(pg); Application.DoEvents(); w.UpdateView(); Application.DoEvents();
                using (var b = Capture(w)) b.Save(Path.Combine(outDir, $"{lang}_{pg}.png"), ImageFormat.Png);
            }
            var page = AllControls(w).OfType<WashPanel>().First(p => p.Visible && p.AutoScroll);
            for (int k = 1; k <= 4; k++)
            {
                page.AutoScrollPosition = new Point(0, k * 520); page.Invalidate(true); Application.DoEvents();
                using var b = Capture(w); b.Save(Path.Combine(outDir, $"{lang}_5_{k}.png"), ImageFormat.Png);
            }
            w.ForceClose = true; w.Close(); w.Dispose();
        }
    }

    /// <summary>Store screenshots: 1600x900, light and dark, with sample data.</summary>
    public static void StoreShots(string outDir)
    {
        Directory.CreateDirectory(outDir);
        ApplicationConfiguration.Initialize();
        var s = new Settings { ShowTaskbar = false, MonthlyLimitGB = 300 };
        var store = new UsageStore(); var rnd = new Random(11);
        for (int i = 0; i < 400; i++) store.Days[UsageStore.Key(DateTime.Now.Date.AddDays(-i))] = new Usage { Down = (long)(2e9 + rnd.NextDouble() * 5e9), Up = (long)(2e8 + rnd.NextDouble() * 1e9) };
        store.Apps[UsageStore.Key(DateTime.Now)] = new()
        {
            ["Google Chrome"] = new Usage { Down = 3_800_000_000, Up = 210_000_000 },
            ["Microsoft Edge"] = new Usage { Down = 900_000_000, Up = 60_000_000 },
            ["Telegram Desktop"] = new Usage { Down = 420_000_000, Up = 95_000_000 },
            ["Steam"] = new Usage { Down = 2_100_000_000, Up = 20_000_000 },
            ["Windows Update"] = new Usage { Down = 650_000_000, Up = 4_000_000 },
        };
        var sampler = new Sampler(s);
        for (int i = 0; i < 90; i++)
        {
            sampler.DownHistory.Add(Math.Max(0, 900_000 + 700_000 * Math.Sin(i / 7.0) + rnd.Next(0, 500_000) + (i > 55 ? 2_400_000 : 0)));
            sampler.UpHistory.Add(Math.Max(0, 120_000 + 90_000 * Math.Cos(i / 5.0) + rnd.Next(0, 80_000)));
        }
        var tracker = new AppTracker();
        Lang.Set("en"); Theme.SetFont("Inter");
        foreach (var mode in new[] { "Light", "Dark" })
        {
            Theme.Apply(mode);
            var w = new MeterWindow(sampler, store, s, tracker, () => { }, () => { }, _ => true, () => { })
            { StartPosition = FormStartPosition.Manual, Location = new Point(-20000, -20000), ShowInTaskbar = false };
            w.ClientSize = new Size(1600, 900); w.Show(); Application.DoEvents();
            foreach (var (pg, name) in new[] { (0, "overview"), (3, "reports"), (4, "limits"), (5, "settings") })
            {
                w.ShowPage(pg); Application.DoEvents(); w.UpdateView(); Application.DoEvents();
                using var b = Capture(w);
                b.Save(Path.Combine(outDir, $"{mode.ToLower()}-{name}.png"), ImageFormat.Png);
            }
            w.ForceClose = true; w.Close(); w.Dispose();
        }
    }

    public static void Run(string outDir)
    {
        Directory.CreateDirectory(outDir);
        ApplicationConfiguration.Initialize();
        var rnd = new Random(7);
        var s = new Settings { ShowTaskbar = false, MonthlyLimitGB = 600 };
        var store = new UsageStore();
        for (int i = 0; i < 400; i++)
        {
            var d = DateTime.Now.Date.AddDays(-i);
            store.Days[UsageStore.Key(d)] = new Usage { Down = (long)(rnd.NextDouble() * 6e9), Up = (long)(rnd.NextDouble() * 1.2e9) };
        }
        store.Apps[UsageStore.Key(DateTime.Now)] = new()
        {
            ["Google Chrome"] = new Usage { Down = 3_800_000_000, Up = 210_000_000 },
            ["Claude Code"] = new Usage { Down = 410_000_000, Up = 90_000_000 },
            ["Telegram Desktop"] = new Usage { Down = 120_000_000, Up = 55_000_000 },
            ["Windows Explorer"] = new Usage { Down = 9_000_000, Up = 2_000_000 },
        };
        var sampler = new Sampler(s);
        for (int i = 0; i < 90; i++)
        {
            sampler.DownHistory.Add(Math.Max(0, 40_000 + 30_000 * Math.Sin(i / 6.0) + rnd.Next(0, 40_000) + (i > 60 ? 160_000 : 0)));
            sampler.UpHistory.Add(Math.Max(0, 8_000 + 6_000 * Math.Cos(i / 5.0) + rnd.Next(0, 12_000)));
        }
        var tracker = new AppTracker();
        var win = new MeterWindow(sampler, store, s, tracker, () => { }, () => { }, _ => true, () => { })
        { StartPosition = FormStartPosition.Manual, Location = new Point(-20000, -20000), ShowInTaskbar = false };
        win.SetLive(new() { ["Google Chrome"] = (271_000 / 8.0, 0), ["Claude Code"] = (91_000 / 8.0, 0) });
        win.Show();
        string[] names = { "overview", "apps", "connections", "reports", "limits", "settings" };
        for (int i = 0; i < MeterWindow.PageCount; i++)
        {
            win.ShowPage(i);
            Application.DoEvents();
            win.UpdateView();
            Application.DoEvents();
            using var bmp = new Bitmap(win.Width, win.Height);
            win.DrawToBitmap(bmp, new Rectangle(0, 0, win.Width, win.Height));
            bmp.Save(Path.Combine(outDir, names[i] + ".png"), ImageFormat.Png);
        }

        // light theme, bars, separate graphs
        win.ForceClose = true; win.Close();
        s.GraphStyle = "Bars"; s.GraphSeparate = true; s.FloatOn = false;
        Theme.Apply("Light");
        var lw = new MeterWindow(sampler, store, s, tracker, () => { }, () => { }, _ => true, () => { })
        { StartPosition = FormStartPosition.Manual, Location = new Point(-20000, -20000), ShowInTaskbar = false };
        lw.Show();
        foreach (var i in new[] { 0, 1, 3, 4, 5 })
        {
            lw.ShowPage(i); Application.DoEvents(); lw.UpdateView(); Application.DoEvents();
            using var bmp = new Bitmap(lw.Width, lw.Height);
            lw.DrawToBitmap(bmp, new Rectangle(0, 0, lw.Width, lw.Height));
            bmp.Save(Path.Combine(outDir, "light_" + names[i] + ".png"), ImageFormat.Png);
            using var real = Capture(lw);
            real.Save(Path.Combine(outDir, "real_light_" + names[i] + ".png"), ImageFormat.Png);
        }
        lw.ForceClose = true; lw.Close();
        Theme.Apply("Dark");
        var dw = new MeterWindow(sampler, store, s, tracker, () => { }, () => { }, _ => true, () => { })
        { StartPosition = FormStartPosition.Manual, Location = new Point(-20000, -20000), ShowInTaskbar = false };
        dw.Show();
        foreach (var i in new[] { 0, 3, 5 })
        {
            dw.ShowPage(i); Application.DoEvents(); dw.UpdateView(); Application.DoEvents();
            using var bmp = new Bitmap(dw.Width, dw.Height);
            dw.DrawToBitmap(bmp, new Rectangle(0, 0, dw.Width, dw.Height));
            bmp.Save(Path.Combine(outDir, "dark_" + names[i] + ".png"), ImageFormat.Png);
            using var real = Capture(dw);
            real.Save(Path.Combine(outDir, "real_dark_" + names[i] + ".png"), ImageFormat.Png);
        }
        dw.ForceClose = true; dw.Close();
        Theme.Apply("Light");

        // widget on a light and a dark taskbar
        var widget = new TaskbarWidget(s);
        widget.SetRates(262_000 / 8.0, 391_000 / 8.0, sampler.DownHistory, sampler.UpHistory);
        foreach (var (theme, bg) in new[] { ("Dark", Color.FromArgb(243, 243, 243)), ("Light", Color.FromArgb(28, 28, 30)) })
        {
            s.TextTheme = theme;
            using var w = widget.BuildBitmap(out _);
            using var sheet = new Bitmap(w.Width * 4, w.Height * 4);
            using (var g = Graphics.FromImage(sheet))
            {
                g.Clear(bg);
                g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.NearestNeighbor;
                g.DrawImage(w, 0, 0, sheet.Width, sheet.Height);
            }
            sheet.Save(Path.Combine(outDir, "widget_" + (theme == "Dark" ? "lighttaskbar" : "darktaskbar") + ".png"), ImageFormat.Png);
        }

        // hover popup on both themes
        var popup = new PopupForm(s, store, n => n == "Google Chrome" ? @"C:\Program Files\Google\Chrome\Application\chrome.exe"
                                              : n == "Claude Code" ? Environment.ProcessPath : null);
        popup.SetLive(new()
        {
            ["Google Chrome"] = (271_000 / 8.0, 0), ["Claude Code"] = (91_400 / 8.0, 0),
            ["Telegram Desktop"] = (56_100 / 8.0, 0), ["Windows Explorer"] = (7_000 / 8.0, 0), ["svchost"] = (4_000 / 8.0, 0)
        });
        foreach (var light in new[] { true, false })
        {
            using var pb = popup.Snapshot(new Rectangle(1300, 1040, 120, 32), 1032, light);
            pb.Save(Path.Combine(outDir, "popup_" + (light ? "light" : "dark") + ".png"), ImageFormat.Png);
        }
        var fly = new FlyoutForm(s, store, n => n == "Google Chrome" ? @"C:\Program Files\Google\Chrome\Application\chrome.exe" : null, _ => { });
        s.MonthlyLimitGB = 600;
        fly.SetData(262_000 / 8.0, 391_000 / 8.0, sampler.DownHistory, sampler.UpHistory, new()
        { ["Google Chrome"] = (271_000 / 8.0, 0), ["Claude Code"] = (91_400 / 8.0, 0), ["Telegram Desktop"] = (56_100 / 8.0, 0) });
        foreach (var light in new[] { true, false })
        {
            using var fb2 = fly.Snapshot(new Rectangle(1300, 1040, 120, 32), 1032, light);
            fb2.Save(Path.Combine(outDir, "flyout_" + (light ? "light" : "dark") + ".png"), ImageFormat.Png);
        }
        File.WriteAllText(Path.Combine(outDir, "done.txt"), "ok");
    }
}
