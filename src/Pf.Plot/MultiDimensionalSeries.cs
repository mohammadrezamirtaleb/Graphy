using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Pf.Data;
using Pf.Render;
using SkiaSharp;

namespace Pf.Plot;

// ============================================================================
// P5-05: MULTI-DIMENSIONAL SCATTER & PARALLEL COORDINATES
// P5-06: LINKED BRUSHING
// ============================================================================

/// <summary>
/// Multi-dimensional scatter series mapping X, Y, Size, Color, and Shape columns.
/// </summary>
public class MultiDimensionalScatterSeries : PlotSeriesBase
{
    public IColumn? SizeColumn { get; set; }
    public IColumn? ColorColumn { get; set; }
    public Colormap Colormap { get; set; } = Colormap.Viridis;
    public float MinSymbolSize { get; set; } = 3.0f;
    public float MaxSymbolSize { get; set; } = 18.0f;
    public MarkerShape DefaultShape { get; set; } = MarkerShape.Circle;
    public byte Alpha { get; set; } = 220;

    public override SceneNode GenerateSceneNodes(CoordinateTransform transform)
    {
        ArgumentNullException.ThrowIfNull(transform);
        if (!IsVisible || XColumn is not NativeColumn<double> xCol || YColumn is not NativeColumn<double> yCol)
        {
            return new GroupNode();
        }

        var group = new GroupNode();
        var xs = xCol.AsReadOnlySpan();
        var ys = yCol.AsReadOnlySpan();
        int count = Math.Min(xs.Length, ys.Length);
        if (count == 0) return group;

        // Size range
        double minSizeVal = double.MaxValue, maxSizeVal = double.MinValue;
        ReadOnlySpan<double> sizeSpan = default;
        if (SizeColumn is NativeColumn<double> sCol)
        {
            sizeSpan = sCol.AsReadOnlySpan();
            for (int i = 0; i < Math.Min(count, sizeSpan.Length); i++)
            {
                double v = sizeSpan[i];
                if (double.IsFinite(v))
                {
                    minSizeVal = Math.Min(minSizeVal, v);
                    maxSizeVal = Math.Max(maxSizeVal, v);
                }
            }
        }
        if (minSizeVal >= maxSizeVal) { minSizeVal = 0; maxSizeVal = 1; }

        // Color range
        double minColorVal = double.MaxValue, maxColorVal = double.MinValue;
        ReadOnlySpan<double> colorSpan = default;
        if (ColorColumn is NativeColumn<double> cCol)
        {
            colorSpan = cCol.AsReadOnlySpan();
            for (int i = 0; i < Math.Min(count, colorSpan.Length); i++)
            {
                double v = colorSpan[i];
                if (double.IsFinite(v))
                {
                    minColorVal = Math.Min(minColorVal, v);
                    maxColorVal = Math.Max(maxColorVal, v);
                }
            }
        }
        if (minColorVal >= maxColorVal) { minColorVal = 0; maxColorVal = 1; }

        // Render each multi-dimensional marker
        for (int i = 0; i < count; i++)
        {
            if (xCol.Mask.IsMasked(i) || yCol.Mask.IsMasked(i)) continue;
            double x = xs[i], y = ys[i];
            if (!double.IsFinite(x) || !double.IsFinite(y)) continue;

            float size = (MinSymbolSize + MaxSymbolSize) / 2f;
            if (!sizeSpan.IsEmpty && i < sizeSpan.Length && double.IsFinite(sizeSpan[i]))
            {
                double normSize = Math.Clamp((sizeSpan[i] - minSizeVal) / (maxSizeVal - minSizeVal), 0.0, 1.0);
                size = MinSymbolSize + (float)(normSize * (MaxSymbolSize - MinSymbolSize));
            }

            SKColor color = SKColors.SteelBlue;
            if (!colorSpan.IsEmpty && i < colorSpan.Length && double.IsFinite(colorSpan[i]))
            {
                color = Colormap.Map(colorSpan[i], minColorVal, maxColorVal);
            }
            color = color.WithAlpha(Alpha);

            var pt = transform.ToScreen(x, y);
            group.AddChild(new MarkerNode
            {
                Points = [pt],
                Shape = DefaultShape,
                Size = size,
                FillColor = color,
                StrokeColor = SKColors.Black,
                StrokeWidth = 1f
            });
        }

        return group;
    }
}

