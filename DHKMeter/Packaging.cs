using System.Diagnostics;
using System.Runtime.InteropServices;

namespace BDMeter;

/// <summary>
/// The Microsoft Store version runs inside an MSIX package. There Windows itself handles "start with Windows"
/// (the startup task in the package manifest), and a scheduled task cannot start the app, so admin mode
/// becomes a plain "restart as administrator".
/// </summary>
public static class Packaging
{
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    static extern int GetCurrentPackageFullName(ref int length, System.Text.StringBuilder? name);

    static bool? _packaged;
    public static bool IsPackaged
    {
        get
        {
            if (_packaged == null)
            {
                try { int len = 0; _packaged = GetCurrentPackageFullName(ref len, null) != 15700; }   // 15700 = APPMODEL_ERROR_NO_PACKAGE
                catch { _packaged = false; }
            }
            return _packaged.Value;
        }
    }

    /// <summary>
    /// A startup task cannot pass "--minimized". When the Store version starts within two minutes of the
    /// user signing in (Explorer starting), it was started by Windows, so it goes straight to the tray.
    /// </summary>
    public static bool StartedAtSignIn()
    {
        if (!IsPackaged) return false;
        try
        {
            var shells = Process.GetProcessesByName("explorer");
            if (shells.Length == 0) return true;
            var first = shells.Min(p => { try { return p.StartTime; } catch { return DateTime.MaxValue; } });
            foreach (var p in shells) p.Dispose();
            return DateTime.Now - first < TimeSpan.FromMinutes(2);
        }
        catch { return false; }
    }

    public static void OpenStartupSettings()
    {
        try { Process.Start(new ProcessStartInfo("ms-settings:startupapps") { UseShellExecute = true }); } catch { }
    }

    /// <summary>Starts a new copy as administrator (Windows asks). Returns false if the user said no.</summary>
    public static bool RestartElevated()
    {
        try
        {
            // the app execution alias starts the packaged app; the file inside WindowsApps cannot be started directly
            var alias = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Microsoft", "WindowsApps", "BDMeter.exe");
            var exe = IsPackaged && File.Exists(alias) ? alias : Application.ExecutablePath;
            Process.Start(new ProcessStartInfo(exe, "--elevated") { UseShellExecute = true, Verb = "runas" });
            return true;
        }
        catch { return false; }
    }
}
