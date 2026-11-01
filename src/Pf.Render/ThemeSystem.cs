using System;
using SkiaSharp;

namespace Pf.Render;

public record StudioPalette(
    string Name,
    SKColor Background,
    SKColor Surface,
    SKColor Border,
    SKColor ForegroundText,
    SKColor MutedText,
    SKColor Accent,
    SKColor ErrorColor);

/// <summary>
/// Accessible studio theme system with WCAG 2.1 AA and AAA contrast audit.
/// </summary>
public static class ThemeSystem
{
    public static readonly StudioPalette ScientificNavy = new(
        Name: "ScientificNavy",
        Background: new SKColor(0x0F, 0x17, 0x2A), // Slate 900
        Surface: new SKColor(0x1E, 0x29, 0x3B),    // Slate 800
        Border: new SKColor(0x33, 0x41, 0x55),     // Slate 700
        ForegroundText: new SKColor(0xF8, 0xFA, 0xFC), // White 950
        MutedText: new SKColor(0x94, 0xA3, 0xB8),      // Slate 400
        Accent: new SKColor(0x38, 0xBD, 0xF8),         // Sky 400
        ErrorColor: new SKColor(0xF8, 0x71, 0x71));    // Red 400

    public static readonly StudioPalette HighContrastDark = new(
        Name: "HighContrastDark",
        Background: SKColors.Black,
        Surface: SKColors.Black,
        Border: SKColors.White,
        ForegroundText: SKColors.White,
        MutedText: new SKColor(0x00, 0xFF, 0xFF), // Pure Cyan
        Accent: new SKColor(0xFF, 0xFF, 0x00),    // Pure Yellow
        ErrorColor: new SKColor(0xFF, 0x33, 0x33));

    public static readonly StudioPalette HighContrastLight = new(
        Name: "HighContrastLight",
        Background: SKColors.White,
        Surface: SKColors.White,
        Border: SKColors.Black,
        ForegroundText: SKColors.Black,
        MutedText: new SKColor(0x11, 0x11, 0x11),
        Accent: new SKColor(0x00, 0x00, 0xCC), // Deep Royal Blue
        ErrorColor: new SKColor(0xCC, 0x00, 0x00));

    /// <summary>
    /// Computes the WCAG 2.1 relative luminance and contrast ratio between foreground and background colors.
    /// Ratio ranges from 1.0 (no contrast) to 21.0 (maximum contrast).
    /// </summary>
    public static double CalculateContrastRatio(SKColor foreground, SKColor background)
    {
        double l1 = GetRelativeLuminance(foreground);
        double l2 = GetRelativeLuminance(background);

        double brighter = Math.Max(l1, l2);
        double darker = Math.Min(l1, l2);

        return (brighter + 0.05) / (darker + 0.05);
    }

    private static double GetRelativeLuminance(SKColor color)
    {
        double r = ConvertChannel(color.Red / 255.0);
        double g = ConvertChannel(color.Green / 255.0);
        double b = ConvertChannel(color.Blue / 255.0);

        return 0.2126 * r + 0.7152 * g + 0.0722 * b;
    }

    private static double ConvertChannel(double c)
    {
        return c <= 0.03928 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
    }
}
