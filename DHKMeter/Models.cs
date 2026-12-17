using System.Text.Json;
using System.Text.Json.Serialization;

namespace BDMeter;

public sealed class Settings
{
    public bool ShowTaskbar { get; set; } = true;
    public bool UseBits { get; set; } = true;
    public float FontSize { get; set; } = 9f;
    public bool WidgetBold { get; set; }
    public int OffsetX { get; set; } = 0;
    public int OffsetY { get; set; } = 0;
    public string TextTheme { get; set; } = "Auto"; // Auto | Light | Dark
    public bool StartWithWindows { get; set; } = true;
    public string Adapter { get; set; } = "All";
    public double DailyLimitGB { get; set; } = 0;
    public double MonthlyLimitGB { get; set; } = 0;
    public bool TrackApps { get; set; } = true;
    public bool ShowGraph { get; set; } = true;
    public int GraphStrength { get; set; } = 30;   // 10-100 %
    public int GraphSeconds { get; set; } = 60;    // 30-120 s
    public string DownColor { get; set; } = "#00A36C";   // flag green, lifted for screens
    public string UpColor { get; set; } = "#F42A41";     // flag red
    public int ColorVersion { get; set; }
    public string ThemeMode { get; set; } = "Auto";      // Auto (Windows default) | Dark | Light
    public string FontName { get; set; } = "Inter";
    public string Language { get; set; } = "auto";   // auto | en | bn | es | zh | de
    public int FontVersion { get; set; }            // 2 = moved to the new bundled fonts
    public string TaskbarPlacement { get; set; } = "Tray"; // Tray | Left | Center
    public string GraphStyle { get; set; } = "Area";     // Area | Bars
    public bool GraphSeparate { get; set; } = false;
    public int BillingDay { get; set; } = 1;
    public string LimitAdapter { get; set; } = "All";    // count limits only on this network
    public bool AlertNotify { get; set; } = true;
    public bool CheckUpdates { get; set; } = true;
    public bool AlertForecast { get; set; } = true;
    public bool AlertDisconnect { get; set; } = false;
    public List<string> CutAdapters { get; set; } = new();
    public bool FloatOn { get; set; } = false;
    public int FloatX { get; set; } = -1;
    public int FloatY { get; set; } = -1;
    public int FloatOpacity { get; set; } = 85;
    public bool FloatClickThrough { get; set; } = false;

    public static string Dir => Environment.GetEnvironmentVariable("BDMETER_TESTDATA") is { Length: > 0 } t ? t : Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "BDMeter");

    /// <summary>The app used to be called DHK Meter: bring its settings and usage history along once (copied, the old folder stays).</summary>
    public static void MigrateFromOldName()
    {
        try
        {
            var old = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "DHKMeter");
            if (Directory.Exists(Dir) || !Directory.Exists(old)) return;
            Directory.CreateDirectory(Dir);
            foreach (var f in new[] { "settings.json", "usage.json" })
                if (File.Exists(Path.Combine(old, f))) File.Copy(Path.Combine(old, f), Path.Combine(Dir, f));
        }
        catch { }
    }
    static string FilePath => Path.Combine(Dir, "settings.json");

    public static Settings Load()
    {
        try
        {
            if (File.Exists(FilePath))
                return JsonSerializer.Deserialize<Settings>(File.ReadAllText(FilePath)) ?? new Settings();
        }
        catch { }
        return new Settings();
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Dir);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch { }
    }
}

public sealed class Usage
{
    public long Down { get; set; }
    public long Up { get; set; }
    [JsonIgnore] public long Total => Down + Up;
}

public sealed class UsageStore
{
    public Dictionary<string, Usage> Days { get; set; } = new();
    public Dictionary<string, Dictionary<string, Usage>> Apps { get; set; } = new();
    public Dictionary<string, Usage> Hours { get; set; } = new();
    public Dictionary<string, Dictionary<string, Usage>> AppHours { get; set; } = new();
    public Dictionary<string, Usage> Lan { get; set; } = new();
    public Dictionary<string, Usage> Metered { get; set; } = new();

