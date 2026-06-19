using SkiaSharp;
using SakuraHUD.Core.Mascot;
using SakuraHUD.Core.Metrics;
using SakuraHUD.Settings;

namespace SakuraHUD.Rendering;

public static class OverlayRenderer
{
    // Mascot area: top 59 % of the panel height — matches mugam.png's 499x615 aspect
    // ratio against the panel's available width, so the sprite fills the box on both
    // axes instead of being letterboxed on the sides.
    private const float MascotHeightFraction = 0.59f;
    private const float PanelPad             = 10f;

    // Resolving a typeface from the OS font system is comparatively expensive;
    // caching these avoids redoing that lookup on every frame at 60fps.
    private static readonly SKTypeface LabelTypeface = SKTypeface.FromFamilyName("Segoe UI", SKFontStyle.Normal);
    private static readonly SKTypeface ValueTypeface  = SKTypeface.FromFamilyName("Consolas", SKFontStyle.Bold);

    public static void Render(SKCanvas canvas, int w, int h,
        HardwareMetrics metrics, OverlaySettings settings, MascotState state,
        (string Text, int Step, int Total)? tutorial = null, bool isLocked = false,
        (SessionSummary Summary, float Alpha)? sessionCard = null)
    {
        canvas.Clear(SKColors.Transparent);

        // The window itself already resizes by Scale, so w/h-derived layout (mascot
        // area, etc.) adapts automatically. Only fixed-pixel constants below need
        // explicit scaling to keep panel padding/fonts/rows proportional.
        float s = settings.Scale > 0 ? settings.Scale : 1f;

        var (bg, border, text, dimText) = ThemeColors(settings.Theme);

        // ── Panel ─────────────────────────────────────────────────────────
        var rect = new SKRoundRect(new SKRect(1, 1, w - 1, h - 1), 12 * s, 12 * s);
        using var bgPaint     = new SKPaint { Color = bg, IsAntialias = true };
        using var borderPaint = new SKPaint
        {
            Color       = border,
            Style       = SKPaintStyle.Stroke,
            StrokeWidth = 1.5f * s,
            IsAntialias = true
        };
        canvas.DrawRoundRect(rect, bgPaint);
        canvas.DrawRoundRect(rect, borderPaint);

        // ── Mascot ────────────────────────────────────────────────────────
        float panelPad    = PanelPad * s;
        float mascotAreaH = h * MascotHeightFraction;
        float mascotCX    = w * 0.5f;
        float mascotCY    = panelPad + mascotAreaH * 0.5f;
        float availW      = w - panelPad * 2;

        var sprite = SpriteLoader.GetSprite();
        if (sprite != null)
            MascotRenderer.DrawWithSprite(canvas, mascotCX, mascotCY,
                                          availW, mascotAreaH, state, sprite, settings.HueShift, isLocked);

        // ── Metrics / first-run tutorial / session-end card ─────────────────
        float metricsY = panelPad + mascotAreaH + 6f * s;
        if (tutorial is { } t)
            DrawTutorialBubble(canvas, t, bg, border, text,
                panelPad, metricsY, w - panelPad * 2, h - metricsY - panelPad, s);
        else if (sessionCard is { } sc)
            DrawSessionCard(canvas, sc.Summary, sc.Alpha, bg, border, text,
                panelPad, metricsY, w - panelPad * 2, h - metricsY - panelPad, s);
        else
            DrawMetrics(canvas, metrics, text, dimText, 12f * s, metricsY, s);
    }

