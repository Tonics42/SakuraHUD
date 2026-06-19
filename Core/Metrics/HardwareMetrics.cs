namespace SakuraHUD.Core.Metrics;

public readonly record struct HardwareMetrics(
    int   Fps,
    float CpuPercent,
    float GpuPercent,
    float RamUsedGb,
    float RamTotalGb,
    float CpuTempC,
    float GpuTempC)
{
    public static readonly HardwareMetrics Empty = new(0, 0f, 0f, 0f, 0f, 0f, 0f);
}