    [JsonIgnore] public int BillingDay { get; set; } = 1;
    [JsonIgnore] public bool MeteredOn { get; set; }
    [JsonIgnore] public readonly object Gate = new();
    static string FilePath => Path.Combine(Settings.Dir, "usage.json");

    public static string Key(DateTime d) => d.ToString("yyyy-MM-dd");
    public static string HourKey(DateTime d) => d.ToString("yyyy-MM-dd HH");

    public static UsageStore Load()
    {
        try
        {
            if (File.Exists(FilePath))
                return JsonSerializer.Deserialize<UsageStore>(File.ReadAllText(FilePath)) ?? new UsageStore();
        }
        catch { }
        return new UsageStore();
    }

    public void Save()
    {
        string json;
        lock (Gate)
        {
            Prune();
            json = JsonSerializer.Serialize(this);
        }
        try
        {
            Directory.CreateDirectory(Settings.Dir);
            var tmp = FilePath + ".tmp";
            File.WriteAllText(tmp, json);
            File.Move(tmp, FilePath, true);
        }
        catch { }
    }

    static void PruneBy<T>(Dictionary<string, T> d, int days)
    {
        var cutoff = Key(DateTime.Now.AddDays(-days));
        foreach (var k in d.Keys.Where(k => string.CompareOrdinal(k, cutoff) < 0).ToList()) d.Remove(k);
    }

    void Prune()
    {
        PruneBy(Days, 400); PruneBy(Apps, 400); PruneBy(Lan, 400); PruneBy(Metered, 400);
        PruneBy(Hours, 90); PruneBy(AppHours, 14);
    }

    static void Bump(Dictionary<string, Usage> d, string key, long down, long up)
    {
        if (!d.TryGetValue(key, out var u)) d[key] = u = new Usage();
        u.Down += down; u.Up += up;
    }

    public void Add(long down, long up)
    {
        lock (Gate)
        {
            var now = DateTime.Now;
            Bump(Days, Key(now), down, up);
            Bump(Hours, HourKey(now), down, up);
        }
    }

    public void AddMetered(long down, long up) { lock (Gate) Bump(Metered, Key(DateTime.Now), down, up); }
    public void AddLan(long down, long up) { if (down + up > 0) lock (Gate) Bump(Lan, Key(DateTime.Now), down, up); }

    public void AddApp(string name, long down, long up)
    {
        lock (Gate)
        {
            var now = DateTime.Now;
            if (!Apps.TryGetValue(Key(now), out var day)) Apps[Key(now)] = day = new();
            Bump(day, name, down, up);
            if (!AppHours.TryGetValue(HourKey(now), out var hr)) AppHours[HourKey(now)] = hr = new();
            Bump(hr, name, down, up);
        }
    }

    static Usage Sum(Dictionary<string, Usage> src, DateTime from, DateTime to)
    {
        var r = new Usage();
        for (var d = from.Date; d <= to.Date; d = d.AddDays(1))
            if (src.TryGetValue(Key(d), out var u)) { r.Down += u.Down; r.Up += u.Up; }
        return r;
    }

    public DateTime PeriodStart()
    {
        var t = DateTime.Now.Date;
        var s = new DateTime(t.Year, t.Month, Math.Clamp(BillingDay, 1, 28));
        return t < s ? s.AddMonths(-1) : s;
    }
    public DateTime PeriodEnd() => PeriodStart().AddMonths(1).AddDays(-1);

    public Usage Today() { lock (Gate) return Sum(MeteredOn ? Metered : Days, DateTime.Now, DateTime.Now); }
    public Usage Month() { lock (Gate) return Sum(MeteredOn ? Metered : Days, PeriodStart(), DateTime.Now); }
    public Usage LanToday() { lock (Gate) return Sum(Lan, DateTime.Now, DateTime.Now); }

    /// <summary>Where the billing period is heading at the current pace.</summary>
    public (long Used, long Projected, double ElapsedDays, int TotalDays, DateTime End) Forecast()
    {
        var start = PeriodStart(); var end = PeriodEnd();
        int total = (end - start).Days + 1;
        long used = Month().Total;
        double elapsed = Math.Max(1, (DateTime.Now - start).TotalDays);
        long proj = (long)(used / elapsed * total);
        return (used, Math.Max(used, proj), elapsed, total, end);
    }

