using System.Diagnostics;
using System.Runtime.InteropServices;

namespace BDMeter;

/// <summary>Runs the whole app (tray, widget, timers) off screen and changes font and theme the way a person does: open the list, click an item.
/// A watchdog samples the stacks if the window stops reacting.</summary>
static class RealTest
{
    static string _log = "", _step = "start";
    static long _beat;
    static readonly Stopwatch Sw = Stopwatch.StartNew();
    static void Log(string m) { _step = m; File.AppendAllText(_log, $"{Sw.ElapsedMilliseconds,7} ms  {m}\r\n"); }

    public static void Run(string outDir, string sampler)
    {
        Directory.CreateDirectory(outDir);
        _log = Path.Combine(outDir, "realtest.txt"); File.WriteAllText(_log, "");
        var data = Path.Combine(outDir, "data"); Directory.CreateDirectory(data);
        Environment.SetEnvironmentVariable("BDMETER_TESTDATA", data);
        new Settings { ThemeMode = "Dark", FontName = "Inter", FontVersion = 2, ColorVersion = 1, ShowTaskbar = true, StartWithWindows = false }.Save();

        var wd = new Thread(() =>
        {
            while (true)
            {
                Thread.Sleep(250);
                long idle = Sw.ElapsedMilliseconds - Interlocked.Read(ref _beat);
                if (idle > 4000)
                {
                    File.AppendAllText(_log, $"!!! HANG: no reaction for {idle} ms during step: {_step}\r\n");
                    var psi = new ProcessStartInfo("dotnet", $"\"{sampler}\" {Environment.ProcessId} \"{Path.Combine(outDir, "hang.nettrace")}\"")
                    { RedirectStandardOutput = true, UseShellExecute = false, CreateNoWindow = true };
                    using var p = Process.Start(psi)!;
                    File.WriteAllText(Path.Combine(outDir, "stacks.txt"), p.StandardOutput.ReadToEnd());
                    p.WaitForExit(60000);
                    File.AppendAllText(_log, "stacks written\r\n");
                    Environment.Exit(3);
                }
            }
        }) { IsBackground = true };
        wd.Start();

        ApplicationConfiguration.Initialize();
        var heart = new System.Windows.Forms.Timer { Interval = 50 };
        heart.Tick += (_, _) => Interlocked.Exchange(ref _beat, Sw.ElapsedMilliseconds);
        heart.Start();
        var ctx = new MeterContext(false);
        var script = Script().GetEnumerator();
        var t = new System.Windows.Forms.Timer { Interval = 100 };
        int wait = 0;
        t.Tick += (_, _) =>
        {
            if (wait > 0) { wait -= 100; return; }
            try
            {
                if (!script.MoveNext()) { Log("done"); t.Stop(); Application.Exit(); return; }
                wait = script.Current;
            }
            catch (Exception ex) { Log("ERROR " + ex); t.Stop(); Application.Exit(); }
        };
        t.Start();
        Application.Run(ctx);
    }

    static MeterWindow Main() => Application.OpenForms.OfType<MeterWindow>().Last(f => f.Visible);

