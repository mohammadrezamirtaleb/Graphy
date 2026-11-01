using System;
using System.Collections.ObjectModel;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Pf.Core;
using Pf.Data;
using Pf.Render;
using SkiaSharp;

namespace Pf.Plot;

public enum GraphToolMode
{
    Select,
    ZoomRect,
    Pan,
    DataReader,
    ScreenReader,
    DataSelector
}

public readonly record struct DataPointHitResult(
    IPlotSeries Series,
    int Index,
    double DataX,
    double DataY,
    SKPoint ScreenPoint,
    double DistancePixels);

public class SelectedSeriesPoints
{
    public IPlotSeries Series { get; }
    public Collection<int> Indices { get; } = [];

    public SelectedSeriesPoints(IPlotSeries series)
    {
        Series = series ?? throw new ArgumentNullException(nameof(series));
    }
}

public class ActiveHitChangedEventArgs(DataPointHitResult? hit) : EventArgs
{
    public DataPointHitResult? Hit { get; } = hit;
}

public class CursorCoordinatesChangedEventArgs(double x, double y) : EventArgs
{
    public double X { get; } = x;
    public double Y { get; } = y;
}

public class ZoomAxesRangeCommand : IRepeatableCommand
{
    private readonly GraphModel _graph;
    private readonly double _oldMinX, _oldMaxX, _oldMinY, _oldMaxY;
    private readonly double _newMinX, _newMaxX, _newMinY, _newMaxY;

    public string Description => "Zoom / Pan Axes";

    public ZoomAxesRangeCommand(
        GraphModel graph,
        double oldMinX, double oldMaxX, double oldMinY, double oldMaxY,
        double newMinX, double newMaxX, double newMinY, double newMaxY)
    {
        _graph = graph ?? throw new ArgumentNullException(nameof(graph));
        _oldMinX = oldMinX;
        _oldMaxX = oldMaxX;
        _oldMinY = oldMinY;
        _oldMaxY = oldMaxY;
        _newMinX = newMinX;
        _newMaxX = newMaxX;
        _newMinY = newMinY;
        _newMaxY = newMaxY;
    }

    public void Do()
    {
        _graph.BottomAxis.Scale.Min = _newMinX;
        _graph.BottomAxis.Scale.Max = _newMaxX;
        _graph.LeftAxis.Scale.Min = _newMinY;
        _graph.LeftAxis.Scale.Max = _newMaxY;
        _graph.Touch();
    }

    public void Undo()
    {
        _graph.BottomAxis.Scale.Min = _oldMinX;
        _graph.BottomAxis.Scale.Max = _oldMaxX;
        _graph.LeftAxis.Scale.Min = _oldMinY;
        _graph.LeftAxis.Scale.Max = _oldMaxY;
        _graph.Touch();
    }

    public bool TryMerge(ICommand nextCommand)
    {
        return false;
    }

    public ICommand? CreateRepeatCommand(object? currentTarget)
    {
        var targetGraph = currentTarget as GraphModel ?? _graph;
        return new ZoomAxesRangeCommand(
            targetGraph,
            targetGraph.BottomAxis.Scale.Min, targetGraph.BottomAxis.Scale.Max,
            targetGraph.LeftAxis.Scale.Min, targetGraph.LeftAxis.Scale.Max,
            _newMinX, _newMaxX, _newMinY, _newMaxY);
    }

    public string ToScript()
    {
        return string.Format(
            CultureInfo.InvariantCulture,
            "graph(\"{0}\").SetRanges({1:G9}, {2:G9}, {3:G9}, {4:G9});",
            _graph.Name, _newMinX, _newMaxX, _newMinY, _newMaxY);
    }
}

public class GraphInteractionController
{
    public GraphModel Graph { get; }
    public CommandManager? CommandManager { get; set; }

    public GraphToolMode ActiveTool { get; set; } = GraphToolMode.Select;
    public bool IsDragging { get; private set; }
    public SKPoint DragStart { get; private set; }
    public SKPoint CurrentPoint { get; private set; }
    public DataPointHitResult? ActiveHit { get; set; }

    public Collection<SelectedSeriesPoints> SelectedPoints { get; } = [];