    // ── Session-end summary card ─────────────────────────────────────────────
    // Briefly takes over the metrics area when a game stops presenting frames,
    // then fades back to normal metrics — pure flavor, no extra permissions.
    private static void DrawSessionCard(SKCanvas canvas, SessionSummary summary, float alpha,
        SKColor bg, SKColor border, SKColor textColor,
        float x, float y, float w, float h, float scale)
    {
        byte a = (byte)(255 * alpha);
        var rect = new SKRoundRect(new SKRect(x, y, x + w, y + h), 8 * scale, 8 * scale);
        using var bgPaint = new SKPaint { Color = bg.WithAlpha((byte)(250 * alpha)), IsAntialias = true };
        using var borderPaint = new SKPaint
        {
            Color = border.WithAlpha(a), Style = SKPaintStyle.Stroke, StrokeWidth = 1.2f * scale, IsAntialias = true
        };
        canvas.DrawRoundRect(rect, bgPaint);
        canvas.DrawRoundRect(rect, borderPaint);

        using var font = new SKFont(LabelTypeface, 9.5f * scale);
        using var paint = new SKPaint { Color = textColor.WithAlpha(a), IsAntialias = true };

        string temp = summary.PeakTempC > 0 ? $"{summary.PeakTempC:F0}°C" : "---";
        string[] lines =
        {
            "Session ended~",
            $"{FormatDuration(summary.Duration)} · avg {summary.AvgFps:F0} FPS",
            $"peak {temp}"
        };

        float lineH = 13f * scale;
        float ty = y + 14f * scale;
        foreach (var line in lines)
        {
            canvas.DrawText(line, x + 8 * scale, ty, font, paint);
            ty += lineH;
        }
    }

    private static string FormatDuration(TimeSpan d)
    {
        if (d.TotalHours >= 1) return $"{(int)d.TotalHours}h {d.Minutes}m";
        if (d.TotalMinutes >= 1) return $"{(int)d.TotalMinutes}m";
        return $"{(int)d.TotalSeconds}s";
    }

    // ── First-run tutorial bubble ────────────────────────────────────────────
    // Temporarily takes over the metrics area on first launch to teach drag /
    // right-click / lock as in-universe mascot dialogue instead of a README.
    private static void DrawTutorialBubble(SKCanvas canvas,
        (string Text, int Step, int Total) tutorial,
        SKColor bg, SKColor border, SKColor textColor,
        float x, float y, float w, float h, float scale)
    {
        var rect = new SKRoundRect(new SKRect(x, y, x + w, y + h), 8 * scale, 8 * scale);
        using var bgPaint = new SKPaint { Color = bg.WithAlpha(250), IsAntialias = true };
        using var borderPaint = new SKPaint
        {
            Color = border, Style = SKPaintStyle.Stroke, StrokeWidth = 1.2f * scale, IsAntialias = true
        };
        canvas.DrawRoundRect(rect, bgPaint);

        // Small tail pointing up toward the mascot, so it reads as speech.
        using var tailPath = new SKPath();
        float tailCx = x + w * 0.5f;
        tailPath.MoveTo(tailCx - 5 * scale, y);
        tailPath.LineTo(tailCx + 5 * scale, y);
        tailPath.LineTo(tailCx, y - 6 * scale);
        tailPath.Close();
        canvas.DrawPath(tailPath, bgPaint);

        canvas.DrawRoundRect(rect, borderPaint);

        using var font = new SKFont(LabelTypeface, 9.5f * scale);
        using var paint = new SKPaint { Color = textColor, IsAntialias = true };

        float lineH = 13f * scale;
        float ty = y + 14f * scale;
        foreach (var line in tutorial.Text.Split('\n'))
        {
            canvas.DrawText(line, x + 8 * scale, ty, font, paint);
            ty += lineH;
        }

        // Step dots
        float dotR = 2.2f * scale, dotGap = 7f * scale;
        float dotsY = y + h - 8f * scale;
        float dotsStartX = tailCx - (tutorial.Total - 1) * dotGap * 0.5f;
        for (int i = 0; i < tutorial.Total; i++)
        {
            using var dotPaint = new SKPaint
            {
                Color = i == tutorial.Step ? textColor : textColor.WithAlpha(80),
                IsAntialias = true
            };
            canvas.DrawCircle(dotsStartX + i * dotGap, dotsY, dotR, dotPaint);
        }
    }