    static IEnumerable<int> Script()
    {
        yield return 1500;
        foreach (var name in FontManager.Bundled) { Theme.SetFont(name); Log($"font check: {name} -> {Theme.Family}"); }
        Theme.SetFont("Inter");
        var w = Main();
        w.WindowState = FormWindowState.Normal; w.Bounds = new Rectangle(-20000, -20000, 1936, 1056);
        w.ShowPage(5);
        Log("main window on Settings, 1936x1056");
        yield return 800;
        string[] fonts = { "Manrope", "Fira Sans", "Poppins", "DM Sans", "Figtree", "Inter" };
        for (int round = 0; round < 2; round++)
            foreach (var f in fonts)
            {
                var combo = Find<RoundCombo>(Main(), c => c.Items.Contains("Manrope"));
                Log($"open font list (round {round + 1})");
                combo.Focus();
                combo.DroppedDown = true;
                yield return 400;
                // scroll the open list with the wheel a few times, like looking for a font
                combo = Find<RoundCombo>(Main(), c => c.Items.Contains("Manrope"));
                if (!combo.DroppedDown) { combo.DroppedDown = true; yield return 300; }
                var lb = ListBox(combo);
                for (int k = 0; k < 4; k++) SendMessage(lb, 0x020A, (IntPtr)((-120) << 16), IntPtr.Zero);
                yield return 300;
                int idx = combo.Items.IndexOf(f);
                SendMessage(lb, 0x0197 /*LB_SETTOPINDEX*/, (IntPtr)Math.Max(0, idx - 2), IntPtr.Zero);
                var r = new RECT();
                SendMessage(lb, 0x0198 /*LB_GETITEMRECT*/, (IntPtr)idx, ref r);
                IntPtr lp = (IntPtr)(((r.t + r.b) / 2 << 16) | ((r.l + r.r) / 2 & 0xFFFF));
                Log($"click '{f}' in the open list");
                PostMessage(lb, 0x0200, IntPtr.Zero, lp);
                PostMessage(lb, 0x0201, (IntPtr)1, lp);
                PostMessage(lb, 0x0202, IntPtr.Zero, lp);
                yield return 2500;
                var shown = Find<RoundCombo>(Main(), c => c.Items.Contains("Manrope")).SelectedItem;
                Log($"now: list shows '{shown}', app font {Theme.Family}, window {(Main().IsHandleCreated ? "ok" : "gone")}");
            }
        foreach (var mode in new[] { 1, 2, 0, 2, 1, 0 })
        {
            var seg = Find<Segmented>(Main(), s => ((string[])typeof(Segmented).GetField("_items", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.GetValue(s)!).Contains(Lang.T("System default")));
            var rect = typeof(Segmented).GetMethod("Seg", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.Invoke(seg, new object[] { mode }) as RectangleF? ?? default;
            var pt = new Point((int)(rect.X + rect.Width / 2), (int)(rect.Y + rect.Height / 2));
            Log($"click theme button {mode}");
            typeof(Control).GetMethod("OnMouseClick", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!
                .Invoke(seg, new object[] { new MouseEventArgs(MouseButtons.Left, 1, pt.X, pt.Y, 0) });
            yield return 2000;
            Log($"now: dark={Theme.Dark}, window {(Main().IsHandleCreated ? "ok" : "gone")}, windows open {Application.OpenForms.OfType<MeterWindow>().Count()}");
        }
        // languages: pick each one from the Language list, then change the font while in that language
        string[] langs = { "bn", "es", "zh", "de", "en", "auto" };
        string[] after = { "Poppins", "Manrope", "Figtree", "DM Sans", "Fira Sans", "Inter" };
        for (int i = 0; i < langs.Length; i++)
        {
            var lc = Find<RoundCombo>(Main(), c => c.Items.Contains("Deutsch"));
            int li = Array.FindIndex(Lang.Choices, x => x.code == langs[i]);
            Log($"pick language {langs[i]}");
            lc.SelectedIndex = li;
            yield return 2500;
            var fc = Find<RoundCombo>(Main(), c => c.Items.Contains("Manrope"));
            Log($"now: language {Lang.Current}, Settings title '{Lang.T("Settings")}', font list shows '{fc.SelectedItem}', app font {Theme.Family}, windows open {Application.OpenForms.OfType<MeterWindow>().Count()}");
            fc.Focus(); fc.DroppedDown = true;
            yield return 400;
            fc = Find<RoundCombo>(Main(), c => c.Items.Contains("Manrope"));
            if (!fc.DroppedDown) { fc.DroppedDown = true; yield return 300; }
            var lb = ListBox(fc);
            int idx = fc.Items.IndexOf(after[i]);
            SendMessage(lb, 0x0197, (IntPtr)Math.Max(0, idx - 2), IntPtr.Zero);
            var r = new RECT();
            SendMessage(lb, 0x0198, (IntPtr)idx, ref r);
            IntPtr lp = (IntPtr)(((r.t + r.b) / 2 << 16) | ((r.l + r.r) / 2 & 0xFFFF));
            PostMessage(lb, 0x0200, IntPtr.Zero, lp); PostMessage(lb, 0x0201, (IntPtr)1, lp); PostMessage(lb, 0x0202, IntPtr.Zero, lp);
            yield return 2500;
            var shown = Find<RoundCombo>(Main(), c => c.Items.Contains("Manrope")).SelectedItem;
            using (var bmp = new Bitmap(Main().Width, Main().Height))
            {
                Main().DrawToBitmap(bmp, new Rectangle(0, 0, bmp.Width, bmp.Height));
                bmp.Save(Path.Combine(Path.GetDirectoryName(_log)!, $"lang_{langs[i]}.png"));
            }
            Log($"font '{after[i]}' picked in {langs[i]}: list shows '{shown}', app font {Theme.Family}, window {(Main().IsHandleCreated ? "ok" : "gone")}");
        }
    }

    static T Find<T>(Control root, Func<T, bool> ok) where T : Control
    {
        foreach (Control c in root.Controls)
        {
            if (c is T t && ok(t)) return t;
            try { return Find(c, ok); } catch (InvalidOperationException) { }
        }
        throw new InvalidOperationException("not found");
    }

    [StructLayout(LayoutKind.Sequential)] struct RECT { public int l, t, r, b; }
    [StructLayout(LayoutKind.Sequential)] struct COMBOBOXINFO { public int cbSize; public RECT item, button; public int state; public IntPtr combo, edit, list; }
    [DllImport("user32.dll")] static extern bool GetComboBoxInfo(IntPtr h, ref COMBOBOXINFO i);
    [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h, int m, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h, int m, IntPtr w, ref RECT l);
    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h, int m, IntPtr w, IntPtr l);
    static IntPtr ListBox(ComboBox c) { var i = new COMBOBOXINFO { cbSize = Marshal.SizeOf<COMBOBOXINFO>() }; GetComboBoxInfo(c.Handle, ref i); return i.list; }
}
