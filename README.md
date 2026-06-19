# SakuraHUD 🌸

**A reactive chibi mascot overlay that watches your FPS, CPU, GPU, and temperatures while you game.**

SakuraHUD is a standalone Windows desktop overlay — not a DLL injection. It's a tiny gaming HUD with a personality: a chibi mascot whose mood actually reacts to what your system is doing, sitting on top of system metrics you'd otherwise need three separate tools to see.

Built with .NET 8, WPF, and SkiaSharp.

---

## 📸 Screenshots

<!-- TODO: replace with real screenshots before publishing -->
![Sakura Dream theme](docs/screenshots/sakura-theme.png)
![Cyber Oni theme](docs/screenshots/oni-theme.png)
![Mascot mood states](docs/screenshots/mascot-states.png)
![Right-click quick-settings menu](docs/screenshots/quick-settings-menu.png)

---

## ✨ Features

- **Live metrics** — FPS, CPU%, GPU%, RAM, and CPU/GPU temperatures
- **Reactive mascot** — six mood states (Chill, Normal, Hot, Panic, Sad, Excited) with particle effects, idle sway/blink animation, and a glow that responds to system load
- **Full customization** — three themes (Sakura Dream, Cyber Oni, Yuru Terminal), four size presets, and four hue-rotation recolors, all from a right-click menu on the overlay itself
- **Click-through lock** — toggle click-through so the overlay never blocks your mouse during gameplay; a small lock badge tells you at a glance which mode you're in
- **Session summaries** — a short recap card appears after a gaming session ends: duration, average FPS, peak temperature
- **Zero-guide onboarding** — the mascot teaches drag / right-click / lock herself on first launch, reacting early if you try the action yourself — no README required for end users
- **Persistent settings** — position, theme, scale, and color all survive restarts

---

## 🚀 Installation

Grab the latest **self-contained release** from the [Releases](../../releases) page (or [itch.io](https://itch.io)), unzip, and run `SakuraHUD.exe`.

- No .NET runtime install required — the release build bundles its own runtime.
- Windows will prompt for **administrator elevation** on launch. This is required for the FPS tracker (ETW) and CPU temperature sensor — the same elevation requirement as tools like MSI Afterburner or RivaTuner Statistics Server. See [Anti-Cheat Philosophy](#️-anti-cheat-philosophy) below for why this doesn't compromise game safety.
- Right-click the overlay panel for the quick-settings menu (theme, size, color, lock, exit). Right-click the tray icon for lock/exit too.

---

## 🛠️ Building from Source

**Prerequisites:**
- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) (the SDK, not just the runtime)
- Windows 10/11 (this project is Windows-only — WPF, Win32 P/Invoke, ETW)
- Visual Studio 2022 (optional — the `dotnet` CLI is sufficient)

**Clone and build:**

```bash
git clone https://github.com/<your-username>/SakuraHUD.git
cd SakuraHUD
dotnet build -c Release
```

The compiled exe lands at `bin\Release\net8.0-windows\SakuraHUD.exe`. NuGet dependencies (SkiaSharp, LibreHardwareMonitorLib, Microsoft.Diagnostics.Tracing.TraceEvent) restore automatically on first build.

**Running/debugging:** `app.manifest` requests `requireAdministrator`, so every launch — including `dotnet run` or F5 in Visual Studio — triggers a UAC prompt. This is expected.

**Producing a self-contained release build** (no .NET runtime required on the target machine, matching the official releases):

```bash
dotnet publish -c Release -r win-x64 --self-contained true
```

Output lands in `bin\Release\net8.0-windows\win-x64\publish\`.

### Project layout

```
Core/
├── Mascot/      — mood-state enum + the load/FPS thresholds that drive it
├── Metrics/     — CPU/GPU/RAM/temp collection, FPS via ETW, session tracking
├── Tutorial/    — first-run onboarding state machine
└── Win32/       — P/Invoke declarations (window styles, foreground window, memory status)
Rendering/
├── SpriteLoader.cs      — sprite loading + background removal
├── MascotRenderer.cs    — mascot sprite, glow, particles, blink, lock badge
└── OverlayRenderer.cs   — panel layout, metrics, tutorial/session cards
Settings/        — JSON-persisted overlay settings (theme, scale, hue, position)
```

---

## 🛡️ Anti-Cheat Philosophy

SakuraHUD is built to be safe to run alongside anti-cheat-protected games, by construction rather than by promise:

- **No DLL injection, ever.** SakuraHUD is a standalone, click-through Win32 window rendered with SkiaSharp. It never attaches to, hooks, or writes into any other process's memory — including the game's.
- **FPS via ETW, not hooking.** Frame counts come from [Event Tracing for Windows](https://learn.microsoft.com/en-us/windows/win32/etw/event-tracing-portal) — the same system-level, passive diagnostic mechanism Windows itself exposes, and the same approach tools like Intel's PresentMon use. SakuraHUD subscribes to `Present` events from the `Microsoft-Windows-DXGI` and `Microsoft-Windows-D3D9` providers; it observes, it doesn't intercept.
- **Hardware sensors via vendor APIs.** CPU/GPU temperatures are read through [LibreHardwareMonitorLib](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor), which talks to vendor driver interfaces (e.g. NVAPI, WinRing0) directly — the same category of access used by RTSS and MSI Afterburner.
- **Why admin is required.** Both ETW session creation and CPU MSR temperature reads require elevated privileges on Windows. That's a Windows security boundary, not something SakuraHUD chooses to need — and it's why the app requests `requireAdministrator` rather than trying to work around it.

No third-party tool can make an absolute guarantee against every anti-cheat heuristic on every game, since that's ultimately each anti-cheat vendor's call to make — but SakuraHUD's architecture has nothing in common with the injection/hooking techniques anti-cheat systems are actually designed to catch.

---

## 📄 License

*Not yet chosen.* This repository doesn't have a license file yet — until one is added, default copyright applies and the usual GitHub viewing/forking norms aside, others don't have explicit legal permission to reuse this code. If you're reading this as a contributor: ping the maintainer, or see [choosealicense.com](https://choosealicense.com/) for picking one (MIT is a common choice for small hobby tools like this).

---

## 🌸 Acknowledgements

Built with [SkiaSharp](https://github.com/mono/SkiaSharp), [LibreHardwareMonitor](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor), and [Microsoft.Diagnostics.Tracing.TraceEvent](https://github.com/microsoft/perfview).
