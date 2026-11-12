using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using Pf.Data;
using Pf.Render;
using SkiaSharp;

namespace Pf.Plot;

public interface IPlotSeries
{
    string Name { get; set; }
    bool IsVisible { get; set; }
    IColumn? XColumn { get; set; }
    IColumn? YColumn { get; set; }
    event EventHandler? SeriesChanged;
    (double MinX, double MaxX, double MinY, double MaxY) GetDataBounds();
    SceneNode GenerateSceneNodes(CoordinateTransform transform);
}

public abstract class PlotSeriesBase : IPlotSeries
{
    private IColumn? _xColumn;
    private IColumn? _yColumn;

    public string Name { get; set; } = string.Empty;
    public bool IsVisible { get; set; } = true;
    public ErrorBarConfig ErrorBars { get; set; } = new();

    public IColumn? XColumn
    {
        get => _xColumn;
        set
        {
            if (_xColumn != value)
            {
                if (_xColumn != null) _xColumn.DataChanged -= OnColumnDataChanged;
                _xColumn = value;
                if (_xColumn != null) _xColumn.DataChanged += OnColumnDataChanged;
                NotifySeriesChanged();
            }
        }
    }

    public IColumn? YColumn
    {
        get => _yColumn;
        set
        {
            if (_yColumn != value)
            {
                if (_yColumn != null) _yColumn.DataChanged -= OnColumnDataChanged;
                _yColumn = value;
                if (_yColumn != null) _yColumn.DataChanged += OnColumnDataChanged;
                NotifySeriesChanged();
            }
        }
    }

    public event EventHandler? SeriesChanged;

    protected void NotifySeriesChanged()
    {
        SeriesChanged?.Invoke(this, EventArgs.Empty);
    }

    private void OnColumnDataChanged(object? sender, EventArgs e)
    {
        NotifySeriesChanged();
    }

    public virtual (double MinX, double MaxX, double MinY, double MaxY) GetDataBounds()
    {
        if (YColumn == null || YColumn.RowCount == 0)
        {
            return (0.0, 1.0, 0.0, 1.0);
        }

        int count = YColumn.RowCount;
        double minX = double.MaxValue, maxX = double.MinValue;
        double minY = double.MaxValue, maxY = double.MinValue;

        for (int i = 0; i < count; i++)
        {
            if (YColumn.Mask.IsMasked(i)) continue;

            double x = i;
            if (XColumn is NativeColumn<double> xCol && i < xCol.RowCount)
            {
                x = xCol[i];
            }

            double y = 0.0;
            if (YColumn is NativeColumn<double> yCol)
            {
                y = yCol[i];
            }

            if (!double.IsNaN(x) && !double.IsInfinity(x))
            {
                minX = Math.Min(minX, x);
                maxX = Math.Max(maxX, x);
            }

            if (!double.IsNaN(y) && !double.IsInfinity(y))
            {
                minY = Math.Min(minY, y);
                maxY = Math.Max(maxY, y);
            }
        }

        if (minX > maxX) { minX = 0.0; maxX = 1.0; }
        if (minY > maxY) { minY = 0.0; maxY = 1.0; }

        if (ErrorBars.Direction != ErrorBarDirection.None)
        {
            (minX, maxX, minY, maxY) = ErrorBars.ExpandBounds(XColumn, YColumn, minX, maxX, minY, maxY);
        }

        return (minX, maxX, minY, maxY);
    }

    public abstract SceneNode GenerateSceneNodes(CoordinateTransform transform);
}

public class LineSeries : PlotSeriesBase
{
    public SKColor Color { get; set; } = SKColors.SteelBlue;
    public float StrokeWidth { get; set; } = 2f;
    public LinePattern Pattern { get; set; } = LinePattern.Solid;
    public bool IsAntialias { get; set; } = true;
    public bool UseDecimation { get; set; } = true;
    public AreaFillConfig AreaFill { get; set; } = new();