    public event EventHandler<ActiveHitChangedEventArgs>? ActiveHitChanged;
    public event EventHandler<CursorCoordinatesChangedEventArgs>? CursorCoordinatesChanged;

    public GraphInteractionController(GraphModel graph, CommandManager? commandManager = null)
    {
        Graph = graph ?? throw new ArgumentNullException(nameof(graph));
        CommandManager = commandManager;
    }

    public void StartDrag(float screenX, float screenY, bool isMiddleButton = false)
    {
        DragStart = new SKPoint(screenX, screenY);
        CurrentPoint = DragStart;
        IsDragging = true;

        if (isMiddleButton)
        {
            return;
        }

        if (ActiveTool == GraphToolMode.DataReader)
        {
            ActiveHit = FindNearestPoint(screenX, screenY);
            ActiveHitChanged?.Invoke(this, new ActiveHitChangedEventArgs(ActiveHit));
        }
        else if (ActiveTool == GraphToolMode.DataSelector)
        {
            SelectedPoints.Clear();
        }

        Graph.OverlayNode = GenerateOverlayNode();
        Graph.Touch();
    }

    public void UpdateDrag(float screenX, float screenY, bool isMiddleButton = false)
    {
        if (!IsDragging)
        {
            UpdateCursor(screenX, screenY);
            return;
        }

        if (ActiveTool == GraphToolMode.Pan || isMiddleButton)
        {
            float dx = screenX - CurrentPoint.X;
            float dy = screenY - CurrentPoint.Y;
            CurrentPoint = new SKPoint(screenX, screenY);
            PanByPixelsInternal(dx, dy);
        }
        else
        {
            CurrentPoint = new SKPoint(screenX, screenY);
            if (ActiveTool == GraphToolMode.DataReader)
            {
                ActiveHit = FindNearestPoint(screenX, screenY);
                ActiveHitChanged?.Invoke(this, new ActiveHitChangedEventArgs(ActiveHit));
            }
        }

        NotifyCoordinates(screenX, screenY);
        Graph.OverlayNode = GenerateOverlayNode();
        Graph.Touch();
    }

    public bool EndDrag(float screenX, float screenY, bool isMiddleButton = false)
    {
        if (!IsDragging) return false;

        CurrentPoint = new SKPoint(screenX, screenY);
        bool handled = false;

        if (ActiveTool == GraphToolMode.Pan || isMiddleButton)
        {
            handled = true;
        }
        else if (ActiveTool == GraphToolMode.ZoomRect)
        {
            float left = Math.Min(DragStart.X, screenX);
            float right = Math.Max(DragStart.X, screenX);
            float top = Math.Min(DragStart.Y, screenY);
            float bottom = Math.Max(DragStart.Y, screenY);

            if (right - left >= 4f && bottom - top >= 4f)
            {
                ZoomToRect(new SKRect(left, top, right, bottom));
                handled = true;
            }
        }
        else if (ActiveTool == GraphToolMode.DataSelector)
        {
            float left = Math.Min(DragStart.X, screenX);
            float right = Math.Max(DragStart.X, screenX);
            float top = Math.Min(DragStart.Y, screenY);
            float bottom = Math.Max(DragStart.Y, screenY);
            SelectPointsInRect(new SKRect(left, top, right, bottom));
            handled = true;
        }

        IsDragging = false;
        Graph.OverlayNode = GenerateOverlayNode();
        Graph.Touch();
        return handled;
    }

    public void CancelDrag()
    {
        IsDragging = false;
        Graph.OverlayNode = GenerateOverlayNode();
        Graph.Touch();
    }

    public void UpdateCursor(float screenX, float screenY)
    {
        CurrentPoint = new SKPoint(screenX, screenY);

        if (ActiveTool == GraphToolMode.DataReader)
        {
            ActiveHit = FindNearestPoint(screenX, screenY);
            ActiveHitChanged?.Invoke(this, new ActiveHitChangedEventArgs(ActiveHit));
        }

        NotifyCoordinates(screenX, screenY);
        Graph.OverlayNode = GenerateOverlayNode();
        Graph.Touch();
    }

