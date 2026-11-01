using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Linq;
using Pf.Core;
using Pf.Render;
using SkiaSharp;

namespace Pf.Plot;

public class GraphTheme
{
    public string Name { get; set; }
    public string Description { get; set; } = string.Empty;

    // Typography
    public string FontFamily { get; set; } = "Arial";
    public float TitleFontSize { get; set; } = 16f;
    public float AxisTitleFontSize { get; set; } = 12f;
    public float TickLabelFontSize { get; set; } = 10f;
    public float LegendFontSize { get; set; } = 10f;

    // Canvas & Plot Area
    public SKColor BackgroundColor { get; set; } = SKColors.White;
    public SKColor? PlotAreaColor { get; set; } = SKColors.White;
    public SKColor? PlotBorderColor { get; set; } = SKColors.Black;
    public float PlotBorderWidth { get; set; } = 1.2f;

    // Axes
    public SKColor AxisColor { get; set; } = SKColors.Black;
    public float AxisLineWidth { get; set; } = 1.2f;
    public float MajorTickLength { get; set; } = 5f;
    public float MinorTickLength { get; set; } = 3f;
    public TickDirection TickDirection { get; set; } = TickDirection.Outside;
    public bool ShowOppositeLine { get; set; }
    public bool ShowOppositeTicks { get; set; }

    // Grid
    public bool ShowMajorGrid { get; set; } = true;
    public SKColor GridColor { get; set; } = new SKColor(230, 230, 230);
    public LinePattern GridPattern { get; set; } = LinePattern.Dot;

    // Series Defaults
    public IReadOnlyList<SKColor> Palette { get; set; } = [];
    public IReadOnlyList<MarkerShape> MarkerShapes { get; set; } = [];
    public IReadOnlyList<LinePattern> LinePatterns { get; set; } = [];
    public float SeriesLineWidth { get; set; } = 2f;
    public float MarkerSize { get; set; } = 6f;

    public GraphTheme(string name)
    {
        Name = name ?? throw new ArgumentNullException(nameof(name));
    }

    public void Apply(GraphModel graph)
    {
        ArgumentNullException.ThrowIfNull(graph);

        graph.BackgroundColor = BackgroundColor;
        graph.PlotAreaColor = PlotAreaColor;
        graph.PlotBorderColor = PlotBorderColor;
        graph.PlotBorderWidth = PlotBorderWidth;

        graph.TitleFontFamily = FontFamily;
        graph.TitleFontSize = TitleFontSize;

        foreach (var layer in graph.Layers)
        {
            ApplyToLayer(layer);
        }
    }

    private void ApplyToLayer(GraphLayer layer)
    {
        ApplyToAxis(layer.BottomAxis);
        ApplyToAxis(layer.LeftAxis);
        if (layer.TopAxis != null) ApplyToAxis(layer.TopAxis);
        if (layer.RightAxis != null) ApplyToAxis(layer.RightAxis);

        layer.Legend.FontFamily = FontFamily;
        layer.Legend.FontSize = LegendFontSize;

        // Apply palette, markers, styles to existing series
        int count = layer.Series.Count;
        for (int i = 0; i < count; i++)
        {
            var series = layer.Series[i];
            var color = Palette.Count > 0 ? Palette[i % Palette.Count] : SKColors.SteelBlue;
            var shape = MarkerShapes.Count > 0 ? MarkerShapes[i % MarkerShapes.Count] : MarkerShape.Circle;
            var pattern = LinePatterns.Count > 0 ? LinePatterns[i % LinePatterns.Count] : LinePattern.Solid;

            if (series is LineSeries ls)
            {
                ls.Color = color;
                ls.StrokeWidth = SeriesLineWidth;
                ls.Pattern = pattern;
            }
            else if (series is ScatterSeries ss)
            {
                ss.FillColor = color;
                ss.Shape = shape;
                ss.Size = MarkerSize;
            }
            else if (series is LineAndSymbolSeries lss)
            {
                lss.LineColor = color;
                lss.LineWidth = SeriesLineWidth;
                lss.SymbolFillColor = color;
                lss.SymbolShape = shape;
                lss.SymbolSize = MarkerSize;
            }
            else if (series is BarSeries bs)
            {
                bs.FillColor = color;
            }
        }
    }

    private void ApplyToAxis(Axis axis)
    {
        axis.TitleFontFamily = FontFamily;
        axis.TickLabelFontFamily = FontFamily;
        axis.TitleFontSize = AxisTitleFontSize;
        axis.TickLabelFontSize = TickLabelFontSize;
        axis.TitleColor = AxisColor;
        axis.TickLabelColor = AxisColor;
        axis.LineColor = AxisColor;
        axis.LineWidth = AxisLineWidth;
        axis.MajorTickLength = MajorTickLength;
        axis.MinorTickLength = MinorTickLength;
        axis.TickDirection = TickDirection;
        axis.ShowOppositeLine = ShowOppositeLine;
        axis.ShowOppositeTicks = ShowOppositeTicks;
        axis.ShowMajorGrid = ShowMajorGrid;
        axis.MajorGridColor = GridColor;
    }