    [SuppressMessage("Reliability", "CA2000:Dispose objects before losing scope", Justification = "PathNode takes ownership of created SKPath.")]
    public override SceneNode GenerateSceneNodes(CoordinateTransform transform)
    {
        ArgumentNullException.ThrowIfNull(transform);
        if (!IsVisible || YColumn == null || YColumn.RowCount == 0) return new GroupNode();

        int count = YColumn.RowCount;
        var path = new SKPath();

        if (XColumn is NativeColumn<double> xCol && YColumn is NativeColumn<double> yCol)
        {
            var xSpan = xCol.AsReadOnlySpan();
            var ySpan = yCol.AsReadOnlySpan();
            int ptCount = Math.Min(xSpan.Length, ySpan.Length);

            if (ptCount > 3000 && UseDecimation && transform.DataArea.Width > 10)
            {
                // M4 decimation to screen pixels for ultra-fast rendering (zero heap copy)
                var decimated = M4Decimator.Decimate(xSpan[..ptCount], ySpan[..ptCount], transform.XScale.Min, transform.XScale.Max, (int)transform.DataArea.Width);

                if (decimated.Length > 0)
                {
                    path.MoveTo(transform.ToScreen(decimated[0].X, decimated[0].Y));
                    for (int i = 1; i < decimated.Length; i++)
                    {
                        path.LineTo(transform.ToScreen(decimated[i].X, decimated[i].Y));
                    }
                }
            }
            else
            {
                bool first = true;
                for (int i = 0; i < ptCount; i++)
                {
                    if (yCol.Mask.IsMasked(i)) { first = true; continue; }
                    var pt = transform.ToScreen(xSpan[i], ySpan[i]);
                    if (first) { path.MoveTo(pt); first = false; }
                    else { path.LineTo(pt); }
                }
            }
        }
        else if (YColumn is NativeColumn<double> yColOnly)
        {
            var ySpan = yColOnly.AsReadOnlySpan();
            bool first = true;
            for (int i = 0; i < ySpan.Length; i++)
            {
                if (yColOnly.Mask.IsMasked(i)) { first = true; continue; }
                var pt = transform.ToScreen(i, ySpan[i]);
                if (first) { path.MoveTo(pt); first = false; }
                else { path.LineTo(pt); }
            }
        }

        var linePathNode = new PathNode
        {
            Path = path,
            StrokeColor = Color,
            StrokeWidth = StrokeWidth,
            DashPattern = LinePatterns.GetDashIntervals(Pattern),
            IsAntialias = IsAntialias
        };

        if (AreaFill.Mode == FillMode.None && ErrorBars.Direction == ErrorBarDirection.None)
        {
            return linePathNode;
        }

        var group = new GroupNode();

        // Area fill under curve or between curves
        if (AreaFill.Mode != FillMode.None)
        {
            group.AddChild(AreaFill.GenerateFillNodes(transform, XColumn, YColumn));
        }

        group.AddChild(linePathNode);

        // Error bars
        if (ErrorBars.Direction != ErrorBarDirection.None)
        {
            group.AddChild(ErrorBars.GenerateSceneNodes(transform, XColumn, YColumn));
        }

        return group;
    }
}

public class ScatterSeries : PlotSeriesBase
{
    public MarkerShape Shape { get; set; } = MarkerShape.Circle;
    public float Size { get; set; } = 6f;
    public SKColor FillColor { get; set; } = SKColors.SteelBlue;
    public SKColor StrokeColor { get; set; } = SKColors.Black;
    public float StrokeWidth { get; set; } = 1f;

    public IColumn? ColorColumn { get; set; }
    public Colormap? Colormap { get; set; }
    public double? ColorMin { get; set; }
    public double? ColorMax { get; set; }
    public CategoricalMapping? CategoricalMapping { get; set; }