/// <summary>
/// Parallel Coordinates series visualizing multivariate records across multiple parallel vertical axes.
/// </summary>
public class ParallelCoordinatesSeries : IPlotSeries
{
    private readonly List<IColumn> _dimensionColumns = [];

    public string Name { get; set; } = "ParallelCoordinates";
    public bool IsVisible { get; set; } = true;
    public IColumn? XColumn { get; set; }
    public IColumn? YColumn { get; set; }
    public IReadOnlyList<IColumn> DimensionColumns => _dimensionColumns;
    public IColumn? GroupColorColumn { get; set; }
    public Colormap Colormap { get; set; } = Colormap.Turbo;
    public float LineWidth { get; set; } = 1.2f;
    public byte LineAlpha { get; set; } = 160;

    public event EventHandler? SeriesChanged;

    public void AddDimension(IColumn column)
    {
        ArgumentNullException.ThrowIfNull(column);
        _dimensionColumns.Add(column);
        SeriesChanged?.Invoke(this, EventArgs.Empty);
    }

    public (double MinX, double MaxX, double MinY, double MaxY) GetDataBounds()
    {
        return (0, Math.Max(1, _dimensionColumns.Count - 1), 0, 1);
    }

    [SuppressMessage("Reliability", "CA2000:Dispose objects before losing scope", Justification = "PathNode takes ownership.")]
    public SceneNode GenerateSceneNodes(CoordinateTransform transform)
    {
        ArgumentNullException.ThrowIfNull(transform);
        if (!IsVisible || _dimensionColumns.Count < 2) return new GroupNode();

        var group = new GroupNode();
        int dCount = _dimensionColumns.Count;
        int rowCount = int.MaxValue;
        var minVals = new double[dCount];
        var maxVals = new double[dCount];

        for (int d = 0; d < dCount; d++)
        {
            rowCount = Math.Min(rowCount, _dimensionColumns[d].RowCount);
            minVals[d] = double.MaxValue;
            maxVals[d] = double.MinValue;

            if (_dimensionColumns[d] is NativeColumn<double> nc)
            {
                var span = nc.AsReadOnlySpan();
                for (int i = 0; i < span.Length; i++)
                {
                    double v = span[i];
                    if (double.IsFinite(v))
                    {
                        minVals[d] = Math.Min(minVals[d], v);
                        maxVals[d] = Math.Max(maxVals[d], v);
                    }
                }
            }
            if (minVals[d] >= maxVals[d]) { minVals[d] = 0; maxVals[d] = 1; }
        }

        if (rowCount == int.MaxValue || rowCount == 0) return group;

        float axisSpacing = transform.DataArea.Width / (dCount - 1);
        float topY = transform.DataArea.Top + 20f;
        float bottomY = transform.DataArea.Bottom - 20f;
        float axisHeight = bottomY - topY;

        // Draw parallel vertical axes and column titles
        for (int d = 0; d < dCount; d++)
        {
            float axX = transform.DataArea.Left + d * axisSpacing;
            var axisPath = new SKPath();
            axisPath.MoveTo(axX, topY);
            axisPath.LineTo(axX, bottomY);

            group.AddChild(new PathNode { Path = axisPath, StrokeColor = SKColors.DarkSlateGray, StrokeWidth = 1.5f });

            // Dimension header name
            group.AddChild(new TextNode
            {
                Text = _dimensionColumns[d].Name,
                Position = new SKPoint(axX - 15f, topY - 6f),
                TextSize = 10f,
                Color = SKColors.Black
            });
        }

        // Draw polylines for each observation row
        for (int i = 0; i < rowCount; i++)
        {
            var linePath = new SKPath();
            bool valid = true;

            for (int d = 0; d < dCount; d++)
            {
                if (_dimensionColumns[d].Mask.IsMasked(i)) { valid = false; break; }
                double val = 0;
                if (_dimensionColumns[d] is NativeColumn<double> nc) val = nc[i];
                if (!double.IsFinite(val)) { valid = false; break; }

                double norm = Math.Clamp((val - minVals[d]) / (maxVals[d] - minVals[d]), 0.0, 1.0);
                float px = transform.DataArea.Left + d * axisSpacing;
                float py = bottomY - (float)(norm * axisHeight);

                if (d == 0) linePath.MoveTo(px, py);
                else linePath.LineTo(px, py);
            }

            if (!valid) continue;

            SKColor rowColor = SKColors.SteelBlue;
            if (GroupColorColumn is NativeColumn<double> gc && i < gc.RowCount)
            {
                rowColor = Colormap.Map(gc[i], 0, 1);
            }
            rowColor = rowColor.WithAlpha(LineAlpha);

            group.AddChild(new PathNode
            {
                Path = linePath,
                StrokeColor = rowColor,
                StrokeWidth = LineWidth,
                IsAntialias = true
            });
        }

        return group;
    }
}

