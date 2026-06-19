using SkiaSharp;
using SakuraHUD.Core.Mascot;

namespace SakuraHUD.Rendering;

public static class MascotRenderer
{
    private static readonly SKTypeface ZzzTypeface = SKTypeface.FromFamilyName("Arial", SKFontStyle.Italic);

    // Luminance-preserving hue rotation (the same matrix the CSS hue-rotate()
    // filter uses) — rotates every pixel's hue by the given angle while leaving
    // overall brightness alone. Applies uniformly across the sprite, so skin tone
    // shifts along with hair/eyes; preset angles in the menu are chosen to keep
    // that shift looking plausible rather than picking arbitrary degrees.
    private static SKColorFilter CreateHueRotationFilter(float degrees)
    {
        double rad  = degrees * Math.PI / 180.0;
        double cosA = Math.Cos(rad);
        double sinA = Math.Sin(rad);

        float[] matrix =
        {
            (float)(0.213 + cosA * 0.787 - sinA * 0.213), (float)(0.715 - cosA * 0.715 - sinA * 0.715), (float)(0.072 - cosA * 0.072 + sinA * 0.928), 0, 0,
            (float)(0.213 - cosA * 0.213 + sinA * 0.143), (float)(0.715 + cosA * 0.285 + sinA * 0.140), (float)(0.072 - cosA * 0.072 - sinA * 0.283), 0, 0,
            (float)(0.213 - cosA * 0.213 - sinA * 0.787), (float)(0.715 - cosA * 0.715 + sinA * 0.715), (float)(0.072 + cosA * 0.928 + sinA * 0.072), 0, 0,
            0, 0, 0, 1, 0
        };
        return SKColorFilter.CreateColorMatrix(matrix);
    }


    // ── Sprite-based entry point ──────────────────────────────────────────────
    // availW / availH = pixel budget for the mascot area.
    // Draws glow → sprite → particles.
    public static void DrawWithSprite(SKCanvas canvas, float cx, float cy,
        float availW, float availH, MascotState state, SKBitmap sprite,
        float hueShiftDegrees = 0f, bool isLocked = false)
    {
        // Scale sprite to fit, keeping aspect ratio
        float scaleX = availW / sprite.Width;
        float scaleY = availH / sprite.Height;
        float s      = Math.Min(scaleX, scaleY) * 0.88f;   // 88 % to leave glow room

        float dw  = sprite.Width  * s;
        float dh  = sprite.Height * s;
        float left = cx - dw * 0.5f;
        float top  = cy - dh * 0.5f;
        var dest = new SKRect(left, top, left + dw, top + dh);

        // ── Shake (panic) / idle sway (everything else) ─────────────────────
        float sx, sy;
        long t = Environment.TickCount64;
        if (state == MascotState.Panic)
        {
            sx = (float)(Math.Sin(t / 50.0) * 3.5);
            sy = (float)(Math.Cos(t / 40.0) * 2.0);
        }
        else
        {
            // Gentle idle bob/sway so the mascot doesn't read as a static sticker
            // between mood changes — different periods on each axis keep it organic.
            sx = (float)(Math.Sin(t / 700.0) * dw * 0.015);
            sy = (float)(Math.Sin(t / 520.0) * dh * 0.012);
        }
        dest = dest with
        {
            Left   = dest.Left   + sx,
            Right  = dest.Right  + sx,
            Top    = dest.Top    + sy,
            Bottom = dest.Bottom + sy
        };

        // ── Glow behind sprite ────────────────────────────────────────────
        var (glowColor, glowRadius) = GlowForState(state);
        DrawGlow(canvas, sprite, dest, glowColor, glowRadius, glowPulse: state == MascotState.Panic);

        // ── Sprite ────────────────────────────────────────────────────────
        // FilterQuality.High requests bilinear+mipmap resampling — without it,
        // DrawBitmap defaults to nearest-neighbor, so every sub-pixel shift from
        // idle sway/dragging snaps the resampled edge to a different pixel
        // boundary each frame, reading as flicker.
        // Assigning a filter to SKPaint does not transfer disposal ownership —
        // it must be disposed explicitly or it leaks a native object every frame.
        using var hueFilter = hueShiftDegrees != 0f ? CreateHueRotationFilter(hueShiftDegrees) : null;
        using var p = new SKPaint { IsAntialias = true, FilterQuality = SKFilterQuality.High, ColorFilter = hueFilter };
        canvas.DrawBitmap(sprite, dest, p);

        // ── Blink ─────────────────────────────────────────────────────────
        // Eased in/out (sine envelope) rather than a hard on/off snap, so the
        // closed-eye overlay fades rather than flashes.
        const long blinkPeriod = 3500, blinkDuration = 160;
        long blinkPos = t % blinkPeriod;
        if (blinkPos < blinkDuration)
        {
            float blinkAlpha = (float)Math.Sin(blinkPos / (double)blinkDuration * Math.PI);
            DrawBlink(canvas, dest, blinkAlpha);
        }

        // ── Particles / extras ────────────────────────────────────────────
        DrawParticles(canvas, dest, state);

        // ── Lock badge ────────────────────────────────────────────────────
        // Independent of mood/particles so it never conflicts with them (e.g.
        // Panic's flames shouldn't be contradicted by a "sleeping" cue) — just a
        // small unambiguous indicator that click-through is currently locked.
        if (isLocked)
            DrawLockBadge(canvas, dest.Right, dest.Bottom, dest.Width * 0.26f);
    }