    public override SceneNode GenerateSceneNodes(CoordinateTransform transform)
    {
        ArgumentNullException.ThrowIfNull(transform);
        if (!IsVisible || YColumn == null || YColumn.RowCount == 0) return new GroupNode();

        var group = new GroupNode();
        int count = YColumn.RowCount;

        // Categorical mapping mode
        if (CategoricalMapping != null)
        {
            var groups = new Dictionary<(SKColor Color, MarkerShape Shape), List<SKPoint>>();

            for (int i = 0; i < count; i++)
            {
                if (YColumn.Mask.IsMasked(i)) continue;

                double x = (XColumn is NativeColumn<double> xc && i < xc.RowCount) ? xc[i] : i;
                double y = (YColumn is NativeColumn<double> yc) ? yc[i] : 0.0;
                var pt = transform.ToScreen(x, y);

                var (catColor, catShape, _) = CategoricalMapping.GetStyleForIndex(i);
                var key = (catColor, catShape);

                if (!groups.TryGetValue(key, out var list))
                {
                    list = [];
                    groups[key] = list;
                }
                list.Add(pt);
            }

            foreach (var kvp in groups)
            {
                group.AddChild(new MarkerNode
                {
                    Points = kvp.Value.ToArray(),
                    Shape = kvp.Key.Shape,
                    Size = Size,
                    FillColor = kvp.Key.Color,
                    StrokeColor = StrokeColor,
                    StrokeWidth = StrokeWidth
                });
            }
        }
        // Continuous colormap mode
        else if (Colormap != null && ColorColumn is NativeColumn<double> colorData)
        {
            double cMin = ColorMin ?? double.MaxValue;
            double cMax = ColorMax ?? double.MinValue;

            if (!ColorMin.HasValue || !ColorMax.HasValue)
            {
                var span = colorData.AsReadOnlySpan();
                for (int i = 0; i < span.Length; i++)
                {
                    if (colorData.Mask.IsMasked(i)) continue;
                    double v = span[i];
                    if (!double.IsNaN(v) && !double.IsInfinity(v))
                    {
                        if (!ColorMin.HasValue) cMin = Math.Min(cMin, v);
                        if (!ColorMax.HasValue) cMax = Math.Max(cMax, v);
                    }
                }
            }
            if (cMin > cMax) { cMin = 0.0; cMax = 1.0; }

            // Group into color bins for high performance batch marker rendering
            var colorGroups = new Dictionary<SKColor, List<SKPoint>>();
            var colorSpan = colorData.AsReadOnlySpan();

            for (int i = 0; i < count; i++)
            {
                if (YColumn.Mask.IsMasked(i)) continue;

                double x = (XColumn is NativeColumn<double> xc && i < xc.RowCount) ? xc[i] : i;
                double y = (YColumn is NativeColumn<double> yc) ? yc[i] : 0.0;
                double cVal = i < colorSpan.Length ? colorSpan[i] : 0.0;

                SKColor ptColor = Colormap.Map(cVal, cMin, cMax);
                var pt = transform.ToScreen(x, y);

                if (!colorGroups.TryGetValue(ptColor, out var list))
                {
                    list = [];
                    colorGroups[ptColor] = list;
                }
                list.Add(pt);
            }

            foreach (var kvp in colorGroups)
            {
                group.AddChild(new MarkerNode
                {
                    Points = kvp.Value.ToArray(),
                    Shape = Shape,
                    Size = Size,
                    FillColor = kvp.Key,
                    StrokeColor = StrokeColor,
                    StrokeWidth = StrokeWidth
                });
            }
        }
        else
        {
            // Standard single-color scatter series
            var points = new List<SKPoint>(count);

            if (XColumn is NativeColumn<double> xCol && YColumn is NativeColumn<double> yCol)
            {
                var xSpan = xCol.AsReadOnlySpan();
                var ySpan = yCol.AsReadOnlySpan();
                int ptCount = Math.Min(xSpan.Length, ySpan.Length);

                for (int i = 0; i < ptCount; i++)
                {
                    if (yCol.Mask.IsMasked(i)) continue;
                    points.Add(transform.ToScreen(xSpan[i], ySpan[i]));
                }
            }
            else if (YColumn is NativeColumn<double> yColOnly)
            {
                var ySpan = yColOnly.AsReadOnlySpan();
                for (int i = 0; i < ySpan.Length; i++)
                {
                    if (yColOnly.Mask.IsMasked(i)) continue;
                    points.Add(transform.ToScreen(i, ySpan[i]));
                }
            }

            var markerNode = new MarkerNode
            {
                Points = points.ToArray(),
                Shape = Shape,
                Size = Size,
                FillColor = FillColor,
                StrokeColor = StrokeColor,
                StrokeWidth = StrokeWidth
            };

            if (ErrorBars.Direction == ErrorBarDirection.None)
            {
                return markerNode;
            }

            group.AddChild(markerNode);
        }

        // Error bars
        if (ErrorBars.Direction != ErrorBarDirection.None)
        {
            group.AddChild(ErrorBars.GenerateSceneNodes(transform, XColumn, YColumn));
        }

        return group;
    }
}

public class LineAndSymbolSeries : PlotSeriesBase
{
    public SKColor LineColor { get; set; } = SKColors.SteelBlue;
    public float LineWidth { get; set; } = 2f;
    public MarkerShape SymbolShape { get; set; } = MarkerShape.Circle;
    public float SymbolSize { get; set; } = 6f;
    public SKColor SymbolFillColor { get; set; } = SKColors.White;
    public SKColor SymbolStrokeColor { get; set; } = SKColors.SteelBlue;
    public float SymbolStrokeWidth { get; set; } = 1.5f;