    // ==========================================
    // Predefined Publication Themes
    // ==========================================

    public static GraphTheme Clean => new("Clean")
    {
        Description = "Default modern clean scientific theme with subtle grid and balanced colors.",
        FontFamily = "Arial",
        TitleFontSize = 15f,
        AxisTitleFontSize = 12f,
        TickLabelFontSize = 10f,
        ShowMajorGrid = true,
        GridColor = new SKColor(235, 235, 235),
        ShowOppositeLine = true,
        ShowOppositeTicks = false,
        Palette =
        [
            new SKColor(31, 119, 180),
            new SKColor(255, 127, 14),
            new SKColor(44, 160, 44),
            new SKColor(214, 39, 40),
            new SKColor(148, 103, 189)
        ],
        MarkerShapes = [MarkerShape.Circle, MarkerShape.Square, MarkerShape.Diamond, MarkerShape.Triangle]
    };

    public static GraphTheme Nature => new("Nature")
    {
        Description = "Nature publishing standard: 8 pt Arial/Helvetica, no grid, inside ticks, unboxed.",
        FontFamily = "Arial",
        TitleFontSize = 10f,
        AxisTitleFontSize = 8.5f,
        TickLabelFontSize = 7.5f,
        LegendFontSize = 7.5f,
        PlotBorderColor = null,
        PlotBorderWidth = 0f,
        AxisLineWidth = 1f,
        ShowMajorGrid = false,
        ShowOppositeLine = false,
        ShowOppositeTicks = false,
        MajorTickLength = 4f,
        MinorTickLength = 2.5f,
        TickDirection = TickDirection.Inside,
        SeriesLineWidth = 1.5f,
        MarkerSize = 5f,
        Palette =
        [
            new SKColor(230, 75, 53),   // #E64B35
            new SKColor(77, 187, 213),  // #4DBBD5
            new SKColor(0, 160, 135),   // #00A087
            new SKColor(60, 84, 136),   // #3C5488
            new SKColor(243, 155, 127)  // #F39B7F
        ],
        MarkerShapes = [MarkerShape.Circle, MarkerShape.Square, MarkerShape.Triangle, MarkerShape.Diamond]
    };

    public static GraphTheme Science => new("Science")
    {
        Description = "Science (AAAS) format: compact framed box, inside ticks, serif or sans-serif typography.",
        FontFamily = "Arial",
        TitleFontSize = 10f,
        AxisTitleFontSize = 8.5f,
        TickLabelFontSize = 7.5f,
        LegendFontSize = 7.5f,
        PlotBorderColor = SKColors.Black,
        PlotBorderWidth = 1f,
        AxisLineWidth = 1f,
        ShowMajorGrid = false,
        ShowOppositeLine = true,
        ShowOppositeTicks = true,
        MajorTickLength = 4f,
        TickDirection = TickDirection.Inside,
        SeriesLineWidth = 1.5f,
        MarkerSize = 5f,
        Palette =
        [
            new SKColor(59, 73, 146),   // #3B4992
            new SKColor(238, 0, 0),     // #EE0000
            new SKColor(0, 139, 69),    // #008B45
            new SKColor(99, 24, 121),   // #631879
            new SKColor(0, 130, 128)    // #008280
        ],
        MarkerShapes = [MarkerShape.Circle, MarkerShape.Square, MarkerShape.Triangle, MarkerShape.Diamond]
    };

    public static GraphTheme IEEE => new("IEEE")
    {
        Description = "IEEE Transactions: Times New Roman typography, framed box, high legibility.",
        FontFamily = "Times New Roman",
        TitleFontSize = 11f,
        AxisTitleFontSize = 9.5f,
        TickLabelFontSize = 8.5f,
        LegendFontSize = 8.5f,
        PlotBorderColor = SKColors.Black,
        PlotBorderWidth = 1f,
        ShowMajorGrid = true,
        GridColor = new SKColor(240, 240, 240),
        ShowOppositeLine = true,
        ShowOppositeTicks = true,
        MajorTickLength = 4f,
        SeriesLineWidth = 1.5f,
        MarkerSize = 5f,
        Palette =
        [
            new SKColor(0, 114, 189),   // IEEE Blue
            new SKColor(217, 83, 25),   // IEEE Orange
            new SKColor(237, 177, 32),  // IEEE Yellow
            new SKColor(126, 47, 142),  // IEEE Purple
            new SKColor(119, 172, 48)   // IEEE Green
        ],
        MarkerShapes = [MarkerShape.Circle, MarkerShape.Square, MarkerShape.Diamond, MarkerShape.Triangle]
    };

