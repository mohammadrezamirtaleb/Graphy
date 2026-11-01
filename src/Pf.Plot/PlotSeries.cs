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

        return (minX, maxX, minY, maxY);
    }

    public abstract SceneNode GenerateSceneNodes(CoordinateTransform transform);
}

public class LineSeries : PlotSeriesBase
{
    public SKColor Color { get; set; } = SKColors.SteelBlue;
    public float StrokeWidth { get; set; } = 2f;
    public bool IsAntialias { get; set; } = true;
    public bool UseDecimation { get; set; } = true;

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
                // M4 decimation to screen pixels for ultra-fast rendering
                double[] xArr = xSpan[..ptCount].ToArray();
                double[] yArr = ySpan[..ptCount].ToArray();
                var decimated = M4Decimator.Decimate(xArr, yArr, transform.XScale.Min, transform.XScale.Max, (int)transform.DataArea.Width);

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

        return new PathNode
        {
            Path = path,
            StrokeColor = Color,
            StrokeWidth = StrokeWidth,
            IsAntialias = IsAntialias
        };
    }
}

public class ScatterSeries : PlotSeriesBase
{
    public MarkerShape Shape { get; set; } = MarkerShape.Circle;
    public float Size { get; set; } = 6f;
    public SKColor FillColor { get; set; } = SKColors.SteelBlue;
    public SKColor StrokeColor { get; set; } = SKColors.Black;
    public float StrokeWidth { get; set; } = 1f;

    public override SceneNode GenerateSceneNodes(CoordinateTransform transform)
    {
        ArgumentNullException.ThrowIfNull(transform);
        if (!IsVisible || YColumn == null || YColumn.RowCount == 0) return new GroupNode();

        int count = YColumn.RowCount;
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

        return new MarkerNode
        {
            Points = points.ToArray(),
            Shape = Shape,
            Size = Size,
            FillColor = FillColor,
            StrokeColor = StrokeColor,
            StrokeWidth = StrokeWidth
        };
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

        return group;
    }
}
