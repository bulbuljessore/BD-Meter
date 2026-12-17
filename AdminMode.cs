using System.ComponentModel;
using System.Diagnostics;
using System.Security;
using System.Security.Principal;
using System.Text;

namespace BDMeter;

/// <summary>
/// Starts BD Meter with administrator rights at every sign-in without a UAC prompt,
/// using a Windows Task Scheduler task. Creating the task asks for permission once.
/// </summary>
public static class AdminMode
{
    const string TaskName = "BDMeter", OldTaskName = "DHKMeter";
    public static bool OldTaskExists() => Run("/Query /TN " + OldTaskName, elevate: false) == 0;

    public static bool Exists() => Run("/Query /TN " + TaskName, elevate: false) == 0;

    public static bool Enable()
    {
        string user = WindowsIdentity.GetCurrent().Name;
        string exe = SecurityElement.Escape(Application.ExecutablePath) ?? "";
        string xml = $"""
<?xml version="1.0" encoding="UTF-16"?>
<Task version="1.2" xmlns="http://schemas.microsoft.com/windows/2004/02/mit/task">
  <Triggers><LogonTrigger><Enabled>true</Enabled><UserId>{SecurityElement.Escape(user)}</UserId></LogonTrigger></Triggers>
  <Principals><Principal id="Author"><UserId>{SecurityElement.Escape(user)}</UserId><LogonType>InteractiveToken</LogonType><RunLevel>HighestAvailable</RunLevel></Principal></Principals>
  <Settings>
    <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>
    <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>
    <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>
    <ExecutionTimeLimit>PT0S</ExecutionTimeLimit>
    <StartWhenAvailable>true</StartWhenAvailable>
    <Enabled>true</Enabled>
  </Settings>
  <Actions Context="Author"><Exec><Command>{exe}</Command><Arguments>--elevated --minimized</Arguments></Exec></Actions>
</Task>
""";
        string tmp = Path.Combine(Path.GetTempPath(), "bdmeter-task.xml");
        File.WriteAllText(tmp, xml, Encoding.Unicode);
        try
        {
            // one permission prompt does both: create the BD Meter task and remove the old DHK Meter one
            if (OldTaskExists())
                return RunCmd($"schtasks /Create /TN {TaskName} /XML \"{tmp}\" /F && (schtasks /Delete /TN {OldTaskName} /F >nul 2>&1 & ver >nul)") == 0;
            return Run($"/Create /TN {TaskName} /XML \"{tmp}\" /F", elevate: !AppTracker.IsAdmin) == 0;
        }
        finally { try { File.Delete(tmp); } catch { } }
    }

    public static bool Disable() => OldTaskExists()
        ? RunCmd($"schtasks /Delete /TN {TaskName} /F & schtasks /Delete /TN {OldTaskName} /F >nul 2>&1 & ver >nul") == 0
        : Run($"/Delete /TN {TaskName} /F", elevate: !AppTracker.IsAdmin) == 0;

    public static bool RunNow() => Run("/Run /TN " + TaskName, elevate: false) == 0;

    static int RunCmd(string command)
    {
        try
        {
            var psi = new ProcessStartInfo("cmd.exe", "/c " + command) { CreateNoWindow = true, WindowStyle = ProcessWindowStyle.Hidden };
            if (!AppTracker.IsAdmin) { psi.UseShellExecute = true; psi.Verb = "runas"; }
            else { psi.UseShellExecute = false; }
            using var p = Process.Start(psi);
            if (p == null) return -1;
            p.WaitForExit(20000);
            return p.HasExited ? p.ExitCode : -1;
        }
        catch (Win32Exception) { return -2; }
        catch { return -3; }
    }

    static int Run(string args, bool elevate)
    {
        try
        {
            var psi = new ProcessStartInfo("schtasks.exe", args) { CreateNoWindow = true, WindowStyle = ProcessWindowStyle.Hidden };
            if (elevate) { psi.UseShellExecute = true; psi.Verb = "runas"; }
            else { psi.UseShellExecute = false; psi.RedirectStandardOutput = true; psi.RedirectStandardError = true; }
            using var p = Process.Start(psi);
            if (p == null) return -1;
            p.WaitForExit(20000);
            return p.HasExited ? p.ExitCode : -1;
        }
        catch (Win32Exception) { return -2; } // user declined the permission prompt
        catch { return -3; }
    }
}
