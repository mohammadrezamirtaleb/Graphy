using System;
using System.Collections.Generic;
using System.Globalization;
using Pf.Data;
using Pf.Render;
using SkiaSharp;

namespace Pf.Plot;

public class CategoricalMapping
{
    private readonly Dictionary<string, (SKColor Color, MarkerShape Shape, LinePattern Pattern)> _categoryMap = new(StringComparer.Ordinal);
    private int _nextIndex;

    public IColumn? CategoryColumn { get; set; }

    public IReadOnlyList<SKColor> Palette { get; set; } =
    [
        new SKColor(31, 119, 180),   // Blue
        new SKColor(255, 127, 14),   // Orange
        new SKColor(44, 160, 44),    // Green
        new SKColor(214, 39, 40),    // Red
        new SKColor(148, 103, 189),  // Purple
        new SKColor(140, 86, 75),    // Brown
        new SKColor(227, 119, 194),  // Pink
        new SKColor(127, 127, 127),  // Gray
        new SKColor(188, 189, 34),   // Olive
        new SKColor(23, 190, 207)    // Cyan
    ];

    public IReadOnlyList<MarkerShape> MarkerShapes { get; set; } =
    [
        MarkerShape.Circle,
        MarkerShape.Square,
        MarkerShape.Diamond,
        MarkerShape.Triangle,
        MarkerShape.Star,
        MarkerShape.Cross,
        MarkerShape.Plus
    ];

    public IReadOnlyList<LinePattern> LinePatterns { get; set; } =
    [
        LinePattern.Solid,
        LinePattern.Dash,
        LinePattern.Dot,
        LinePattern.DashDot,
        LinePattern.DashDotDot
    ];

    public (SKColor Color, MarkerShape Shape, LinePattern Pattern) GetStyle(object? categoryValue)
    {
        string key = categoryValue switch
        {
            null => "(null)",
            double d => d.ToString("G", CultureInfo.InvariantCulture),
            _ => categoryValue.ToString() ?? "(empty)"
        };

        if (!_categoryMap.TryGetValue(key, out var style))
        {
            var color = Palette.Count > 0 ? Palette[_nextIndex % Palette.Count] : SKColors.SteelBlue;
            var shape = MarkerShapes.Count > 0 ? MarkerShapes[_nextIndex % MarkerShapes.Count] : MarkerShape.Circle;
            var pattern = LinePatterns.Count > 0 ? LinePatterns[_nextIndex % LinePatterns.Count] : LinePattern.Solid;

            style = (color, shape, pattern);
            _categoryMap[key] = style;
            _nextIndex++;
        }

        return style;
    }

    public (SKColor Color, MarkerShape Shape, LinePattern Pattern) GetStyleForIndex(int rowIndex)
    {
        if (CategoryColumn == null || rowIndex < 0 || rowIndex >= CategoryColumn.RowCount)
        {
            return GetStyle("Default");
        }

        object? val = CategoryColumn switch
        {
            TextColumn txtCol => txtCol[rowIndex],
            NativeColumn<double> dblCol => dblCol[rowIndex],
            NativeColumn<int> intCol => intCol[rowIndex],
            _ => null
        };

        return GetStyle(val);
    }
}
