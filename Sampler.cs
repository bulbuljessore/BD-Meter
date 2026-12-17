using System.Net.NetworkInformation;

namespace BDMeter;

/// <summary>Reads Windows network interface counters once per second.</summary>
public sealed class Sampler : IDisposable
{
    public const int HistoryCap = 180;

    readonly System.Windows.Forms.Timer _timer = new() { Interval = 1000 };
    readonly Settings _settings;
    Dictionary<string, (long rx, long tx)> _last = new();
    DateTime _lastTime;
    string _lastAdapterSetting = "";

    public event Action<long, long>? Tick;   // bytes down, bytes up in this interval

    public double Down { get; private set; }
    public double Up { get; private set; }
    public long SessionDown { get; private set; }
    public long SessionUp { get; private set; }
    public long MeteredDown { get; private set; }
    public long MeteredUp { get; private set; }
    public List<double> DownHistory { get; } = new();
    public List<double> UpHistory { get; } = new();

    public Sampler(Settings settings)
    {
        _settings = settings;
        _timer.Tick += (_, _) => Sample();
    }

    public void Start() { Sample(); _timer.Start(); }

    public static List<NetworkInterface> Candidates()
    {
        return NetworkInterface.GetAllNetworkInterfaces()
            .Where(n => n.OperationalStatus == OperationalStatus.Up
                     && n.NetworkInterfaceType != NetworkInterfaceType.Loopback
                     && n.NetworkInterfaceType != NetworkInterfaceType.Tunnel)
            .ToList();
    }

    internal static bool IsVirtual(NetworkInterface n)
    {
        var d = (n.Description + " " + n.Name).ToLowerInvariant();
        return d.Contains("virtual") || d.Contains("vmware") || d.Contains("hyper-v")
            || d.Contains("vethernet") || d.Contains("bluetooth") || d.Contains("pseudo")
            || d.Contains("loopback") || d.Contains("wan miniport");
    }

    void Sample()
    {
        var now = DateTime.UtcNow;
        var cur = new Dictionary<string, (long rx, long tx)>();
        var counted = new HashSet<string>();
        string meterId = _settings.LimitAdapter;
        try
        {
            foreach (var n in Candidates())
            {
                bool pick = _settings.Adapter == "All" ? !IsVirtual(n) : n.Id == _settings.Adapter;
                bool meter = meterId != "All" && n.Id == meterId;
                if (!pick && !meter) continue;
                var s = n.GetIPStatistics();
                cur[n.Id] = (s.BytesReceived, s.BytesSent);
                if (pick) counted.Add(n.Id);
            }
        }
        catch { }

        long dRx = 0, dTx = 0, mRx = 0, mTx = 0;
        string key = _settings.Adapter + "|" + meterId;
        if (_lastAdapterSetting == key)
        {
            foreach (var (id, c) in cur)
            {
                if (!_last.TryGetValue(id, out var p)) continue;
                long rx = c.rx >= p.rx ? c.rx - p.rx : 0, tx = c.tx >= p.tx ? c.tx - p.tx : 0;
                if (counted.Contains(id)) { dRx += rx; dTx += tx; }
                if (id == meterId) { mRx += rx; mTx += tx; }
            }
        }
        double secs = _lastTime == default ? 1 : Math.Max(0.2, (now - _lastTime).TotalSeconds);
        _last = cur;
        _lastTime = now;
        _lastAdapterSetting = key;
        MeteredDown = mRx; MeteredUp = mTx;

        Down = dRx / secs;
        Up = dTx / secs;
        SessionDown += dRx;
        SessionUp += dTx;

        DownHistory.Add(Down); UpHistory.Add(Up);
        if (DownHistory.Count > HistoryCap) { DownHistory.RemoveAt(0); UpHistory.RemoveAt(0); }

        Tick?.Invoke(dRx, dTx);
    }

    public void Dispose() => _timer.Dispose();
}
