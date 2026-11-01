using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Pf.Render;
using SkiaSharp;

namespace Pf.Plot;

public class Colormap
{
    public string Name { get; }
    public bool IsInverted { get; set; }
    public IReadOnlyList<(float Stop, SKColor Color)> Stops { get; }

    public Colormap(string name, IReadOnlyList<(float Stop, SKColor Color)> stops, bool isInverted = false)
    {
        Name = name ?? throw new ArgumentNullException(nameof(name));
        Stops = stops ?? throw new ArgumentNullException(nameof(stops));
        IsInverted = isInverted;
    }

    public SKColor Map(double value, double min, double max)
    {
        if (double.IsNaN(value) || double.IsInfinity(value) || Stops.Count == 0)
        {
            return SKColors.Gray;
        }

        double range = max - min;
        float t = range <= 0.0 ? 0.5f : (float)Math.Clamp((value - min) / range, 0.0, 1.0);

        if (IsInverted)
        {
            t = 1.0f - t;
        }

        if (t <= Stops[0].Stop) return Stops[0].Color;
        if (t >= Stops[^1].Stop) return Stops[^1].Color;

        for (int i = 0; i < Stops.Count - 1; i++)
        {
            var (s0, c0) = Stops[i];
            var (s1, c1) = Stops[i + 1];

            if (t >= s0 && t <= s1)
            {
                float segmentSpan = s1 - s0;
                float segT = segmentSpan > 0f ? (t - s0) / segmentSpan : 0f;

                byte a = (byte)(c0.Alpha + ((c1.Alpha - c0.Alpha) * segT));
                byte r = (byte)(c0.Red + ((c1.Red - c0.Red) * segT));
                byte g = (byte)(c0.Green + ((c1.Green - c0.Green) * segT));
                byte b = (byte)(c0.Blue + ((c1.Blue - c0.Blue) * segT));

                return new SKColor(r, g, b, a);
            }
        }

        return Stops[^1].Color;
    }

    [SuppressMessage("Performance", "CA1819:Properties should not return arrays", Justification = "Sampling buffer array.")]
    public SKColor[] Sample(int count)
    {
        if (count <= 0) return [];
        var result = new SKColor[count];
        if (count == 1)
        {
            result[0] = Map(0.5, 0.0, 1.0);
            return result;
        }

        for (int i = 0; i < count; i++)
        {
            double t = (double)i / (count - 1);
            result[i] = Map(t, 0.0, 1.0);
        }

        return result;
    }

    public static Colormap Viridis => new("Viridis",
    [
        (0.0f, new SKColor(68, 1, 84)),
        (0.25f, new SKColor(59, 82, 139)),
        (0.5f, new SKColor(33, 145, 140)),
        (0.75f, new SKColor(94, 201, 98)),
        (1.0f, new SKColor(253, 231, 37))
    ]);

    public static Colormap Plasma => new("Plasma",
    [
        (0.0f, new SKColor(13, 8, 135)),
        (0.25f, new SKColor(126, 3, 168)),
        (0.5f, new SKColor(204, 71, 120)),
        (0.75f, new SKColor(248, 149, 64)),
        (1.0f, new SKColor(240, 249, 33))
    ]);

    public static Colormap Inferno => new("Inferno",
    [
        (0.0f, new SKColor(0, 0, 4)),
        (0.25f, new SKColor(87, 16, 110)),
        (0.5f, new SKColor(187, 55, 84)),
        (0.75f, new SKColor(249, 142, 9)),
        (1.0f, new SKColor(252, 255, 164))
    ]);

    public static Colormap Magma => new("Magma",
    [
        (0.0f, new SKColor(0, 0, 4)),
        (0.25f, new SKColor(81, 18, 124)),
        (0.5f, new SKColor(182, 54, 121)),
        (0.75f, new SKColor(251, 136, 97)),
        (1.0f, new SKColor(251, 252, 191))
    ]);

    public static Colormap Turbo => new("Turbo",
    [
        (0.0f, new SKColor(48, 18, 59)),
        (0.2f, new SKColor(70, 134, 251)),
        (0.4f, new SKColor(27, 229, 181)),
        (0.6f, new SKColor(164, 252, 60)),
        (0.8f, new SKColor(251, 155, 38)),
        (1.0f, new SKColor(122, 4, 3))
    ]);

    public static Colormap Coolwarm => new("Coolwarm",
    [
        (0.0f, new SKColor(59, 76, 192)),
        (0.25f, new SKColor(141, 176, 254)),
        (0.5f, new SKColor(221, 221, 221)),
        (0.75f, new SKColor(244, 154, 123)),
        (1.0f, new SKColor(180, 4, 38))
    ]);

