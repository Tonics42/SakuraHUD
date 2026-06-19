using SakuraHUD.Core.Metrics;

namespace SakuraHUD.Core.Mascot;

public static class MascotStateEvaluator
{
    public static MascotState Evaluate(HardwareMetrics m)
    {
        float load = Math.Max(m.CpuPercent, m.GpuPercent);

        if (load >= 90f)                                         return MascotState.Panic;
        if (load >= 72f)                                         return MascotState.Hot;
        if (m.Fps > 0 && m.Fps < 30)                            return MascotState.Sad;
        if (m.Fps >= 120 && load < 55f)                         return MascotState.Excited;
        if (load < 42f && (m.Fps == 0 || m.Fps >= 60))         return MascotState.Chill;
        return MascotState.Normal;
    }
}
