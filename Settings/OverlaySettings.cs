namespace SakuraHUD.Settings;

public sealed class OverlaySettings
{
    // Position (top-left corner of the overlay window)
    public int    PosX   { get; set; } = 40;
    public int    PosY   { get; set; } = 40;

    // "sakura" | "oni" | "term"
    public string Theme  { get; set; } = "sakura";

    // 1.0 = default size (150×272 px)
    public float  Scale  { get; set; } = 1.0f;

    public bool   HasSeenTutorial { get; set; } = false;

    // Hue rotation in degrees applied to the mascot sprite; 0 = original colors.
    public float  HueShift { get; set; } = 0f;
}
