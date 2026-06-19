using System.Diagnostics;

namespace SakuraHUD.Core.Metrics;

public sealed class MetricsCollector : IDisposable
{
    private HardwareMetrics _latest = HardwareMetrics.Empty;
    private readonly object _lck = new();
    public HardwareMetrics Latest { get { lock (_lck) return _latest; } }

    private CancellationTokenSource _cts = new();
    private Task? _task;

    // GPU sampling: poll every 3rd tick to reduce PerformanceCounter overhead
    private Dictionary<string, PerformanceCounter> _gpuCounters = new();
    private int  _tickCount;
    private float _lastGpuPct;

    private PerformanceCounter? _cpuCounter;
    private readonly FpsTracker _fps = new();

    // Temps sampled every 3rd tick alongside GPU%, since sensor reads are pricier
    private readonly TemperatureSensor _temp = new();
    private float _lastCpuTemp, _lastGpuTemp;

    private readonly SessionTracker _session = new();
    private SessionSummary? _pendingSummary;
    private readonly object _summaryLock = new();

    public SessionSummary? ConsumePendingSummary()
    {
        lock (_summaryLock)
        {
            var s = _pendingSummary;
            _pendingSummary = null;
            return s;
        }
    }

    public void Start()
    {
        if (_task is { IsCompleted: false }) return;
        _cts = new CancellationTokenSource();

        _fps.Start();
        _temp.Start();

        try
        {
            _cpuCounter = new PerformanceCounter("Processor", "% Processor Time", "_Total", readOnly: true);
            _cpuCounter.NextValue(); // warm-up
        }
        catch
        {
            // Perf counters can be disabled/corrupted on some systems (common on
            // "debloated" Windows installs) — CPU% just stays 0 instead of crashing.
            _cpuCounter = null;
        }

        BuildGpuCounters();

        _task = PollAsync(_cts.Token);
    }

    public void Stop() => _cts.Cancel();

    private async Task PollAsync(CancellationToken ct)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(2));
        try
        {
            while (await timer.WaitForNextTickAsync(ct))
            {
                try
                {
                    var m = Collect();
                    lock (_lck) _latest = m;
                    var summary = _session.Update(m);
                    if (summary is { } s) lock (_summaryLock) _pendingSummary = s;
                }
                catch { /* retry next tick */ }
            }
        }
        catch (OperationCanceledException) { }
    }

    private HardwareMetrics Collect()
    {
        float cpu = _cpuCounter?.NextValue() ?? 0f;

        if (++_tickCount % 3 == 0)
        {
            _lastGpuPct = SampleGpu();
            (_lastCpuTemp, _lastGpuTemp) = _temp.Read();
        }
        float gpu = _lastGpuPct;

        var (used, total) = GetRam();

        return new HardwareMetrics(_fps.CurrentFps, cpu, gpu, used, total, _lastCpuTemp, _lastGpuTemp);
    }

    // ── GPU via "GPU Engine" perf counters (Windows 10 1903+) ────────────────
    private void BuildGpuCounters()
    {
        _gpuCounters.Clear();
        try
        {
            var cat = new PerformanceCounterCategory("GPU Engine");
            foreach (string inst in cat.GetInstanceNames())
            {
                if (!inst.Contains("engtype_3D", StringComparison.OrdinalIgnoreCase)) continue;
                try
                {
                    var pc = new PerformanceCounter("GPU Engine", "Utilization Percentage", inst, readOnly: true);
                    pc.NextValue(); // warm-up
                    _gpuCounters[inst] = pc;
                }
                catch { }
            }
        }
        catch { }
    }

    private float SampleGpu()
    {
        if (_gpuCounters.Count == 0) return 0f;
        float max = 0f;
        foreach (var pc in _gpuCounters.Values)
        {
            try { max = Math.Max(max, pc.NextValue()); }
            catch { }
        }
        return Math.Min(100f, max);
    }

    // ── RAM via GlobalMemoryStatusEx ──────────────────────────────────────────
    private static (float used, float total) GetRam()
    {
        var s = NativeMethods.MemoryStatusEx.Create();
        if (!NativeMethods.GlobalMemoryStatusEx(ref s)) return (0f, 0f);
        float total = s.ullTotalPhys / (1024f * 1024 * 1024);
        float avail = s.ullAvailPhys / (1024f * 1024 * 1024);
        return (total - avail, total);
    }

    public void Dispose()
    {
        Stop();
        _fps.Dispose();
        _temp.Dispose();
        _cpuCounter?.Dispose();
        foreach (var pc in _gpuCounters.Values) pc.Dispose();
        _gpuCounters.Clear();
        _cts.Dispose();
    }
}