    private static void DrawLockBadge(SKCanvas canvas, float cx, float cy, float size)
    {
        using var bgPaint = new SKPaint { Color = new SKColor(0x10, 0x10, 0x18, 215), IsAntialias = true };
        canvas.DrawCircle(cx, cy, size * 0.62f, bgPaint);

        using var strokePaint = new SKPaint
        {
            Color = new SKColor(0xFF, 0xFF, 0xFF, 235), Style = SKPaintStyle.Stroke,
            StrokeWidth = size * 0.11f, StrokeCap = SKStrokeCap.Round, IsAntialias = true
        };
        using var fillPaint = new SKPaint { Color = new SKColor(0xFF, 0xFF, 0xFF, 235), IsAntialias = true };

        // Shackle
        var shackleRect = new SKRect(cx - size * 0.22f, cy - size * 0.40f, cx + size * 0.22f, cy + size * 0.04f);
        using var shacklePath = new SKPath();
        shacklePath.AddArc(shackleRect, 180, 180);
        canvas.DrawPath(shacklePath, strokePaint);

        // Body
        var bodyRect = new SKRect(cx - size * 0.28f, cy - size * 0.06f, cx + size * 0.28f, cy + size * 0.32f);
        canvas.DrawRoundRect(new SKRoundRect(bodyRect, size * 0.06f, size * 0.06f), fillPaint);
    }

    // ── Blink ────────────────────────────────────────────────────────────────
    // mugam.png has no separate closed-eye frame, so a brief blink is faked by
    // stroking a small "closed eye" curve over the sprite's (fixed) eye position.
    private static void DrawBlink(SKCanvas canvas, SKRect dest, float alpha)
    {
        float halfW = dest.Width * 0.13f;
        float leftCx  = dest.Left + dest.Width * 0.355f;
        float rightCx = dest.Left + dest.Width * 0.645f;
        float eyeCy   = dest.Top  + dest.Height * 0.465f;

        using var paint = new SKPaint
        {
            Color       = new SKColor(0x3A, 0x2A, 0x40, (byte)(255 * alpha)),
            Style       = SKPaintStyle.Stroke,
            StrokeWidth = Math.Max(1.5f, dest.Width * 0.014f),
            StrokeCap   = SKStrokeCap.Round,
            IsAntialias = true
        };

        DrawClosedEye(canvas, leftCx, eyeCy, halfW, paint);
        DrawClosedEye(canvas, rightCx, eyeCy, halfW, paint);
    }