    public static GraphTheme ACS => new("ACS")
    {
        Description = "American Chemical Society: Helvetica, clean axes, bold clarity.",
        FontFamily = "Helvetica",
        TitleFontSize = 11f,
        AxisTitleFontSize = 9.5f,
        TickLabelFontSize = 8.5f,
        LegendFontSize = 8.5f,
        PlotBorderColor = SKColors.Black,
        PlotBorderWidth = 1.2f,
        ShowMajorGrid = false,
        ShowOppositeLine = true,
        ShowOppositeTicks = true,
        SeriesLineWidth = 1.8f,
        MarkerSize = 5.5f,
        Palette =
        [
            new SKColor(31, 119, 180),
            new SKColor(255, 127, 14),
            new SKColor(44, 160, 44),
            new SKColor(214, 39, 40),
            new SKColor(148, 103, 189)
        ]
    };

    public static GraphTheme APS => new("APS")
    {
        Description = "Physical Review / APS: Serif typography, high-precision framed box, inside ticks.",
        FontFamily = "Times New Roman",
        TitleFontSize = 11f,
        AxisTitleFontSize = 9.5f,
        TickLabelFontSize = 8.5f,
        PlotBorderColor = SKColors.Black,
        PlotBorderWidth = 1f,
        ShowOppositeLine = true,
        ShowOppositeTicks = true,
        MajorTickLength = 4.5f,
        TickDirection = TickDirection.Inside,
        ShowMajorGrid = false,
        SeriesLineWidth = 1.5f,
        Palette =
        [
            new SKColor(0, 0, 0),
            new SKColor(180, 0, 0),
            new SKColor(0, 0, 180),
            new SKColor(0, 140, 0)
        ],
        LinePatterns = [LinePattern.Solid, LinePattern.Dash, LinePattern.Dot, LinePattern.DashDot]
    };

    public static GraphTheme Presentation => new("Presentation")
    {
        Description = "High-contrast, bold lines, large typography for slides and conference projections.",
        FontFamily = "Arial",
        TitleFontSize = 22f,
        AxisTitleFontSize = 16f,
        TickLabelFontSize = 14f,
        LegendFontSize = 14f,
        AxisLineWidth = 2.5f,
        SeriesLineWidth = 3.5f,
        MarkerSize = 9f,
        PlotBorderWidth = 2f,
        ShowMajorGrid = true,
        GridColor = new SKColor(220, 220, 220),
        Palette =
        [
            new SKColor(0, 102, 204),
            new SKColor(230, 81, 0),
            new SKColor(46, 125, 50),
            new SKColor(198, 40, 40),
            new SKColor(106, 27, 154)
        ]
    };

    public static GraphTheme Dark => new("Dark")
    {
        Description = "Dark mode: dark gray canvas and plot area with neon/pastel curves and light axes.",
        FontFamily = "Arial",
        BackgroundColor = new SKColor(30, 30, 30),
        PlotAreaColor = new SKColor(40, 40, 40),
        PlotBorderColor = new SKColor(100, 100, 100),
        AxisColor = new SKColor(220, 220, 220),
        ShowMajorGrid = true,
        GridColor = new SKColor(60, 60, 60),
        Palette =
        [
            new SKColor(80, 175, 255),
            new SKColor(255, 160, 50),
            new SKColor(90, 230, 130),
            new SKColor(255, 95, 120),
            new SKColor(210, 140, 255)
        ]
    };

    public static GraphTheme ColorblindSafe => new("ColorblindSafe")
    {
        Description = "Wong / Okabe-Ito colorblind-safe palette accessible for deuteranopia, protanopia, and tritanopia.",
        FontFamily = "Arial",
        TitleFontSize = 14f,
        AxisTitleFontSize = 11f,
        TickLabelFontSize = 9.5f,
        ShowMajorGrid = true,
        GridColor = new SKColor(235, 235, 235),
        Palette =
        [
            new SKColor(230, 159, 0),   // Orange #E69F00
            new SKColor(86, 180, 233),  // Sky Blue #56B4E9
            new SKColor(0, 158, 115),   // Bluish Green #009E73
            new SKColor(240, 228, 66),  // Yellow #F0E442
            new SKColor(0, 114, 178),   // Blue #0072B2
            new SKColor(213, 94, 0),    // Vermilion #D55E00
            new SKColor(204, 121, 167)  // Reddish Purple #CC79A7
        ],
        MarkerShapes = [MarkerShape.Circle, MarkerShape.Square, MarkerShape.Diamond, MarkerShape.Triangle, MarkerShape.Star],
        LinePatterns = [LinePattern.Solid, LinePattern.Dash, LinePattern.Dot, LinePattern.DashDot]
    };

