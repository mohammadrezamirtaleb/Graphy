using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Pf.Render;
using SkiaSharp;

namespace Pf.Plot;

public enum PanelLetteringFormat
{
    None,
    LowerParens, // (a), (b), (c)
    UpperParens, // (A), (B), (C)
    UpperBold,   // A, B, C
    LowerBold    // a, b, c
}

public class PanelCellDefinition
{
    public int Row { get; set; }
    public int Column { get; set; }
    public int RowSpan { get; set; } = 1;
    public int ColSpan { get; set; } = 1;

    public PanelCellDefinition() { }

    public PanelCellDefinition(int row, int col, int rowSpan = 1, int colSpan = 1)
    {
        Row = row;
        Column = col;
        RowSpan = rowSpan;
        ColSpan = colSpan;
    }
}

public class MultiPanelGridConfig
{
    public int Rows { get; set; } = 2;
    public int Columns { get; set; } = 2;

    public float LeftMargin { get; set; } = 0.08f;
    public float RightMargin { get; set; } = 0.04f;
    public float TopMargin { get; set; } = 0.06f;
    public float BottomMargin { get; set; } = 0.08f;

    public float HorizontalGap { get; set; } = 0.06f;
    public float VerticalGap { get; set; } = 0.06f;

    public PanelLetteringFormat LetteringFormat { get; set; } = PanelLetteringFormat.LowerParens;
    public PanelLabelPlacement LabelPlacement { get; set; } = PanelLabelPlacement.InsideTopLeft;
    public bool StackedSharedX { get; set; }

    public IReadOnlyList<PanelCellDefinition>? Cells { get; set; }
}

public static class MultiPanelLayout
{
    public static string FormatPanelLetter(int index, PanelLetteringFormat format)
    {
        if (format == PanelLetteringFormat.None || index < 0) return string.Empty;

        char lowerChar = (char)('a' + (index % 26));
        char upperChar = (char)('A' + (index % 26));

        return format switch
        {
            PanelLetteringFormat.LowerParens => string.Format(CultureInfo.InvariantCulture, "({0})", lowerChar),
            PanelLetteringFormat.UpperParens => string.Format(CultureInfo.InvariantCulture, "({0})", upperChar),
            PanelLetteringFormat.UpperBold => upperChar.ToString(),
            PanelLetteringFormat.LowerBold => lowerChar.ToString(),
            _ => string.Empty
        };
    }

    public static void ApplyGridLayout(GraphModel graph, MultiPanelGridConfig config)
    {
        ArgumentNullException.ThrowIfNull(graph);
        ArgumentNullException.ThrowIfNull(config);

        if (config.Rows < 1) throw new ArgumentOutOfRangeException(nameof(config), "Rows must be at least 1.");
        if (config.Columns < 1) throw new ArgumentOutOfRangeException(nameof(config), "Columns must be at least 1.");

        int totalNeeded = config.Cells?.Count ?? (config.Rows * config.Columns);
        while (graph.Layers.Count < totalNeeded)
        {
            var layer = new GraphLayer(string.Format(CultureInfo.InvariantCulture, "Layer {0}", graph.Layers.Count + 1))
            {
                ParentGraph = graph
            };
            graph.Layers.Add(layer);
        }

        float totalAvailableW = 1.0f - config.LeftMargin - config.RightMargin - ((config.Columns - 1) * config.HorizontalGap);
        float cellW = Math.Max(0.01f, totalAvailableW / config.Columns);

        float totalAvailableH = 1.0f - config.TopMargin - config.BottomMargin - ((config.Rows - 1) * config.VerticalGap);
        float cellH = Math.Max(0.01f, totalAvailableH / config.Rows);

        for (int i = 0; i < graph.Layers.Count; i++)
        {
            var layer = graph.Layers[i];
            int row, col, rowSpan = 1, colSpan = 1;

            if (config.Cells != null && i < config.Cells.Count)
            {
                row = config.Cells[i].Row;
                col = config.Cells[i].Column;
                rowSpan = Math.Max(1, config.Cells[i].RowSpan);
                colSpan = Math.Max(1, config.Cells[i].ColSpan);
            }
            else
            {
                row = i / config.Columns;
                col = i % config.Columns;
            }

            float left = config.LeftMargin + col * (cellW + config.HorizontalGap);
            float top = config.TopMargin + row * (cellH + config.VerticalGap);
            float right = left + (colSpan * cellW) + ((colSpan - 1) * config.HorizontalGap);
            float bottom = top + (rowSpan * cellH) + ((rowSpan - 1) * config.VerticalGap);

            layer.NormalizedBounds = new SKRect(left, top, right, bottom);

            // Auto-lettering
            if (config.LetteringFormat != PanelLetteringFormat.None)
            {
                layer.PanelLabel = FormatPanelLetter(i, config.LetteringFormat);
                layer.PanelLabelPlacement = config.LabelPlacement;
            }

            // If stacked shared-X in a single column
            if (config.StackedSharedX && config.Columns == 1)
            {
                bool isBottomMost = (row + rowSpan >= config.Rows);
                var bottomLayer = graph.Layers.Last();

                if (!isBottomMost)
                {
                    layer.BottomAxis.ShowTickLabels = false;
                    layer.BottomAxis.Title = string.Empty;
                    layer.BottomAxis.Linkage = AxisLinkage.CreateIdentical(bottomLayer.BottomAxis);
                }
                else
                {
                    layer.BottomAxis.ShowTickLabels = true;
                    layer.BottomAxis.Linkage = null;
                }
            }
        }

        graph.Touch();
    }

    public static void ApplyStackedSharedX(
        GraphModel graph,
        PanelLetteringFormat lettering = PanelLetteringFormat.LowerParens,
        float verticalGap = 0.02f)
    {
        ArgumentNullException.ThrowIfNull(graph);
        int rows = Math.Max(1, graph.Layers.Count);

        var config = new MultiPanelGridConfig
        {
            Rows = rows,
            Columns = 1,
            VerticalGap = verticalGap,
            HorizontalGap = 0f,
            StackedSharedX = true,
            LetteringFormat = lettering,
            LabelPlacement = PanelLabelPlacement.InsideTopLeft
        };

        ApplyGridLayout(graph, config);
    }

    public static void ApplyAutoLettering(
        GraphModel graph,
        PanelLetteringFormat format = PanelLetteringFormat.LowerParens,
        PanelLabelPlacement placement = PanelLabelPlacement.InsideTopLeft)
    {
        ArgumentNullException.ThrowIfNull(graph);

        for (int i = 0; i < graph.Layers.Count; i++)
        {
            var layer = graph.Layers[i];
            layer.PanelLabel = FormatPanelLetter(i, format);
            layer.PanelLabelPlacement = placement;
        }

        graph.Touch();
    }
}