    public List<(DateTime Day, Usage Use)> DaysRange(DateTime from, DateTime to)
    {
        var list = new List<(DateTime, Usage)>();
        lock (Gate)
        {
            for (var d = from.Date; d <= to.Date; d = d.AddDays(1))
            {
                Days.TryGetValue(Key(d), out var u);
                list.Add((d, u == null ? new Usage() : new Usage { Down = u.Down, Up = u.Up }));
            }
        }
        return list;
    }

    /// <summary>The last n whole hours, oldest first.</summary>
    public List<(DateTime Hour, Usage Use)> HoursRange(int n)
    {
        var list = new List<(DateTime, Usage)>();
        var start = new DateTime(DateTime.Now.Year, DateTime.Now.Month, DateTime.Now.Day, DateTime.Now.Hour, 0, 0).AddHours(-(n - 1));
        lock (Gate)
        {
            for (int i = 0; i < n; i++)
            {
                var h = start.AddHours(i);
                Hours.TryGetValue(HourKey(h), out var u);
                list.Add((h, u == null ? new Usage() : new Usage { Down = u.Down, Up = u.Up }));
            }
        }
        return list;
    }

    public Dictionary<string, Usage> AppsRange(DateTime from)
    {
        var result = new Dictionary<string, Usage>(StringComparer.OrdinalIgnoreCase);
        var f = Key(from);
        lock (Gate)
        {
            foreach (var (day, apps) in Apps)
            {
                if (string.CompareOrdinal(day, f) < 0) continue;
                foreach (var (name, u) in apps)
                {
                    if (!result.TryGetValue(name, out var r)) result[name] = r = new Usage();
                    r.Down += u.Down; r.Up += u.Up;
                }
            }
        }
        return result;
    }

    /// <summary>Per-app usage from an exact time, using the hourly records.</summary>
    public Dictionary<string, Usage> AppsSince(DateTime from)
    {
        var result = new Dictionary<string, Usage>(StringComparer.OrdinalIgnoreCase);
        var f = HourKey(from);
        lock (Gate)
        {
            foreach (var (hour, apps) in AppHours)
            {
                if (string.CompareOrdinal(hour, f) < 0) continue;
                foreach (var (name, u) in apps)
                {
                    if (!result.TryGetValue(name, out var r)) result[name] = r = new Usage();
                    r.Down += u.Down; r.Up += u.Up;
                }
            }
        }
        return result;
    }

    public Dictionary<string, Usage> AppsFor(bool month) =>
        month ? AppsRange(PeriodStart()) : AppsRange(DateTime.Now.Date);
}

public static class Fmt
{
    static readonly string[] BitUnits = { "bps", "kbps", "Mbps", "Gbps" };
    static readonly string[] ByteUnits = { "B/s", "KB/s", "MB/s", "GB/s" };

    public static (string Value, string Unit) Rate(double bytesPerSec, bool bits)
    {
        double x = bits ? bytesPerSec * 8 : bytesPerSec;
        double step = bits ? 1000 : 1024;
        var units = bits ? BitUnits : ByteUnits;
        int i = 0;
        while (x >= step && i < units.Length - 1) { x /= step; i++; }
        return (i == 0 ? x.ToString("0") : x.ToString("0.0"), units[i]);
    }

    public static string RateText(double bytesPerSec, bool bits)
    {
        var (v, u) = Rate(bytesPerSec, bits);
        return v + " " + u;
    }

    public static string Size(long bytes)
    {
        string[] u = { "B", "KB", "MB", "GB", "TB" };
        double x = bytes; int i = 0;
        while (x >= 1024 && i < u.Length - 1) { x /= 1024; i++; }
        return (i == 0 ? x.ToString("0") : x.ToString("0.00")) + " " + u[i];
    }
}

public static class Palette
{
    // BD Meter colours from the Bangladesh flag: green for download, red for upload
    public static Color Down = Color.FromArgb(0, 163, 108);
    public static Color Up = Color.FromArgb(244, 42, 65);

    public static void Apply(Settings s)
    {
        try { Down = ColorTranslator.FromHtml(s.DownColor); } catch { }
        try { Up = ColorTranslator.FromHtml(s.UpColor); } catch { }
    }
}
