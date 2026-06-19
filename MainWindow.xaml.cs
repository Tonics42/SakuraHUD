using System.Diagnostics;
using System.Drawing;
using System.Windows;
using System.Windows.Forms;
using System.Windows.Interop;
using System.Windows.Media;
using SkiaSharp;
using SkiaSharp.Views.WPF;
using SakuraHUD.Core.Mascot;
using SakuraHUD.Core.Metrics;
using SakuraHUD.Core.Tutorial;
using SakuraHUD.Rendering;
using SakuraHUD.Settings;
using Application = System.Windows.Application;
using MessageBox  = System.Windows.MessageBox;

namespace SakuraHUD;

public partial class MainWindow : Window
{
    // Base panel size at Scale = 1.0; actual Width/Height = base * settings.Scale
    private const double BaseWidth  = 150;
    private const double BaseHeight = 272;

    private readonly OverlaySettings    _settings;
    private readonly MetricsCollector   _collector;
    private readonly NotifyIcon         _tray;
    private readonly TutorialController    _tutorial = new();
    private readonly SessionCardController _sessionCard = new();
    private ToolStripMenuItem?          _trayLockItem;
    private bool _isLocked;

    public MainWindow(OverlaySettings settings)
    {
        InitializeComponent();

        _settings  = settings;
        _collector = new MetricsCollector();

        Left   = settings.PosX;
        Top    = settings.PosY;
        Width  = BaseWidth  * settings.Scale;
        Height = BaseHeight * settings.Scale;

        _tray = BuildTray();

        Loaded += OnLoaded;
        Closing += OnClosing;
    }