    private void NotifyCoordinates(float screenX, float screenY)
    {
        var transform = Graph.LastTransform;
        if (transform != null && Graph.LastDataArea.Contains(screenX, screenY))
        {
            double dx = transform.ToDataX(screenX);
            double dy = transform.ToDataY(screenY);
            CursorCoordinatesChanged?.Invoke(this, new CursorCoordinatesChangedEventArgs(dx, dy));
        }
    }

    public void ZoomToRect(SKRect screenRect)
    {
        var transform = Graph.LastTransform;
        if (transform == null) return;

        double x1 = transform.ToDataX(screenRect.Left);
        double x2 = transform.ToDataX(screenRect.Right);
        double y1 = transform.ToDataY(screenRect.Bottom);
        double y2 = transform.ToDataY(screenRect.Top);

        double newMinX = Math.Min(x1, x2);
        double newMaxX = Math.Max(x1, x2);
        double newMinY = Math.Min(y1, y2);
        double newMaxY = Math.Max(y1, y2);

        if (Math.Abs(newMaxX - newMinX) < 1e-12 || Math.Abs(newMaxY - newMinY) < 1e-12) return;

        ExecuteZoomCommand(newMinX, newMaxX, newMinY, newMaxY);
    }

    public void ZoomByFactor(float screenCenterX, float screenCenterY, double factorX, double factorY)
    {
        var transform = Graph.LastTransform;
        if (transform == null) return;

        double focusDataX = transform.ToDataX(screenCenterX);
        double focusDataY = transform.ToDataY(screenCenterY);

        double curMinX = Graph.BottomAxis.Scale.Min;
        double curMaxX = Graph.BottomAxis.Scale.Max;
        double curMinY = Graph.LeftAxis.Scale.Min;
        double curMaxY = Graph.LeftAxis.Scale.Max;

        double newMinX = focusDataX - (focusDataX - curMinX) * factorX;
        double newMaxX = focusDataX + (curMaxX - focusDataX) * factorX;
        double newMinY = focusDataY - (focusDataY - curMinY) * factorY;
        double newMaxY = focusDataY + (curMaxY - focusDataY) * factorY;

        if (newMaxX <= newMinX || newMaxY <= newMinY) return;

        ExecuteZoomCommand(newMinX, newMaxX, newMinY, newMaxY);
    }

    public void PanByPixels(float deltaScreenX, float deltaScreenY)
    {
        PanByPixelsInternal(deltaScreenX, deltaScreenY);
        Graph.OverlayNode = GenerateOverlayNode();
        Graph.Touch();
    }

    private void PanByPixelsInternal(float deltaScreenX, float deltaScreenY)
    {
        var transform = Graph.LastTransform;
        if (transform == null || Graph.LastDataArea.Width <= 0 || Graph.LastDataArea.Height <= 0) return;

        double curMinX = Graph.BottomAxis.Scale.Min;
        double curMaxX = Graph.BottomAxis.Scale.Max;
        double curMinY = Graph.LeftAxis.Scale.Min;
        double curMaxY = Graph.LeftAxis.Scale.Max;

        double dataDeltaX = -deltaScreenX * (curMaxX - curMinX) / Graph.LastDataArea.Width;
        double dataDeltaY = deltaScreenY * (curMaxY - curMinY) / Graph.LastDataArea.Height;

        Graph.BottomAxis.Scale.Min += dataDeltaX;
        Graph.BottomAxis.Scale.Max += dataDeltaX;
        Graph.LeftAxis.Scale.Min += dataDeltaY;
        Graph.LeftAxis.Scale.Max += dataDeltaY;
    }

    public void ZoomAxis(AxisPosition axis, double factor, float screenCoord)
    {
        if (axis == AxisPosition.Bottom || axis == AxisPosition.Top)
        {
            ZoomByFactor(screenCoord, Graph.LastDataArea.MidY, factor, 1.0);
        }
        else
        {
            ZoomByFactor(Graph.LastDataArea.MidX, screenCoord, 1.0, factor);
        }
    }

