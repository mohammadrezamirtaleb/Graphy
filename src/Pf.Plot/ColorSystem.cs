using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Pf.Core;
using SkiaSharp;

namespace Pf.Plot;

public enum ColorblindMode
{
    Normal,
    Deuteranopia, // Green-blind (~6% of males)
    Protanopia,   // Red-blind (~1% of males)
    Tritanopia,   // Blue-blind (rare)
    Achromatopsia // Monochromacy / total color blindness
}

public static class ColorblindSimulator
{
    public static SKColor Simulate(SKColor color, ColorblindMode mode)
    {
        if (mode == ColorblindMode.Normal) return color;

        float r = color.Red / 255f;
        float g = color.Green / 255f;
        float b = color.Blue / 255f;

        float simR, simG, simB;

        switch (mode)
        {
            case ColorblindMode.Deuteranopia:
                simR = (0.625f * r) + (0.375f * g);
                simG = (0.700f * r) + (0.300f * g);
                simB = (0.300f * g) + (0.700f * b);
                break;

            case ColorblindMode.Protanopia:
                simR = (0.56667f * r) + (0.43333f * g);
                simG = (0.55833f * r) + (0.44167f * g);
                simB = (0.24167f * g) + (0.75833f * b);
                break;

            case ColorblindMode.Tritanopia:
                simR = (0.950f * r) + (0.050f * g);
                simG = (0.43333f * g) + (0.56667f * b);
                simB = (0.475f * g) + (0.525f * b);
                break;

            case ColorblindMode.Achromatopsia:
                float gray = (0.299f * r) + (0.587f * g) + (0.114f * b);
                simR = gray;
                simG = gray;
                simB = gray;
                break;

            default:
                return color;
        }

        byte outR = (byte)Math.Clamp((int)(simR * 255f), 0, 255);
        byte outG = (byte)Math.Clamp((int)(simG * 255f), 0, 255);
        byte outB = (byte)Math.Clamp((int)(simB * 255f), 0, 255);

        return new SKColor(outR, outG, outB, color.Alpha);
    }

    [SuppressMessage("Performance", "CA1819:Properties should not return arrays", Justification = "4x5 color matrix for Skia color filter.")]
    public static float[] GetColorMatrix(ColorblindMode mode)
    {
        return mode switch
        {
            ColorblindMode.Deuteranopia =>
            [
                0.625f, 0.375f, 0.000f, 0f, 0f,
                0.700f, 0.300f, 0.000f, 0f, 0f,
                0.000f, 0.300f, 0.700f, 0f, 0f,
                0.000f, 0.000f, 0.000f, 1f, 0f
            ],

            ColorblindMode.Protanopia =>
            [
                0.56667f, 0.43333f, 0.00000f, 0f, 0f,
                0.55833f, 0.44167f, 0.00000f, 0f, 0f,
                0.00000f, 0.24167f, 0.75833f, 0f, 0f,
                0.00000f, 0.00000f, 0.00000f, 1f, 0f
            ],

            ColorblindMode.Tritanopia =>
            [
                0.950f, 0.050f, 0.00000f, 0f, 0f,
                0.000f, 0.43333f, 0.56667f, 0f, 0f,
                0.000f, 0.47500f, 0.52500f, 0f, 0f,
                0.000f, 0.00000f, 0.00000f, 1f, 0f
            ],

            ColorblindMode.Achromatopsia =>
            [
                0.299f, 0.587f, 0.114f, 0f, 0f,
                0.299f, 0.587f, 0.114f, 0f, 0f,
                0.299f, 0.587f, 0.114f, 0f, 0f,
                0.000f, 0.000f, 0.000f, 1f, 0f
            ],

            _ =>
            [
                1f, 0f, 0f, 0f, 0f,
                0f, 1f, 0f, 0f, 0f,
                0f, 0f, 1f, 0f, 0f,
                0f, 0f, 0f, 1f, 0f
            ]
        };
    }
}

public static class PerceptualPalettes
{
    public static IReadOnlyList<SKColor> OkabeIto =>
    [
        new SKColor(230, 159, 0),   // Orange #E69F00
        new SKColor(86, 180, 233),  // Sky Blue #56B4E9
        new SKColor(0, 158, 115),   // Bluish Green #009E73
        new SKColor(240, 228, 66),  // Yellow #F0E442
        new SKColor(0, 114, 178),   // Blue #0072B2
        new SKColor(213, 94, 0),    // Vermilion #D55E00
        new SKColor(204, 121, 167)  // Reddish Purple #CC79A7
    ];

    public static IReadOnlyList<SKColor> TolBright =>
    [
        new SKColor(68, 119, 170),  // Blue
        new SKColor(102, 204, 238), // Cyan
        new SKColor(34, 136, 51),   // Green
        new SKColor(204, 187, 68),  // Yellow
        new SKColor(238, 102, 119), // Red
        new SKColor(170, 51, 119)   // Purple
    ];

    public static IReadOnlyList<SKColor> TolMuted =>
    [
        new SKColor(51, 34, 136),   // Indigo
        new SKColor(136, 204, 238), // Cyan
        new SKColor(68, 170, 153),  // Teal
        new SKColor(17, 119, 51),   // Green
        new SKColor(153, 153, 51),  // Olive
        new SKColor(221, 204, 119), // Sand
        new SKColor(204, 102, 119), // Rose
        new SKColor(136, 34, 85)    // Wine
    ];

    public static Colormap Cividis => new("Cividis",
    [
        (0.0f, new SKColor(0, 32, 76)),
        (0.25f, new SKColor(65, 83, 102)),
        (0.5f, new SKColor(122, 131, 116)),
        (0.75f, new SKColor(185, 183, 111)),
        (1.0f, new SKColor(254, 232, 56))
    ]);

    public static Colormap Spectral => new("Spectral",
    [
        (0.0f, new SKColor(158, 1, 66)),
        (0.25f, new SKColor(244, 109, 67)),
        (0.5f, new SKColor(254, 224, 139)),
        (0.75f, new SKColor(171, 221, 164)),
        (1.0f, new SKColor(94, 79, 162))
    ]);
}

public class SetColorblindSimulationCommand : IRepeatableCommand
{
    private readonly GraphModel _graph;
    private readonly ColorblindMode _newMode;
    private readonly ColorblindMode _oldMode;

    public string Description => $"Set colorblind simulation to {_newMode} on {_graph.Name}";

    public SetColorblindSimulationCommand(GraphModel graph, ColorblindMode mode)
    {
        _graph = graph ?? throw new ArgumentNullException(nameof(graph));
        _newMode = mode;
        _oldMode = graph.ColorblindMode;
    }

    public void Do() => _graph.ColorblindMode = _newMode;
    public void Undo() => _graph.ColorblindMode = _oldMode;
    public void Redo() => Do();

    public bool TryMerge(ICommand nextCommand) => false;

    public ICommand? CreateRepeatCommand(object? currentTarget)
    {
        if (currentTarget is GraphModel targetGraph)
        {
            return new SetColorblindSimulationCommand(targetGraph, _newMode);
        }
        return null;
    }

    public string ToScript()
    {
        return string.Format(
            CultureInfo.InvariantCulture,
            "plot.colorblind_simulation(graph='{0}', mode='{1}')",
            _graph.Name,
            _newMode);
    }
}
