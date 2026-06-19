using System.IO;
using System.Text.Json;

namespace SakuraHUD.Settings;

public static class SettingsService
{
    private static readonly string _path = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "SakuraHUD", "settings.json");

    private static readonly JsonSerializerOptions _opts =
        new() { WriteIndented = true };

    public static OverlaySettings Load()
    {
        try
        {
            if (File.Exists(_path))
            {
                var json = File.ReadAllText(_path);
                return JsonSerializer.Deserialize<OverlaySettings>(json, _opts)
                       ?? new OverlaySettings();
            }
        }
        catch { }
        return new OverlaySettings();
    }

    public static void Save(OverlaySettings settings)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
            File.WriteAllText(_path, JsonSerializer.Serialize(settings, _opts));
        }
        catch { }
    }
}
