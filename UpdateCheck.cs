using System.Net.Http;
using System.Reflection;
using System.Text.Json;

namespace BDMeter;

/// <summary>
/// Tells the user when a newer release is published on GitHub. It asks GitHub for the latest release
/// (one small request, at start and then once a day), compares the version, and offers a download page.
/// It never downloads or installs anything by itself. The Microsoft Store version skips it: the Store updates the app.
/// </summary>
public static class UpdateCheck
{
    /// <summary>Your GitHub "owner/repository". Set it once, before the first public build. While it still says OWNER, no check is made.</summary>
    public const string Repo = "bulbuljessore/BD-Meter";

    public static Version Current { get; } = Assembly.GetExecutingAssembly().GetName().Version ?? new Version(1, 0, 0);
    public static string CurrentText => $"{Current.Major}.{Current.Minor}.{Current.Build}";

    /// <summary>Set when a newer release exists.</summary>
    public static string? NewVersion { get; private set; }
    public static string? Url { get; private set; }
    public static string? Notes { get; private set; }
    /// <summary>True until the tray notice for NewVersion has been shown once.</summary>
    public static bool NeedsNotice { get; set; }

    // tests point this at a local server
    static readonly string? TestApi = Environment.GetEnvironmentVariable("BDMETER_UPDATE_API");
    public static bool Enabled => TestApi != null || (!Packaging.IsPackaged && !Repo.StartsWith("OWNER/"));
    public static string ReleasePage => $"https://github.com/{Repo}/releases/latest";

    static readonly HttpClient Http = MakeClient();
    static HttpClient MakeClient()
    {
        var c = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
        c.DefaultRequestHeaders.UserAgent.ParseAdd("BDMeter-update-check");
        c.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        return c;
    }

    /// <summary>Quietly checks GitHub. Any failure (offline, rate limit) just means "no news".</summary>
    public static async Task CheckAsync()
    {
        if (!Enabled) return;
        try
        {
            using var s = await Http.GetStreamAsync(TestApi ?? $"https://api.github.com/repos/{Repo}/releases/latest");
            using var doc = await JsonDocument.ParseAsync(s);
            var r = doc.RootElement;
            if (r.TryGetProperty("draft", out var d) && d.GetBoolean()) return;
            if (r.TryGetProperty("prerelease", out var p) && p.GetBoolean()) return;
            var tag = r.GetProperty("tag_name").GetString() ?? "";
            if (!TryParse(tag, out var latest) || latest <= Current) { NewVersion = null; return; }
            var text = $"{latest.Major}.{latest.Minor}.{latest.Build}";
            if (text != NewVersion) NeedsNotice = true;
            NewVersion = text;
            Url = r.TryGetProperty("html_url", out var u) ? u.GetString() : ReleasePage;
            Notes = r.TryGetProperty("body", out var b) ? b.GetString() : null;
        }
        catch { }
    }

    static bool TryParse(string tag, out Version v)
    {
        tag = tag.Trim().TrimStart('v', 'V');
        int cut = tag.IndexOfAny(new[] { '-', '+' });
        if (cut >= 0) tag = tag[..cut];
        if (!Version.TryParse(tag, out var raw)) { v = new Version(0, 0, 0); return false; }
        v = new Version(raw.Major, Math.Max(0, raw.Minor), Math.Max(0, raw.Build));
        return true;
    }

    public static string Describe() => $"current {CurrentText}, new {NewVersion ?? "none"}, notice {NeedsNotice}, url {Url}";

    public static void OpenDownloadPage()
    {
        try
        {
            var url = Url?.StartsWith("https://github.com/") == true ? Url : ReleasePage;
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url) { UseShellExecute = true });
        }
        catch { }
    }
}