    public void ResetZoom()
    {
        double oldMinX = Graph.BottomAxis.Scale.Min;
        double oldMaxX = Graph.BottomAxis.Scale.Max;
        double oldMinY = Graph.LeftAxis.Scale.Min;
        double oldMaxY = Graph.LeftAxis.Scale.Max;

        Graph.AutoFitBounds();

        double newMinX = Graph.BottomAxis.Scale.Min;
        double newMaxX = Graph.BottomAxis.Scale.Max;
        double newMinY = Graph.LeftAxis.Scale.Min;
        double newMaxY = Graph.LeftAxis.Scale.Max;

        // Restore and execute via command
        Graph.BottomAxis.Scale.Min = oldMinX;
        Graph.BottomAxis.Scale.Max = oldMaxX;
        Graph.LeftAxis.Scale.Min = oldMinY;
        Graph.LeftAxis.Scale.Max = oldMaxY;

        ExecuteZoomCommand(newMinX, newMaxX, newMinY, newMaxY);
    }

    private void ExecuteZoomCommand(double newMinX, double newMaxX, double newMinY, double newMaxY)
    {
        var cmd = new ZoomAxesRangeCommand(
            Graph,
            Graph.BottomAxis.Scale.Min, Graph.BottomAxis.Scale.Max,
            Graph.LeftAxis.Scale.Min, Graph.LeftAxis.Scale.Max,
            newMinX, newMaxX, newMinY, newMaxY);

        if (CommandManager != null)
        {
            CommandManager.Execute(cmd);
        }
        else
        {
            cmd.Do();
        }
    }

    private static double GetValueAsDouble(IColumn? col, int row)
    {
        if (col == null || row < 0 || row >= col.RowCount) return double.NaN;
        if (col is NativeColumn<double> nd) return nd[row];
        if (col is FormulaColumn<double> fd) return fd[row];
        if (col is MirrorColumn<double> md) return md[row];
        if (double.TryParse(col.GetFormattedValue(row), NumberStyles.Float, CultureInfo.InvariantCulture, out double val))
            return val;
        return double.NaN;
    }

    public DataPointHitResult? FindNearestPoint(float screenX, float screenY, float maxDistancePixels = 35f)
    {
        var transform = Graph.LastTransform;
        if (transform == null) return null;

        DataPointHitResult? closestHit = null;
        double minDistance = maxDistancePixels;

        foreach (var series in Graph.Series)
        {
            if (!series.IsVisible || series.XColumn == null || series.YColumn == null) continue;

            int count = Math.Min(series.XColumn.RowCount, series.YColumn.RowCount);
            for (int i = 0; i < count; i++)
            {
                double xVal = GetValueAsDouble(series.XColumn, i);
                double yVal = GetValueAsDouble(series.YColumn, i);
                if (double.IsNaN(xVal) || double.IsNaN(yVal)) continue;

                var pt = transform.ToScreen(xVal, yVal);
                float dx = pt.X - screenX;
                float dy = pt.Y - screenY;
                double dist = Math.Sqrt(dx * dx + dy * dy);

                if (dist < minDistance)
                {
                    minDistance = dist;
                    closestHit = new DataPointHitResult(series, i, xVal, yVal, pt, dist);
                }
            }
        }

        return closestHit;
    }

    public bool StepPoint(int direction)
    {
        if (ActiveHit == null) return false;

        var hit = ActiveHit.Value;
        var series = hit.Series;
        if (series.XColumn == null || series.YColumn == null) return false;

        int newIndex = hit.Index + direction;
        int count = Math.Min(series.XColumn.RowCount, series.YColumn.RowCount);
        if (newIndex < 0 || newIndex >= count) return false;

        double xVal = GetValueAsDouble(series.XColumn, newIndex);
        double yVal = GetValueAsDouble(series.YColumn, newIndex);
        var transform = Graph.LastTransform;
        if (transform == null) return false;

        var pt = transform.ToScreen(xVal, yVal);
        ActiveHit = new DataPointHitResult(series, newIndex, xVal, yVal, pt, 0.0);
        ActiveHitChanged?.Invoke(this, new ActiveHitChangedEventArgs(ActiveHit));
        Graph.OverlayNode = GenerateOverlayNode();
        Graph.Touch();
        return true;
    }