    public static Colormap Grayscale => new("Grayscale",
    [
        (0.0f, new SKColor(0, 0, 0)),
        (1.0f, new SKColor(255, 255, 255))
    ]);

    public static IReadOnlyList<string> AllNames =>
        ["Viridis", "Plasma", "Inferno", "Magma", "Turbo", "Coolwarm", "Grayscale"];

    public static Colormap Get(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        return name.ToUpperInvariant() switch
        {
            "VIRIDIS" => Viridis,
            "PLASMA" => Plasma,
            "INFERNO" => Inferno,
            "MAGMA" => Magma,
            "TURBO" => Turbo,
            "COOLWARM" => Coolwarm,
            "GRAYSCALE" or "GREYSCALE" or "GRAY" or "GREY" => Grayscale,
            _ => Viridis
        };
    }
}

public class ColorbarNode : SceneNode
{
    public SKRect Rect { get; set; }
    public Colormap Colormap { get; set; }
    public double MinValue { get; set; }
    public double MaxValue { get; set; } = 1.0;
    public string Title { get; set; } = string.Empty;
    public bool IsVertical { get; set; } = true;
    public float StrokeWidth { get; set; } = 1f;
    public SKColor StrokeColor { get; set; } = SKColors.Black;

    public ColorbarNode(Colormap colormap)
    {
        Colormap = colormap ?? throw new ArgumentNullException(nameof(colormap));
    }

    protected override SKRect ComputeBoundsCore()
    {
        return new SKRect(Rect.Left - 10f, Rect.Top - 20f, Rect.Right + 50f, Rect.Bottom + 20f);
    }

    [SuppressMessage("Reliability", "CA2000:Dispose objects before losing scope", Justification = "Local paint and shader disposed.")]
    protected override void RenderCore(SKCanvas canvas)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        if (Rect.Width <= 0 || Rect.Height <= 0) return;

        // Draw colormap gradient
        int steps = 128;
        var colors = Colormap.Sample(steps);
        var colorArray = colors;

        using (var paint = new SKPaint { IsAntialias = true })
        {
            SKPoint start = IsVertical ? new SKPoint(Rect.Left, Rect.Bottom) : new SKPoint(Rect.Left, Rect.Top);
            SKPoint end = IsVertical ? new SKPoint(Rect.Left, Rect.Top) : new SKPoint(Rect.Right, Rect.Top);

            using var shader = SKShader.CreateLinearGradient(start, end, colorArray, null, SKShaderTileMode.Clamp);
            paint.Shader = shader;
            canvas.DrawRect(Rect, paint);
        }

        // Draw border
        if (StrokeWidth > 0)
        {
            using var borderPaint = new SKPaint
            {
                Color = StrokeColor,
                StrokeWidth = StrokeWidth,
                IsStroke = true,
                IsAntialias = true
            };
            canvas.DrawRect(Rect, borderPaint);
        }

        // Draw tick labels (min, mid, max)
        using var textPaint = new SKPaint
        {
            Color = SKColors.Black,
            TextSize = 10f,
            IsAntialias = true
        };

        if (IsVertical)
        {
            string minStr = MinValue.ToString("G4", CultureInfo.InvariantCulture);
            string midStr = ((MinValue + MaxValue) / 2.0).ToString("G4", CultureInfo.InvariantCulture);
            string maxStr = MaxValue.ToString("G4", CultureInfo.InvariantCulture);

            canvas.DrawText(minStr, Rect.Right + 4f, Rect.Bottom, textPaint);
            canvas.DrawText(midStr, Rect.Right + 4f, (Rect.Top + Rect.Bottom) / 2f + 4f, textPaint);
            canvas.DrawText(maxStr, Rect.Right + 4f, Rect.Top + 8f, textPaint);

            if (!string.IsNullOrEmpty(Title))
            {
                canvas.DrawText(Title, Rect.Left, Rect.Top - 6f, textPaint);
            }
        }
        else
        {
            string minStr = MinValue.ToString("G4", CultureInfo.InvariantCulture);
            string maxStr = MaxValue.ToString("G4", CultureInfo.InvariantCulture);

            canvas.DrawText(minStr, Rect.Left, Rect.Bottom + 12f, textPaint);
            canvas.DrawText(maxStr, Rect.Right - 15f, Rect.Bottom + 12f, textPaint);

            if (!string.IsNullOrEmpty(Title))
            {
                canvas.DrawText(Title, Rect.Left, Rect.Top - 4f, textPaint);
            }
        }
    }
}
