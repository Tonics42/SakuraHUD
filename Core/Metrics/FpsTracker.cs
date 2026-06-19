using System.Collections.Concurrent;
using Microsoft.Diagnostics.Tracing;
using Microsoft.Diagnostics.Tracing.Session;

namespace SakuraHUD.Core.Metrics;

public sealed class FpsTracker : IDisposable
{
    // Microsoft-Windows-DXGI (DX11/12/DXGI swapchain presents)
    private static readonly Guid DxgiGuid = new("CA11C036-0102-4A2D-A6AD-F03CFED5D3C9");
    // Microsoft-Windows-D3D9 (DX9 presents)
    private static readonly Guid D3D9Guid = new("783ACA0A-790E-4D7F-8451-AA850511C6B9");

    private TraceEventSession?      _session;
    private Thread?                 _etw;
    private CancellationTokenSource _cts = new();

    // Accumulated Present events per process; swapped out every compute tick
    private readonly ConcurrentDictionary<int, int> _frames = new();
    private volatile int _fps;

    public int CurrentFps => _fps;

    public void Start()
    {
        try
        {
            _session = new TraceEventSession("SakuraHUD_FPS");
            _session.EnableProvider(DxgiGuid, TraceEventLevel.Informational, ulong.MaxValue);
            _session.EnableProvider(D3D9Guid, TraceEventLevel.Informational, ulong.MaxValue);

            _session.Source.Dynamic.All += OnEvent;

            // ProcessTrace blocks the calling thread; run it on a dedicated background thread.
            // An unhandled exception on any thread terminates the whole .NET process, so this
            // must not be allowed to throw — Dispose() unblocking Process() shouldn't normally
            // throw, but it's not worth the entire app dying if some edge case does.
            _etw = new Thread(() =>
            {
                try { _session.Source.Process(); }
                catch { /* session disposed/stopped — thread exits cleanly */ }
            })
            {
                IsBackground = true,
                Name = "SakuraHUD_ETW"
            };
            _etw.Start();

            _ = Task.Run(() => ComputeLoopAsync(_cts.Token));
        }
        catch
        {
            // ETW requires admin — FPS stays 0 and the overlay shows "---"
        }
    }

    private void OnEvent(TraceEvent evt)
    {
        // Both DXGI and D3D9 fire "Present_Start" / "Present" on each frame
        if (evt.EventName.StartsWith("Present", StringComparison.Ordinal))
            _frames.AddOrUpdate(evt.ProcessID, 1, static (_, c) => c + 1);
    }

    private async Task ComputeLoopAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try { await Task.Delay(1000, ct).ConfigureAwait(false); }
            catch (TaskCanceledException) { break; }

            int fgPid = GetForegroundPid();
            _fps = _frames.TryRemove(fgPid, out int count) ? count : 0;
            _frames.Clear(); // discard stale counts for background processes
        }
    }

    private static int GetForegroundPid()
    {
        IntPtr hwnd = NativeMethods.GetForegroundWindow();
        if (hwnd == IntPtr.Zero) return -1;
        NativeMethods.GetWindowThreadProcessId(hwnd, out uint pid);
        return (int)pid;
    }

    public void Dispose()
    {
        _cts.Cancel();
        _session?.Dispose(); // unblocks ProcessTrace on the ETW thread
        _cts.Dispose();
    }
}
