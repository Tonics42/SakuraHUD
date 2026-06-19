using LibreHardwareMonitor.Hardware;

namespace SakuraHUD.Core.Metrics;

public sealed class TemperatureSensor : IDisposable
{
    private Computer? _computer;
    private bool      _available;

    public void Start()
    {
        try
        {
            _computer = new Computer { IsCpuEnabled = true, IsGpuEnabled = true };
            _computer.Open();
            _available = true;
        }
        catch
        {
            // Requires admin / vendor driver access — temps stay "---"
            _available = false;
        }
    }

    public (float cpuTempC, float gpuTempC) Read()
    {
        if (!_available || _computer == null) return (0f, 0f);

        float cpu = 0f, gpu = 0f;
        try
        {
            foreach (var hardware in _computer.Hardware)
            {
                hardware.Update();

                if (hardware.HardwareType == HardwareType.Cpu)
                    cpu = BestTemperature(hardware, cpu, "Package", "Tdie", "Tctl");
                else if (hardware.HardwareType is HardwareType.GpuNvidia
                                               or HardwareType.GpuAmd
                                               or HardwareType.GpuIntel)
                    gpu = BestTemperature(hardware, gpu, "Core", "Hot Spot");
            }
        }
        catch
        {
            // transient sensor read failure
        }

        return (cpu, gpu);
    }

    // Prefer a sensor whose name matches one of the given hints (e.g. "Package" for CPU,
    // "Core" for GPU); fall back to the first temperature sensor found.
    private static float BestTemperature(IHardware hardware, float current, params string[] nameHints)
    {
        float best = 0f;
        bool  foundPreferred = false;

        foreach (var sensor in hardware.Sensors)
        {
            if (sensor.SensorType != SensorType.Temperature || sensor.Value is not float v) continue;

            if (!foundPreferred && Array.Exists(nameHints, h => sensor.Name.Contains(h, StringComparison.OrdinalIgnoreCase)))
            {
                best = v;
                foundPreferred = true;
            }
            else if (best == 0f)
            {
                best = v;
            }
        }

        return foundPreferred || best > 0f ? best : current;
    }

    public void Dispose()
    {
        try { _computer?.Close(); } catch { }
    }
}