    // Caps the render rate to ~60fps regardless of the display's native refresh.
    // CompositionTarget.Rendering fires once per compositor pass — uncapped, that
    // tracks the monitor's full refresh rate (confirmed 143Hz in testing), so a
    // 240Hz+ gaming monitor would pay proportionally more CPU for this decorative
    // overlay. 60fps is already indistinguishable for content with second-scale
    // animation periods (sway, blink, particles).
    private const double TargetFrameSeconds = 1.0 / 60.0;
    private readonly Stopwatch _frameClock = Stopwatch.StartNew();
    private double _lastRenderSeconds;

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        ApplyClickThrough(_isLocked);
        _collector.Start();
        if (!_settings.HasSeenTutorial) _tutorial.Start();
        CompositionTarget.Rendering += OnRendering;
    }

    private void OnRendering(object? sender, EventArgs e)
    {
        double now = _frameClock.Elapsed.TotalSeconds;
        if (now - _lastRenderSeconds < TargetFrameSeconds) return;
        _lastRenderSeconds = now;
        SkElement.InvalidateVisual();
    }

    private void OnClosing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        CompositionTarget.Rendering -= OnRendering;
        _collector.Stop();
        _settings.PosX = (int)Left;
        _settings.PosY = (int)Top;
        SettingsService.Save(_settings);
        _tray.Visible = false;
        _tray.Dispose();
    }

    // ── Rendering ─────────────────────────────────────────────────────────────
    private void SkElement_PaintSurface(object sender, SkiaSharp.Views.Desktop.SKPaintSurfaceEventArgs e)
    {
        var metrics  = _collector.Latest;
        var state    = MascotStateEvaluator.Evaluate(metrics);
        var tutorial = _tutorial.Tick();
        if (_tutorial.ConsumeJustCompleted())
        {
            _settings.HasSeenTutorial = true;
            SettingsService.Save(_settings);
        }

        if (_collector.ConsumePendingSummary() is { } summary)
            _sessionCard.Show(summary);
        var sessionCard = _sessionCard.Tick();

        OverlayRenderer.Render(e.Surface.Canvas, e.Info.Width, e.Info.Height,
                               metrics, _settings, state, tutorial, _isLocked, sessionCard);
    }

    // ── Drag ──────────────────────────────────────────────────────────────────
    private void Window_MouseLeftButtonDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        _tutorial.NotifyDrag();
        if (!_isLocked) DragMove();
    }

    // ── Tray ──────────────────────────────────────────────────────────────────
    private NotifyIcon BuildTray()
    {
        System.Drawing.Icon? icon = null;
        try
        {
            var stream = Application.GetResourceStream(
                new Uri("pack://application:,,,/Resources/app_icon.ico"))?.Stream;
            if (stream != null) icon = new System.Drawing.Icon(stream);
        }
        catch { }

        var menu = new ContextMenuStrip();
        _trayLockItem = new ToolStripMenuItem(LockLabel());
        _trayLockItem.Click += (_, _) => ToggleLock();

        menu.Items.Add(_trayLockItem);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Exit", null, (_, _) =>
        {
            _tray.Visible = false;
            Application.Current.Shutdown();
        });

        var ni = new NotifyIcon
        {
            Text             = "SakuraHUD",
            Icon             = icon ?? SystemIcons.Application,
            Visible          = true,
            ContextMenuStrip = menu
        };
        ni.DoubleClick += (_, _) =>
        {
            WindowState = WindowState.Normal;
            Activate();
        };
        return ni;
    }

    private void ToggleLock()
    {
        _isLocked = !_isLocked;
        if (_trayLockItem != null) _trayLockItem.Text = LockLabel();
        ApplyClickThrough(_isLocked);
    }

    private string LockLabel() =>
        _isLocked ? "🔓  Unlock overlay" : "🔒  Lock overlay (click-through)";

    // ── Overlay quick-settings menu (right-click the panel itself) ─────────────
    private void SkElement_MouseRightButtonUp(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        _tutorial.NotifyRightClick();
        // Showing the popup synchronously inside the same mouse-up message that
        // triggered it can cause it to immediately dismiss itself; defer one tick.
        var screenPoint = PointToScreen(e.GetPosition(this));
        Dispatcher.BeginInvoke(() =>
        {
            var menu = BuildOverlayMenu();
            menu.Show(new System.Drawing.Point((int)screenPoint.X, (int)screenPoint.Y));
        });
    }

    private ContextMenuStrip BuildOverlayMenu()
    {
        var menu = new ContextMenuStrip();

        var theme = new ToolStripMenuItem("Theme");
        theme.DropDownItems.Add(ThemeItem("🌸 Sakura Dream", "sakura"));
        theme.DropDownItems.Add(ThemeItem("🤖 Cyber Oni", "oni"));
        theme.DropDownItems.Add(ThemeItem("💻 Yuru Terminal", "term"));
        menu.Items.Add(theme);

        var size = new ToolStripMenuItem("Size");
        size.DropDownItems.Add(ScaleItem("80%", 0.8f));
        size.DropDownItems.Add(ScaleItem("100%", 1.0f));
        size.DropDownItems.Add(ScaleItem("125%", 1.25f));
        size.DropDownItems.Add(ScaleItem("150%", 1.5f));
        menu.Items.Add(size);

        var color = new ToolStripMenuItem("Color");
        color.DropDownItems.Add(HueItem("💗 Original", 0f));
        color.DropDownItems.Add(HueItem("🧡 Golden Blonde", 50f));
        color.DropDownItems.Add(HueItem("💚 Mint Bloom", -50f));
        color.DropDownItems.Add(HueItem("💙 Icy Frost", -150f));
        menu.Items.Add(color);

        menu.Items.Add(new ToolStripSeparator());

        var lockItem = new ToolStripMenuItem(LockLabel());
        lockItem.Click += (_, _) => ToggleLock();
        menu.Items.Add(lockItem);

        menu.Items.Add("Exit", null, (_, _) =>
        {
            _tray.Visible = false;
            Application.Current.Shutdown();
        });

        return menu;
    }

    private ToolStripMenuItem ThemeItem(string label, string theme)
    {
        var item = new ToolStripMenuItem(label) { Checked = _settings.Theme == theme };
        item.Click += (_, _) => SetTheme(theme);
        return item;
    }

    private ToolStripMenuItem ScaleItem(string label, float scale)
    {
        var item = new ToolStripMenuItem(label) { Checked = Math.Abs(_settings.Scale - scale) < 0.001f };
        item.Click += (_, _) => SetScale(scale);
        return item;
    }

    private ToolStripMenuItem HueItem(string label, float degrees)
    {
        var item = new ToolStripMenuItem(label) { Checked = Math.Abs(_settings.HueShift - degrees) < 0.001f };
        item.Click += (_, _) => SetHue(degrees);
        return item;
    }

    private void SetTheme(string theme)
    {
        _settings.Theme = theme;
        SettingsService.Save(_settings);
        SkElement.InvalidateVisual();
    }

    private void SetHue(float degrees)
    {
        _settings.HueShift = degrees;
        SettingsService.Save(_settings);
        SkElement.InvalidateVisual();
    }

    private void SetScale(float scale)
    {
        _settings.Scale = scale;
        SettingsService.Save(_settings);
        Width  = BaseWidth  * scale;
        Height = BaseHeight * scale;
        SkElement.InvalidateVisual();
    }

    // ── Win32 click-through ───────────────────────────────────────────────────
    private void ApplyClickThrough(bool enable)
    {
        var hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd == IntPtr.Zero) return;

        int cur = NativeMethods.GetWindowLong(hwnd, NativeMethods.GWL_EXSTYLE);
        int next = enable
            ? cur  |  (NativeMethods.WS_EX_TRANSPARENT | NativeMethods.WS_EX_LAYERED)
            : cur  & ~NativeMethods.WS_EX_TRANSPARENT;
        NativeMethods.SetWindowLong(hwnd, NativeMethods.GWL_EXSTYLE, next);
    }
}