    public void SelectPointsInRect(SKRect screenRect)
    {
        SelectedPoints.Clear();
        var transform = Graph.LastTransform;
        if (transform == null) return;

        foreach (var series in Graph.Series)
        {
            if (!series.IsVisible || series.XColumn == null || series.YColumn == null) continue;

            int count = Math.Min(series.XColumn.RowCount, series.YColumn.RowCount);
            var selectedSeries = new SelectedSeriesPoints(series);

            for (int i = 0; i < count; i++)
            {
                double xVal = GetValueAsDouble(series.XColumn, i);
                double yVal = GetValueAsDouble(series.YColumn, i);
                if (double.IsNaN(xVal) || double.IsNaN(yVal)) continue;

                var pt = transform.ToScreen(xVal, yVal);
                if (screenRect.Contains(pt))
                {
                    selectedSeries.Indices.Add(i);
                }
            }

            if (selectedSeries.Indices.Count > 0)
            {
                SelectedPoints.Add(selectedSeries);
            }
        }
    }

    [SuppressMessage("Reliability", "CA2000:Dispose objects before losing scope", Justification = "Scene nodes are returned for scene hierarchy.")]
    public SceneNode? GenerateOverlayNode()
    {
        var group = new GroupNode();
        var dataArea = Graph.LastDataArea;

        // 1. Rubber-band Zoom Rect
        if (ActiveTool == GraphToolMode.ZoomRect && IsDragging)
        {
            float left = Math.Min(DragStart.X, CurrentPoint.X);
            float right = Math.Max(DragStart.X, CurrentPoint.X);
            float top = Math.Min(DragStart.Y, CurrentPoint.Y);
            float bottom = Math.Max(DragStart.Y, CurrentPoint.Y);

            group.AddChild(new RectNode
            {
                Rect = new SKRect(left, top, right, bottom),
                FillColor = new SKColor(33, 150, 243, 40),
                StrokeColor = new SKColor(33, 150, 243, 220),
                StrokeWidth = 1.5f
            });
        }
        // 2. Data Selector Rect & Points
        else if (ActiveTool == GraphToolMode.DataSelector)
        {
            if (IsDragging)
            {
                float left = Math.Min(DragStart.X, CurrentPoint.X);
                float right = Math.Max(DragStart.X, CurrentPoint.X);
                float top = Math.Min(DragStart.Y, CurrentPoint.Y);
                float bottom = Math.Max(DragStart.Y, CurrentPoint.Y);

                group.AddChild(new RectNode
                {
                    Rect = new SKRect(left, top, right, bottom),
                    FillColor = new SKColor(255, 152, 0, 45),
                    StrokeColor = new SKColor(255, 152, 0, 230),
                    StrokeWidth = 1.5f
                });
            }

            // Draw selected points highlights
            var transform = Graph.LastTransform;
            if (transform != null)
            {
                foreach (var sel in SelectedPoints)
                {
                    if (sel.Series.XColumn == null || sel.Series.YColumn == null) continue;
                    foreach (int idx in sel.Indices)
                    {
                        double x = GetValueAsDouble(sel.Series.XColumn, idx);
                        double y = GetValueAsDouble(sel.Series.YColumn, idx);
                        var pt = transform.ToScreen(x, y);

                        group.AddChild(new RectNode
                        {
                            Rect = new SKRect(pt.X - 5f, pt.Y - 5f, pt.X + 5f, pt.Y + 5f),
                            FillColor = null,
                            StrokeColor = new SKColor(255, 87, 34, 255),
                            StrokeWidth = 2.0f
                        });
                    }
                }
            }
        }
        // 3. Data Reader (snapped crosshair and callout badge)
        else if (ActiveTool == GraphToolMode.DataReader && ActiveHit.HasValue)
        {
            var hit = ActiveHit.Value;
            var pt = hit.ScreenPoint;

            // Crosshairs restricted to data area
            if (dataArea.Width > 0 && dataArea.Height > 0)
            {
                group.AddChild(new LineNode
                {
                    P1 = new SKPoint(dataArea.Left, pt.Y),
                    P2 = new SKPoint(dataArea.Right, pt.Y),
                    Color = new SKColor(233, 30, 99, 160),
                    StrokeWidth = 1f
                });

                group.AddChild(new LineNode
                {
                    P1 = new SKPoint(pt.X, dataArea.Top),
                    P2 = new SKPoint(pt.X, dataArea.Bottom),
                    Color = new SKColor(233, 30, 99, 160),
                    StrokeWidth = 1f
                });
            }

            // Target ring
            group.AddChild(new RectNode
            {
                Rect = new SKRect(pt.X - 6f, pt.Y - 6f, pt.X + 6f, pt.Y + 6f),
                FillColor = null,
                StrokeColor = new SKColor(233, 30, 99, 255),
                StrokeWidth = 2f
            });

            // Callout tooltip card
            string sName = hit.Series.Name;
            string xStr = hit.DataX.ToString("G6", CultureInfo.InvariantCulture);
            string yStr = hit.DataY.ToString("G6", CultureInfo.InvariantCulture);
            string badgeText = $"{sName} [#{hit.Index + 1}]\nX: {xStr}\nY: {yStr}";

            float badgeWidth = 120f;
            float badgeHeight = 44f;
            float badgeX = pt.X + 12f;
            float badgeY = pt.Y - badgeHeight - 6f;

            if (badgeX + badgeWidth > dataArea.Right) badgeX = pt.X - badgeWidth - 12f;
            if (badgeY < dataArea.Top) badgeY = pt.Y + 12f;

            group.AddChild(new RectNode
            {
                Rect = new SKRect(badgeX, badgeY, badgeX + badgeWidth, badgeY + badgeHeight),
                FillColor = new SKColor(33, 33, 33, 230),
                StrokeColor = SKColors.White,
                StrokeWidth = 1f
            });

            group.AddChild(new TextNode
            {
                Text = badgeText,
                Position = new SKPoint(badgeX + 6f, badgeY + 12f),
                Color = SKColors.White,
                TextSize = 10f,
                FontFamily = "Consolas"
            });
        }
        // 4. Screen Reader (free-floating crosshair & coordinates)
        else if (ActiveTool == GraphToolMode.ScreenReader)
        {
            if (dataArea.Contains(CurrentPoint.X, CurrentPoint.Y))
            {
                var transform = Graph.LastTransform;
                if (transform != null)
                {
                    group.AddChild(new LineNode
                    {
                        P1 = new SKPoint(dataArea.Left, CurrentPoint.Y),
                        P2 = new SKPoint(dataArea.Right, CurrentPoint.Y),
                        Color = new SKColor(0, 150, 136, 160),
                        StrokeWidth = 1f
                    });

                    group.AddChild(new LineNode
                    {
                        P1 = new SKPoint(CurrentPoint.X, dataArea.Top),
                        P2 = new SKPoint(CurrentPoint.X, dataArea.Bottom),
                        Color = new SKColor(0, 150, 136, 160),
                        StrokeWidth = 1f
                    });

                    double dx = transform.ToDataX(CurrentPoint.X);
                    double dy = transform.ToDataY(CurrentPoint.Y);
                    string text = $"({dx.ToString("G5", CultureInfo.InvariantCulture)}, {dy.ToString("G5", CultureInfo.InvariantCulture)})";

                    float bW = 100f;
                    float bH = 20f;
                    float bX = CurrentPoint.X + 10f;
                    float bY = CurrentPoint.Y - 24f;

                    if (bX + bW > dataArea.Right) bX = CurrentPoint.X - bW - 10f;
                    if (bY < dataArea.Top) bY = CurrentPoint.Y + 10f;

                    group.AddChild(new RectNode
                    {
                        Rect = new SKRect(bX, bY, bX + bW, bY + bH),
                        FillColor = new SKColor(0, 150, 136, 220),
                        StrokeColor = SKColors.White,
                        StrokeWidth = 1f
                    });

                    group.AddChild(new TextNode
                    {
                        Text = text,
                        Position = new SKPoint(bX + 4f, bY + 14f),
                        Color = SKColors.White,
                        TextSize = 10f,
                        FontFamily = "Consolas"
                    });
                }
            }
        }

        return group.Children.Count > 0 ? group : null;
    }
}