    private static void DrawClosedEye(SKCanvas canvas, float cx, float cy, float halfW, SKPaint paint)
    {
        using var path = new SKPath();
        path.MoveTo(cx - halfW, cy);
        path.QuadTo(cx, cy + halfW * 0.55f, cx + halfW, cy);
        canvas.DrawPath(path, paint);
    }

    // ── Glow ─────────────────────────────────────────────────────────────────
    private static void DrawGlow(SKCanvas canvas, SKBitmap sprite, SKRect dest,
        SKColor color, float radius, bool glowPulse)
    {
        if (radius <= 0) return;

        byte alpha = color.Alpha;
        if (glowPulse)
        {
            float pulse = (float)(0.5 + 0.5 * Math.Sin(Environment.TickCount64 / 200.0));
            alpha = (byte)(alpha * (0.7f + 0.3f * pulse));
        }
        var gc = color.WithAlpha(alpha);

        // Silhouette in glow color + blur. Both filters must be disposed
        // explicitly — assigning them to the paint doesn't transfer ownership,
        // and this runs every frame for almost every mascot state.
        using var colorFilter = SKColorFilter.CreateBlendMode(gc, SKBlendMode.SrcIn);
        using var blurFilter  = SKImageFilter.CreateBlur(radius, radius);
        using var glowPaint = new SKPaint
        {
            IsAntialias   = true,
            FilterQuality = SKFilterQuality.High,
            ColorFilter   = colorFilter,
            ImageFilter   = blurFilter
        };
        // Enlarge dest slightly so blur expands outward
        float pad = radius * 1.2f;
        var enlarged = new SKRect(dest.Left - pad, dest.Top  - pad,
                                  dest.Right + pad, dest.Bottom + pad);
        canvas.DrawBitmap(sprite, enlarged, glowPaint);
    }

    // ── Particles ─────────────────────────────────────────────────────────────
    private static void DrawParticles(SKCanvas canvas, SKRect r, MascotState state)
    {
        // Convenience anchors relative to the sprite rect
        float mx = r.MidX,  my = r.MidY;
        float top = r.Top,   bot = r.Bottom;
        float lft = r.Left,  rgt = r.Right;
        float scale = r.Width / 90f;   // normalise effects to a virtual 90px mascot

        switch (state)
        {
            case MascotState.Chill:
                DrawZzz(canvas, rgt - scale * 4, top + r.Height * 0.15f, scale);
                DrawFloatingHeart(canvas, lft + scale * 6, top + r.Height * 0.35f, scale);
                break;

            case MascotState.Hot:
                DrawSweatDrops(canvas, lft - scale * 6, my - scale * 5,
                               rgt + scale * 6, my - scale * 5, scale, 2);
                DrawBlushCircles(canvas, mx, my + r.Height * 0.12f, r.Width, scale);
                break;

            case MascotState.Panic:
                DrawSweatDrops(canvas, lft - scale * 8, my - scale * 10,
                               rgt + scale * 8, my - scale * 10, scale, 4);
                DrawFlames(canvas, mx, top - scale * 2, scale);
                break;

            case MascotState.Sad:
                DrawRainDrops(canvas, mx, r, scale);
                break;

            case MascotState.Excited:
                DrawSparkles(canvas, r, scale);
                break;
        }
    }

    // ── Particle implementations ──────────────────────────────────────────────
    private static void DrawZzz(SKCanvas canvas, float x, float y, float scale)
    {
        float t = (Environment.TickCount64 % 2000) / 2000f;
        float yOff = (float)Math.Sin(t * Math.PI * 2) * scale * 3f;

        using var bigF = new SKFont(ZzzTypeface, scale * 14);
        using var smlF = new SKFont(ZzzTypeface, scale * 10);
        using var p1   = new SKPaint { Color = new SKColor(0xFF, 0xB3, 0xD1, 160), IsAntialias = true };
        using var p2   = new SKPaint { Color = new SKColor(0xFF, 0xB3, 0xD1, 100), IsAntialias = true };

        canvas.DrawText("z", x,              y + yOff,              bigF, p1);
        canvas.DrawText("z", x + scale * 9,  y + yOff - scale * 9,  smlF, p2);
    }

