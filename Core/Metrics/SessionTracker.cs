namespace SakuraHUD.Core.Metrics;

public readonly record struct SessionSummary(TimeSpan Duration, float AvgFps, float PeakTempC);

// Detects "a game was being played, and now it stopped" purely from the FPS
// signal we already have (no extra process-exit polling needed): a sustained
// stretch of zero presented frames means whatever was rendering is no longer
// doing so, whether it crashed, closed, or lost focus for good.
public sealed class SessionTracker
{
    private const int    ZeroFpsTicksToEnd  = 5;  // ticks of zero FPS before a session is considered over
    private const double MinSessionSeconds  = 30; // shorter than this is noise (e.g. briefly alt-tabbing through a DXGI app), not a "session"

    private DateTime _sessionStart;
    private int       _sampleCount;
    private long      _fpsSum;
    private float     _peakTempC;
    private int       _zeroStreak;
    private bool      _active;

    public SessionSummary? Update(HardwareMetrics m)
    {
        if (m.Fps > 0)
        {
            if (!_active)
            {
                _active      = true;
                _sessionStart = DateTime.UtcNow;
                _sampleCount  = 0;
                _fpsSum       = 0;
                _peakTempC    = 0;
            }
            _zeroStreak = 0;
            _sampleCount++;
            _fpsSum += m.Fps;
            _peakTempC = Math.Max(_peakTempC, Math.Max(m.CpuTempC, m.GpuTempC));
            return null;
        }

        if (!_active) return null;

        _zeroStreak++;
        if (_zeroStreak < ZeroFpsTicksToEnd) return null;

        _active = false;
        var duration = DateTime.UtcNow - _sessionStart;
        if (duration.TotalSeconds < MinSessionSeconds || _sampleCount == 0) return null;

        return new SessionSummary(duration, (float)_fpsSum / _sampleCount, _peakTempC);
    }
}