    public static GraphTheme GrayscalePrint => new("GrayscalePrint")
    {
        Description = "Monochrome print edition: 100% black and white, distinguished by dash patterns and marker shapes.",
        FontFamily = "Times New Roman",
        TitleFontSize = 12f,
        AxisTitleFontSize = 10f,
        TickLabelFontSize = 8.5f,
        ShowMajorGrid = false,
        ShowOppositeLine = true,
        ShowOppositeTicks = true,
        PlotBorderColor = SKColors.Black,
        PlotBorderWidth = 1f,
        AxisLineWidth = 1f,
        Palette =
        [
            SKColors.Black,
            new SKColor(80, 80, 80),
            new SKColor(140, 140, 140),
            new SKColor(190, 190, 190)
        ],
        MarkerShapes = [MarkerShape.Circle, MarkerShape.Square, MarkerShape.Triangle, MarkerShape.Diamond],
        LinePatterns = [LinePattern.Solid, LinePattern.Dash, LinePattern.Dot, LinePattern.DashDot]
    };

    public static IReadOnlyList<string> AllNames =>
    [
        "Clean", "Nature", "Science", "IEEE", "ACS", "APS", "Presentation", "Dark", "ColorblindSafe", "GrayscalePrint"
    ];

    public static GraphTheme Get(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        return name.ToUpperInvariant() switch
        {
            "NATURE" => Nature,
            "SCIENCE" => Science,
            "IEEE" => IEEE,
            "ACS" => ACS,
            "APS" => APS,
            "PRESENTATION" => Presentation,
            "DARK" => Dark,
            "COLORBLIND" or "COLORBLINDSAFE" or "WONG" => ColorblindSafe,
            "GRAYSCALE" or "GRAYSCALEPRINT" or "PRINT" or "BW" or "MONO" => GrayscalePrint,
            _ => Clean
        };
    }
}

public class GraphTemplate
{
    public string Name { get; set; }
    public string Description { get; set; } = string.Empty;
    public string Category { get; set; } = "General";
    public GraphTheme Theme { get; set; }
    [SuppressMessage("Performance", "CA1819:Properties should not return arrays", Justification = "Thumbnail image bytes.")]
    public byte[]? ThumbnailPng { get; set; }

    public GraphTemplate(string name, GraphTheme theme)
    {
        Name = name ?? throw new ArgumentNullException(nameof(name));
        Theme = theme ?? throw new ArgumentNullException(nameof(theme));
    }

    public void Apply(GraphModel graph)
    {
        Theme.Apply(graph);
    }
}

public class ApplyThemeCommand : IRepeatableCommand
{
    private readonly GraphModel _graph;
    private readonly GraphTheme _newTheme;
    private readonly GraphThemeSnapshot _oldSnapshot;

    public string Description => $"Apply theme {_newTheme.Name} to {_graph.Name}";

    public ApplyThemeCommand(GraphModel graph, GraphTheme theme)
    {
        _graph = graph ?? throw new ArgumentNullException(nameof(graph));
        _newTheme = theme ?? throw new ArgumentNullException(nameof(theme));
        _oldSnapshot = new GraphThemeSnapshot(graph);
    }

    public void Do() => _newTheme.Apply(_graph);
    public void Undo() => _oldSnapshot.Restore(_graph);
    public void Redo() => Do();

    public bool TryMerge(ICommand nextCommand) => false;

    public ICommand? CreateRepeatCommand(object? currentTarget)
    {
        if (currentTarget is GraphModel targetGraph)
        {
            return new ApplyThemeCommand(targetGraph, _newTheme);
        }
        return null;
    }

    public string ToScript()
    {
        return string.Format(
            CultureInfo.InvariantCulture,
            "plot.theme(graph='{0}', theme='{1}')",
            _graph.Name,
            _newTheme.Name);
    }
}

internal sealed class GraphThemeSnapshot
{
    private readonly SKColor _bg;
    private readonly SKColor? _plotArea;
    private readonly SKColor? _border;
    private readonly float _borderWidth;
    private readonly string _font;
    private readonly float _titleSize;

    public GraphThemeSnapshot(GraphModel graph)
    {
        _bg = graph.BackgroundColor;
        _plotArea = graph.PlotAreaColor;
        _border = graph.PlotBorderColor;
        _borderWidth = graph.PlotBorderWidth;
        _font = graph.TitleFontFamily;
        _titleSize = graph.TitleFontSize;
    }

    public void Restore(GraphModel graph)
    {
        graph.BackgroundColor = _bg;
        graph.PlotAreaColor = _plotArea;
        graph.PlotBorderColor = _border;
        graph.PlotBorderWidth = _borderWidth;
        graph.TitleFontFamily = _font;
        graph.TitleFontSize = _titleSize;
    }
}