    public override SceneNode GenerateSceneNodes(CoordinateTransform transform)
    {
        ArgumentNullException.ThrowIfNull(transform);
        var group = new GroupNode();

        var line = new LineSeries
        {
            XColumn = XColumn,
            YColumn = YColumn,
            Color = LineColor,
            StrokeWidth = LineWidth,
            IsVisible = IsVisible
        };
        group.AddChild(line.GenerateSceneNodes(transform));

        var scatter = new ScatterSeries
        {
            XColumn = XColumn,
            YColumn = YColumn,
            Shape = SymbolShape,
            Size = SymbolSize,
            FillColor = SymbolFillColor,
            StrokeColor = SymbolStrokeColor,
            StrokeWidth = SymbolStrokeWidth,
            IsVisible = IsVisible
        };
        group.AddChild(scatter.GenerateSceneNodes(transform));

        return group;
    }
}

public enum BarOrientation
{
    Vertical,
    Horizontal
}

public class BarSeries : PlotSeriesBase
{
    public BarOrientation Orientation { get; set; } = BarOrientation.Vertical;
    public float BarWidthRatio { get; set; } = 0.7f;
    public SKColor FillColor { get; set; } = SKColors.SteelBlue;
    public SKColor StrokeColor { get; set; } = SKColors.DarkSlateBlue;
    public float StrokeWidth { get; set; } = 1f;
    public double BaseValue { get; set; }
    public int SeriesIndex { get; set; }
    public int TotalSeriesCount { get; set; } = 1;
    public bool IsStacked { get; set; }

    public override (double MinX, double MaxX, double MinY, double MaxY) GetDataBounds()
    {
        var (minX, maxX, minY, maxY) = base.GetDataBounds();
        minY = Math.Min(minY, BaseValue);
        maxY = Math.Max(maxY, BaseValue);
        return Orientation == BarOrientation.Horizontal
            ? (minY, maxY, minX, maxX)
            : (minX, maxX, minY, maxY);
    }

    public override SceneNode GenerateSceneNodes(CoordinateTransform transform)
    {
        ArgumentNullException.ThrowIfNull(transform);
        if (!IsVisible || YColumn == null || YColumn.RowCount == 0) return new GroupNode();

        var group = new GroupNode();
        int count = YColumn.RowCount;

        if (YColumn is NativeColumn<double> yCol)
        {
            var ySpan = yCol.AsReadOnlySpan();
            var xSpan = (XColumn is NativeColumn<double> xc) ? xc.AsReadOnlySpan() : default;

            float slotWidth = Orientation == BarOrientation.Vertical
                ? (transform.DataArea.Width / Math.Max(1, count))
                : (transform.DataArea.Height / Math.Max(1, count));

            float subBarWidth = slotWidth * BarWidthRatio / Math.Max(1, TotalSeriesCount);
            float seriesOffset = IsStacked ? 0f : (SeriesIndex - ((TotalSeriesCount - 1) / 2f)) * subBarWidth;

            for (int i = 0; i < ySpan.Length; i++)
            {
                if (yCol.Mask.IsMasked(i)) continue;

                double xVal = xSpan.IsEmpty ? i : (i < xSpan.Length ? xSpan[i] : i);
                double yVal = ySpan[i];

                if (!double.IsFinite(xVal) || !double.IsFinite(yVal)) continue;

                SKRect barRect;
                if (Orientation == BarOrientation.Vertical)
                {
                    float screenXCenter = transform.ToScreenX(xVal) + seriesOffset;
                    float screenYTop = transform.ToScreenY(yVal);
                    float screenYBase = transform.ToScreenY(BaseValue);

                    float left = screenXCenter - (subBarWidth / 2f);
                    float right = screenXCenter + (subBarWidth / 2f);
                    float top = Math.Min(screenYTop, screenYBase);
                    float bottom = Math.Max(screenYTop, screenYBase);

                    barRect = new SKRect(left, top, right, bottom);
                }
                else
                {
                    float screenYCenter = transform.ToScreenY(xVal) + seriesOffset;
                    float screenXRight = transform.ToScreenX(yVal);
                    float screenXBase = transform.ToScreenX(BaseValue);

                    float top = screenYCenter - (subBarWidth / 2f);
                    float bottom = screenYCenter + (subBarWidth / 2f);
                    float left = Math.Min(screenXRight, screenXBase);
                    float right = Math.Max(screenXRight, screenXBase);

                    barRect = new SKRect(left, top, right, bottom);
                }

                group.AddChild(new RectNode
                {
                    Rect = barRect,
                    FillColor = FillColor,
                    StrokeColor = StrokeColor,
                    StrokeWidth = StrokeWidth
                });
            }
        }

        if (ErrorBars.Direction != ErrorBarDirection.None)
        {
            group.AddChild(ErrorBars.GenerateSceneNodes(transform, XColumn, YColumn));
        }

        return group;
    }
}