    private static void DrawMetrics(SKCanvas canvas, HardwareMetrics m,
        SKColor text, SKColor dim, float x, float y, float scale)
    {
        using var labelF  = new SKFont(LabelTypeface, 10f * scale);
        using var valF    = new SKFont(ValueTypeface, 14f * scale);

        using var labelP = new SKPaint { Color = dim,  IsAntialias = true };
        using var valP   = new SKPaint { Color = text, IsAntialias = true };

        float rowH = 21f * scale;

        MetricRow(canvas, "FPS",
            m.Fps > 0 ? m.Fps.ToString() : "---",
            FpsColor(m.Fps), null, SKColors.Transparent,
            x, y, labelF, valF, labelP, valP, scale);

        MetricRow(canvas, "CPU",
            $"{m.CpuPercent:F0}%",
            LoadColor(m.CpuPercent),
            m.CpuTempC > 0 ? $"{m.CpuTempC:F0}°C" : null, TempColor(m.CpuTempC),
            x, y + rowH, labelF, valF, labelP, valP, scale);

        MetricRow(canvas, "GPU",
            $"{m.GpuPercent:F0}%",
            LoadColor(m.GpuPercent),
            m.GpuTempC > 0 ? $"{m.GpuTempC:F0}°C" : null, TempColor(m.GpuTempC),
            x, y + rowH * 2, labelF, valF, labelP, valP, scale);

        string ram = m.RamTotalGb > 0
            ? $"{m.RamUsedGb:F1}/{m.RamTotalGb:F0}G"
            : "---";
        MetricRow(canvas, "RAM", ram, text, null, SKColors.Transparent,
            x, y + rowH * 3, labelF, valF, labelP, valP, scale);
    }

    private static void MetricRow(SKCanvas canvas,
        string label, string value, SKColor valueColor,
        string? sub, SKColor subColor,
        float x, float y, SKFont labelF, SKFont valF,
        SKPaint labelP, SKPaint baseValP, float scale)
    {
        // Label
        canvas.DrawText(label, x, y, labelF, labelP);

        // Value
        using var vp = new SKPaint { Color = valueColor, IsAntialias = true };
        canvas.DrawText(value, x + 32 * scale, y, valF, vp);

        // Optional sub (e.g. temperature)
        if (sub != null)
        {
            using var sp = new SKPaint { Color = subColor, IsAntialias = true };
            using var subF = new SKFont(valF.Typeface, 10f * scale);
            canvas.DrawText(sub, x + (32 + 46) * scale, y, subF, sp);
        }
    }

    // ── Color thresholds ──────────────────────────────────────────────────────
    private static SKColor FpsColor(int fps) => fps switch
    {
        >= 120 => new SKColor(0x4D, 0xFF, 0x91),
        >= 60  => new SKColor(0xFF, 0xD2, 0x4D),
        >= 30  => new SKColor(0xFF, 0x8C, 0x4D),
        > 0    => new SKColor(0xFF, 0x4D, 0x6B),
        _      => new SKColor(0xAA, 0xAA, 0xAA)
    };

    private static SKColor LoadColor(float pct) => pct switch
    {
        < 50  => new SKColor(0x4D, 0xFF, 0x91),
        < 75  => new SKColor(0xFF, 0xD2, 0x4D),
        < 90  => new SKColor(0xFF, 0x8C, 0x4D),
        _     => new SKColor(0xFF, 0x4D, 0x6B)
    };

    private static SKColor TempColor(float c) => c switch
    {
        <= 0  => new SKColor(0xAA, 0xAA, 0xAA),
        < 60  => new SKColor(0x4D, 0xFF, 0x91),
        < 75  => new SKColor(0xFF, 0xD2, 0x4D),
        < 85  => new SKColor(0xFF, 0x8C, 0x4D),
        _     => new SKColor(0xFF, 0x4D, 0x6B)
    };

    // ── Theme colors ──────────────────────────────────────────────────────────
    private static (SKColor bg, SKColor border, SKColor text, SKColor dim) ThemeColors(string theme)
    {
        return theme switch
        {
            "oni"  => (new SKColor(0x02, 0x04, 0x12, 248),
                       new SKColor(0x00, 0xFF, 0xE0, 100),
                       new SKColor(0x00, 0xFF, 0xE0),
                       new SKColor(0x00, 0xFF, 0xE0, 100)),

            "term" => (new SKColor(0x00, 0x05, 0x0C, 251),
                       new SKColor(0x00, 0xC8, 0xFF, 76),
                       new SKColor(0x00, 0xC8, 0xFF),
                       new SKColor(0x00, 0xC8, 0xFF, 100)),

            _      => (new SKColor(0x0C, 0x06, 0x16, 235),   // sakura (default)
                       new SKColor(0xFF, 0x6B, 0x9D, 128),
                       new SKColor(0xFF, 0xB3, 0xD1),
                       new SKColor(0xFF, 0xB3, 0xD1, 100))
        };
    }
}
