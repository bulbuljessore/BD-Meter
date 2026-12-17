using System.Diagnostics;
using System.Net;
using System.Security.Principal;
using Microsoft.Diagnostics.Tracing;
using Microsoft.Diagnostics.Tracing.Parsers;
using Microsoft.Diagnostics.Tracing.Session;

namespace BDMeter;

public sealed record ConnInfo(string App, IPAddress Ip, int Port, long Down, long Up, DateTime Last);

/// <summary>Per-application traffic and connections through Windows ETW (kernel network events). Needs administrator rights.</summary>
public sealed class AppTracker : IDisposable
{
    sealed class Cell { public long D, U; public DateTime Last; }

    readonly Dictionary<string, (long d, long u)> _window = new(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<(string app, IPAddress ip, int port), Cell> _conns = new();
    readonly object _gate = new();
    readonly Dictionary<int, (string name, DateTime at)> _names = new();
    readonly Dictionary<string, string> _paths = new(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<IPAddress, string> _hosts = new();
    long _lanD, _lanU;
    int _snaps, _dnsPending;
    Thread? _thread;
    TraceEventSession? _session;

    public bool Running { get; private set; }
    public string? Error { get; private set; }

    public static bool IsAdmin
    {
        get
        {
            using var id = WindowsIdentity.GetCurrent();
            return new WindowsPrincipal(id).IsInRole(WindowsBuiltInRole.Administrator);
        }
    }

    public void Start()
    {
        if (Running) return;
        if (!IsAdmin) { Error = "Administrator rights are required for per-app tracking."; return; }
        Error = null;
        _thread = new Thread(Run) { IsBackground = true, Name = "BD-ETW" };
        _thread.Start();
    }

    void Run()
    {
        try
        {
            using var s = new TraceEventSession(KernelTraceEventParser.KernelSessionName);
            _session = s;
            s.EnableKernelProvider(KernelTraceEventParser.Keywords.NetworkTCPIP);
            var k = s.Source.Kernel;
            k.TcpIpRecv += e => Rec(e.ProcessID, e.size, true, e.saddr, e.sport);
            k.TcpIpSend += e => Rec(e.ProcessID, e.size, false, e.daddr, e.dport);
            k.UdpIpRecv += e => Rec(e.ProcessID, e.size, true, e.saddr, e.sport);
            k.UdpIpSend += e => Rec(e.ProcessID, e.size, false, e.daddr, e.dport);
            k.TcpIpRecvIPV6 += e => Rec(e.ProcessID, e.size, true, e.saddr, e.sport);
            k.TcpIpSendIPV6 += e => Rec(e.ProcessID, e.size, false, e.daddr, e.dport);
            k.UdpIpRecvIPV6 += e => Rec(e.ProcessID, e.size, true, e.saddr, e.sport);
            k.UdpIpSendIPV6 += e => Rec(e.ProcessID, e.size, false, e.daddr, e.dport);
            Running = true;
            s.Source.Process();
        }
        catch (Exception ex) { Error = ex.Message; }
        finally { Running = false; }
    }

    public static bool IsLan(IPAddress ip)
    {
        if (ip.IsIPv4MappedToIPv6) ip = ip.MapToIPv4();
        var b = ip.GetAddressBytes();
        if (b.Length == 4)
            return b[0] == 10 || (b[0] == 172 && b[1] >= 16 && b[1] <= 31) || (b[0] == 192 && b[1] == 168)
                || (b[0] == 169 && b[1] == 254) || b[0] >= 224;
        return ip.IsIPv6LinkLocal || ip.IsIPv6SiteLocal || ip.IsIPv6Multicast || (b[0] & 0xFE) == 0xFC;
    }

    void Rec(int pid, int size, bool recv, IPAddress? remote, int port)
    {
        if (remote == null) return;
        if (IPAddress.IsLoopback(remote)) return;
        if (remote.IsIPv4MappedToIPv6) remote = remote.MapToIPv4();
        var name = NameOf(pid);
        bool lan = IsLan(remote);
        lock (_gate)
        {
            _window.TryGetValue(name, out var v);
            if (recv) v.d += size; else v.u += size;
            _window[name] = v;
            if (lan) { if (recv) _lanD += size; else _lanU += size; }
            var key = (name, remote, port);
            if (!_conns.TryGetValue(key, out var c))
            {
                if (_conns.Count >= 3000) return;
                _conns[key] = c = new Cell();
            }
            if (recv) c.D += size; else c.U += size;
            c.Last = DateTime.UtcNow;
        }
    }

    string NameOf(int pid)
    {
        lock (_names)
        {
            if (_names.TryGetValue(pid, out var c) && (DateTime.UtcNow - c.at).TotalSeconds < 60) return c.name;
            string n;
            if (pid == 4) n = "System";
            else if (pid <= 0) n = "Other";
            else
            {
                try
                {
                    using var pr = Process.GetProcessById(pid);
                    n = pr.ProcessName;
                    try
                    {
                        var fn = pr.MainModule?.FileName;
                        if (fn != null) lock (_paths) _paths[n] = fn;
                        var d = pr.MainModule?.FileVersionInfo.FileDescription;
                        if (!string.IsNullOrWhiteSpace(d) && d.Length <= 40) { n = d.Trim(); if (fn != null) lock (_paths) _paths[n] = fn; }
                    }
                    catch { }
                }
                catch { n = c.name ?? ("PID " + pid); }
            }
            _names[pid] = (n, DateTime.UtcNow);
            return n;
        }
    }

    public string? PathOf(string name) { lock (_paths) return _paths.TryGetValue(name, out var p) ? p : null; }

    /// <summary>Returns the bytes seen since the last call.</summary>
    public Dictionary<string, (long d, long u)> Snapshot()
    {
        lock (_gate)
        {
            var copy = new Dictionary<string, (long d, long u)>(_window, StringComparer.OrdinalIgnoreCase);
            _window.Clear();
            if (++_snaps % 60 == 0)
            {
                var cut = DateTime.UtcNow.AddMinutes(-10);
                foreach (var k in _conns.Where(x => x.Value.Last < cut).Select(x => x.Key).ToList()) _conns.Remove(k);
            }
            return copy;
        }
    }

    /// <summary>LAN bytes (down, up) seen since the last call.</summary>
    public (long d, long u) TakeLan()
    {
        lock (_gate) { var r = (_lanD, _lanU); _lanD = _lanU = 0; return r; }
    }

    /// <summary>Remote connections seen this session, optionally only those active within a time window.</summary>
    public List<ConnInfo> Connections(TimeSpan? within)
    {
        var cut = within.HasValue ? DateTime.UtcNow - within.Value : DateTime.MinValue;
        var list = new List<ConnInfo>();
        lock (_gate)
            foreach (var (k, c) in _conns)
                if (c.Last >= cut) list.Add(new ConnInfo(k.app, k.ip, k.port, c.D, c.U, c.Last.ToLocalTime()));
        return list;
    }

    /// <summary>Host name of an address. Looked up in the background, the IP is shown until it arrives.</summary>
    public string HostOf(IPAddress ip)
    {
        lock (_hosts)
        {
            if (_hosts.TryGetValue(ip, out var h)) return h.Length > 0 ? h : ip.ToString();
            if (_dnsPending >= 16) return ip.ToString();
            _hosts[ip] = "";
            _dnsPending++;
        }
        Task.Run(async () =>
        {
            string name = "";
            try
            {
                var t = Dns.GetHostEntryAsync(ip);
                if (await Task.WhenAny(t, Task.Delay(3000)) == t) name = t.Result.HostName;
            }
            catch { }
            lock (_hosts) { _hosts[ip] = name; _dnsPending--; }
        });
        return ip.ToString();
    }

    public void Dispose()
    {
        try { _session?.Dispose(); } catch { }
    }
}