    private static void DrawFloatingHeart(SKCanvas canvas, float cx, float cy, float scale)
    {
        float t   = (Environment.TickCount64 % 1800) / 1800f;
        float yOff = (float)Math.Sin(t * Math.PI * 2) * scale * 4f;
        float sz  = scale * 8f;

        using var paint = new SKPaint { Color = new SKColor(0xFF, 0x88, 0xBB, 180), IsAntialias = true };
        using var path  = HeartPath(cx, cy + yOff, sz);
        canvas.DrawPath(path, paint);
    }

    private static SKPath HeartPath(float cx, float cy, float r)
    {
        var path = new SKPath();
        path.MoveTo(cx, cy + r * 0.6f);
        path.CubicTo(cx - r, cy - r * 0.1f, cx - r, cy - r * 0.8f, cx, cy - r * 0.2f);
        path.CubicTo(cx + r, cy - r * 0.8f, cx + r, cy - r * 0.1f, cx, cy + r * 0.6f);
        path.Close();
        return path;
    }

    private static void DrawSweatDrops(SKCanvas canvas,
        float lx, float ly, float rx, float ry, float scale, int count)
    {
        using var paint = new SKPaint { Color = new SKColor(0x88, 0xCC, 0xFF, 200), IsAntialias = true };

        for (int i = 0; i < count; i++)
        {
            float t    = ((Environment.TickCount64 + i * 300) % 1200) / 1200f;
            float yOff = (float)Math.Sin(t * Math.PI) * scale * 3f;
            float r    = scale * (3f - i * 0.4f);
            float h    = r * 1.8f;

            DrawDrop(canvas, lx + (i % 2) * scale * 3, ly + yOff - i * scale * 5, r, h, paint);
            DrawDrop(canvas, rx - (i % 2) * scale * 3, ry + yOff - i * scale * 5, r, h, paint);
        }
    }

    private static void DrawBlushCircles(SKCanvas canvas, float mx, float cy, float spriteW, float scale)
    {
        float off = spriteW * 0.26f;
        using var p = new SKPaint { Color = new SKColor(0xFF, 0x88, 0x99, 55), IsAntialias = true };
        canvas.DrawOval(mx - off, cy, scale * 10, scale * 5, p);
        canvas.DrawOval(mx + off, cy, scale * 10, scale * 5, p);
    }

    private static void DrawFlames(SKCanvas canvas, float cx, float top, float scale)
    {
        float t  = (Environment.TickCount64 % 600) / 600f;
        float fl = scale * (10 + (float)Math.Sin(t * Math.PI * 2) * 3);

        using var orange = new SKPaint { Color = new SKColor(0xFF, 0x66, 0x00, 210), IsAntialias = true };
        using var yellow = new SKPaint { Color = new SKColor(0xFF, 0xCC, 0x00, 170), IsAntialias = true };

        using var path = new SKPath();
        path.MoveTo(cx - fl, top);
        path.CubicTo(cx - fl * 1.4f, top - fl * 1.8f, cx - fl * 0.4f, top - fl * 2.5f,
                     cx, top - fl * 1.2f);
        path.CubicTo(cx + fl * 0.4f, top - fl * 2.5f, cx + fl * 1.4f, top - fl * 1.8f,
                     cx + fl, top);
        path.Close();
        canvas.DrawPath(path, orange);

        using var inner = new SKPath();
        inner.MoveTo(cx - fl * 0.5f, top);
        inner.CubicTo(cx - fl * 0.7f, top - fl * 1.2f, cx - fl * 0.2f, top - fl * 1.8f,
                      cx, top - fl * 0.8f);
        inner.CubicTo(cx + fl * 0.2f, top - fl * 1.8f, cx + fl * 0.7f, top - fl * 1.2f,
                      cx + fl * 0.5f, top);
        inner.Close();
        canvas.DrawPath(inner, yellow);
    }

