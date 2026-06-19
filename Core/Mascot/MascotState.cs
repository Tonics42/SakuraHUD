namespace SakuraHUD.Core.Mascot;

public enum MascotState
{
    Chill,    // cool & low load
    Normal,   // stable
    Hot,      // warming up (GPU/CPU getting warm)
    Panic,    // overheating / critical load
    Sad,      // very low FPS
    Excited   // high FPS + cool temps
}