/// <summary>
/// Linked Brushing Controller: synchronizes graphical selection with worksheet row masking and highlighting.
/// </summary>
public sealed class LinkedBrushingController
{
    private readonly GraphModel _graph;
    private readonly Worksheet _worksheet;

    public event EventHandler? SelectionSynchronized;

    public LinkedBrushingController(GraphModel graph, Worksheet worksheet)
    {
        _graph = graph ?? throw new ArgumentNullException(nameof(graph));
        _worksheet = worksheet ?? throw new ArgumentNullException(nameof(worksheet));
    }

    /// <summary>
    /// Selects / brushes data points inside a screen selection rectangle, highlighting them in the worksheet.
    /// </summary>
    public int BrushScreenRect(SKRect screenRect, CoordinateTransform transform)
    {
        ArgumentNullException.ThrowIfNull(transform);

        int selectedCount = 0;
        var selectedRows = new List<int>();

        foreach (var layer in _graph.Layers)
        {
            foreach (var series in layer.Series)
            {
                if (series.XColumn is NativeColumn<double> xCol && series.YColumn is NativeColumn<double> yCol)
                {
                    int n = Math.Min(xCol.RowCount, yCol.RowCount);
                    for (int i = 0; i < n; i++)
                    {
                        var pt = transform.ToScreen(xCol[i], yCol[i]);
                        if (screenRect.Contains(pt))
                        {
                            selectedRows.Add(i);
                            selectedCount++;
                        }
                    }
                }
            }
        }

        if (selectedRows.Count > 0)
        {
            _worksheet.Selection.Clear();
            int minRow = int.MaxValue, maxRow = int.MinValue;
            foreach (int r in selectedRows)
            {
                minRow = Math.Min(minRow, r);
                maxRow = Math.Max(maxRow, r);
            }
            _worksheet.Selection.SetRange(new CellRange(minRow, 0, maxRow, Math.Max(0, _worksheet.ColumnCount - 1)));
            SelectionSynchronized?.Invoke(this, EventArgs.Empty);
        }

        return selectedCount;
    }

    /// <summary>
    /// Masks all points currently brushed/selected on the graph.
    /// </summary>
    public void MaskBrushedPoints(SKRect screenRect, CoordinateTransform transform)
    {
        ArgumentNullException.ThrowIfNull(transform);

        foreach (var layer in _graph.Layers)
        {
            foreach (var series in layer.Series)
            {
                if (series.XColumn is NativeColumn<double> xCol && series.YColumn is NativeColumn<double> yCol)
                {
                    int n = Math.Min(xCol.RowCount, yCol.RowCount);
                    for (int i = 0; i < n; i++)
                    {
                        var pt = transform.ToScreen(xCol[i], yCol[i]);
                        if (screenRect.Contains(pt))
                        {
                            yCol.Mask.SetMasked(i, true);
                        }
                    }
                }
            }
        }

        _graph.Touch();
        SelectionSynchronized?.Invoke(this, EventArgs.Empty);
    }
}