    private static void DrawRainDrops(SKCanvas canvas, float mx, SKRect r, float scale)
    {
        using var paint = new SKPaint { Color = new SKColor(0x88, 0xCC, 0xFF, 180), IsAntialias = true };

        long now = Environment.TickCount64;
        for (int i = 0; i < 6; i++)
        {
            float t   = ((now + i * 400) % 1600) / 1600f;
            float x   = r.Left + r.Width * ((i * 37 % 100) / 100f);
            float y   = r.Top  + r.Height * t;
            float rr  = scale * 2f;
            DrawDrop(canvas, x, y, rr, rr * 2.2f, paint);
        }
    }

    private static void DrawSparkles(SKCanvas canvas, SKRect r, float scale)
    {
        long now = Environment.TickCount64;
        var colors = new SKColor[]
        {
            new(0xFF, 0xD2, 0x4D, 210),
            new(0xFF, 0x88, 0xCC, 190),
            new(0x88, 0xFF, 0xCC, 180),
            new(0xFF, 0xB3, 0xD1, 200)
        };

        for (int i = 0; i < 6; i++)
        {
            float t   = ((now + i * 350) % 1400) / 1400f;
            float osc = (float)Math.Sin(t * Math.PI * 2);
            float x   = r.Left + r.Width  * ((i * 41 % 100 + 5) / 110f);
            float y   = r.Top  + r.Height * ((i * 31 % 100 + 5) / 110f);
            float sz  = scale * (5f + osc * 2f);

            using var p = new SKPaint
            {
                Color       = colors[i % colors.Length].WithAlpha((byte)(160 + osc * 50)),
                Style       = SKPaintStyle.Stroke,
                StrokeWidth = sz * 0.35f,
                StrokeCap   = SKStrokeCap.Round,
                IsAntialias = true
            };
            canvas.DrawLine(x - sz, y, x + sz, y, p);
            canvas.DrawLine(x, y - sz, x, y + sz, p);
            canvas.DrawLine(x - sz * 0.65f, y - sz * 0.65f, x + sz * 0.65f, y + sz * 0.65f, p);
            canvas.DrawLine(x + sz * 0.65f, y - sz * 0.65f, x - sz * 0.65f, y + sz * 0.65f, p);
        }
    }

    // ── Glow config per state ─────────────────────────────────────────────────
    private static (SKColor color, float radius) GlowForState(MascotState state) => state switch
    {
        MascotState.Chill   => (new SKColor(0xFF, 0xB3, 0xD1, 100),  7f),
        MascotState.Normal  => (new SKColor(0xFF, 0x6B, 0x9D, 65),   4f),
        MascotState.Hot     => (new SKColor(0xFF, 0x77, 0x44, 160),  11f),
        MascotState.Panic   => (new SKColor(0xFF, 0x11, 0x00, 210),  16f),
        MascotState.Sad     => (new SKColor(0x88, 0xCC, 0xFF, 130),   9f),
        MascotState.Excited => (new SKColor(0xFF, 0xD2, 0x4D, 180),  13f),
        _                   => (SKColors.Transparent, 0f)
    };

    // ── Primitives ────────────────────────────────────────────────────────────
    private static void DrawDrop(SKCanvas canvas, float cx, float cy,
        float rx, float ry, SKPaint paint)
    {
        using var path = new SKPath();
        path.MoveTo(cx, cy - ry);
        path.CubicTo(cx + rx, cy - ry + ry * 0.4f, cx + rx, cy + ry * 0.3f, cx, cy + ry);
        path.CubicTo(cx - rx, cy + ry * 0.3f, cx - rx, cy - ry + ry * 0.4f, cx, cy - ry);
        path.Close();
        canvas.DrawPath(path, paint);
    }
}
