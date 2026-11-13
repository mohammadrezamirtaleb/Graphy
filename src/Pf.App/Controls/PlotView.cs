using System;
using System.Diagnostics.CodeAnalysis;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using Pf.Data;
using Pf.Plot;
using Pf.Render;
using SkiaSharp;
using SkiaSharp.Views.Desktop;
using SkiaSharp.Views.WPF;

namespace Pf.App.Controls;

public class ColumnDroppedEventArgs(IColumn column) : EventArgs
{
    public IColumn Column { get; } = column ?? throw new ArgumentNullException(nameof(column));
}

public class PlotView : SKElement
{
    private bool _isHookedToCompositionTarget;
    private bool _forceRedraw = true;
    private readonly List<(object Target, SceneNode Node, SKRect? Clip)> _figureElements = [];

    internal object? SelectedFigureElement { get; set; }
    internal Action<object, bool>? SelectFigureElement { get; set; }

    public static readonly DependencyProperty SceneProperty =
        DependencyProperty.Register(
            nameof(Scene),
            typeof(Scene),
            typeof(PlotView),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender, OnSceneChanged));

    public Scene? Scene
    {
        get => (Scene?)GetValue(SceneProperty);
        set => SetValue(SceneProperty, value);
    }

    public static readonly DependencyProperty InteractionControllerProperty =
        DependencyProperty.Register(
            nameof(InteractionController),
            typeof(GraphInteractionController),
            typeof(PlotView),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender, OnInteractionControllerChanged));

    public GraphInteractionController? InteractionController
    {
        get => (GraphInteractionController?)GetValue(InteractionControllerProperty);
        set => SetValue(InteractionControllerProperty, value);
    }

    public event EventHandler<ColumnDroppedEventArgs>? ColumnDropped;

    public PlotView()
    {
        Focusable = true;
        AllowDrop = true;
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (!_isHookedToCompositionTarget)
        {
            CompositionTarget.Rendering += OnCompositionRendering;
            _isHookedToCompositionTarget = true;
        }
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        if (_isHookedToCompositionTarget)
        {
            CompositionTarget.Rendering -= OnCompositionRendering;
            _isHookedToCompositionTarget = false;
        }
    }

    private void OnCompositionRendering(object? sender, EventArgs e)
    {
        if ((Scene != null && Scene.IsDirty) ||
            (InteractionController?.Graph != null) ||
            _forceRedraw)
        {
            InvalidateVisual();
        }
    }

    private static void OnSceneChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is PlotView plotView)
        {
            plotView._forceRedraw = true;
            plotView.InvalidateVisual();
        }
    }

    private static void OnInteractionControllerChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is PlotView plotView)
        {
            plotView._figureElements.Clear();
            plotView.SelectedFigureElement = null;
            plotView.UpdateCursorShape();
            plotView._forceRedraw = true;
            plotView.InvalidateVisual();
        }
    }

    public void InvalidatePlot(bool force = true)
    {
        if (force)
        {
            _forceRedraw = true;
        }
        InvalidateVisual();
    }

    protected override void OnMouseDown(MouseButtonEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnMouseDown(e);
        Focus();

        if (InteractionController != null)
        {
            var pos = e.GetPosition(this);
            if (e.ChangedButton == MouseButton.Left && InteractionController.ActiveTool == GraphToolMode.Select)
            {
                var graph = InteractionController.Graph;
                var point = new SKPoint((float)pos.X, (float)pos.Y);
                SelectFigureElement?.Invoke(FindFigureElement(graph, point), e.ClickCount == 2);
                InvalidateVisual();
                e.Handled = true;
                return;
            }
            if (e.ChangedButton == MouseButton.Left && e.ClickCount == 2)
            {
                InteractionController.ResetZoom();
                InvalidateVisual();
                e.Handled = true;
                return;
            }

            bool isMiddle = e.ChangedButton == MouseButton.Middle;
            bool isLeft = e.ChangedButton == MouseButton.Left;
            if (isLeft || isMiddle)
            {
                CaptureMouse();
                InteractionController.StartDrag((float)pos.X, (float)pos.Y, isMiddle);
                InvalidateVisual();
                e.Handled = true;
            }
        }
    }

    private object FindFigureElement(GraphModel graph, SKPoint point)
    {
        for (int i = _figureElements.Count - 1; i >= 0; i--)
        {
            var (target, node, clip) = _figureElements[i];
            if ((!clip.HasValue || clip.Value.Contains(point)) && FigureHitTesting.Contains(node, point))
                return target;
        }

        foreach (var layer in graph.Layers.Reverse())
        {
            if (!layer.IsVisible || layer.LastTransform == null) continue;
            var area = layer.LastDataArea;
            if (point.X >= area.Left && point.X <= area.Right)
            {
                if (point.Y >= area.Bottom - 4 && point.Y <= area.Bottom + 36 && layer.BottomAxis.ShowLine) return layer.BottomAxis;
                if (Math.Abs(point.Y - area.Top) <= 16 && layer.TopAxis is { ShowLine: true } top) return top;
            }
            if (point.Y >= area.Top && point.Y <= area.Bottom)
            {
                if (point.X >= area.Left - 36 && point.X <= area.Left + 4 && layer.LeftAxis.ShowLine) return layer.LeftAxis;
                if (Math.Abs(point.X - area.Right) <= 16 && layer.RightAxis is { ShowLine: true } right) return right;
            }
        }
        return graph;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnMouseMove(e);

        if (InteractionController != null)
        {
            var pos = e.GetPosition(this);
            bool isMiddle = e.MiddleButton == MouseButtonState.Pressed;
            if (InteractionController.IsDragging)
            {
                InteractionController.UpdateDrag((float)pos.X, (float)pos.Y, isMiddle);
            }
            else
            {
                InteractionController.UpdateCursor((float)pos.X, (float)pos.Y);
            }

            UpdateCursorShape();
            InvalidateVisual();
        }
    }

    protected override void OnMouseUp(MouseButtonEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnMouseUp(e);

        if (InteractionController != null && InteractionController.IsDragging)
        {
            var pos = e.GetPosition(this);
            bool isMiddle = e.ChangedButton == MouseButton.Middle;
            InteractionController.EndDrag((float)pos.X, (float)pos.Y, isMiddle);
            ReleaseMouseCapture();
            InvalidateVisual();
            e.Handled = true;
        }
    }

    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnMouseWheel(e);

        if (InteractionController != null)
        {
            var pos = e.GetPosition(this);
            double factor = e.Delta > 0 ? 0.85 : 1.15;
            var dataArea = InteractionController.Graph.LastDataArea;

            if (pos.Y > dataArea.Bottom && pos.X >= dataArea.Left && pos.X <= dataArea.Right)
            {
                // Constrained to bottom X axis
                InteractionController.ZoomAxis(AxisPosition.Bottom, factor, (float)pos.X);
            }
            else if (pos.X < dataArea.Left && pos.Y >= dataArea.Top && pos.Y <= dataArea.Bottom)
            {
                // Constrained to left Y axis
                InteractionController.ZoomAxis(AxisPosition.Left, factor, (float)pos.Y);
            }
            else
            {
                // Both axes centered at cursor
                InteractionController.ZoomByFactor((float)pos.X, (float)pos.Y, factor, factor);
            }

            InvalidateVisual();
            e.Handled = true;
        }
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnKeyDown(e);

        if (InteractionController != null)
        {
            if (e.Key == Key.Left)
            {
                if (InteractionController.StepPoint(-1))
                {
                    InvalidateVisual();
                    e.Handled = true;
                }
            }
            else if (e.Key == Key.Right)
            {
                if (InteractionController.StepPoint(+1))
                {
                    InvalidateVisual();
                    e.Handled = true;
                }
            }
            else if (e.Key == Key.Escape)
            {
                InteractionController.CancelDrag();
                ReleaseMouseCapture();
                InvalidateVisual();
                e.Handled = true;
            }
        }
    }

    public void UpdateCursorShape()
    {
        if (InteractionController == null)
        {
            Cursor = Cursors.Arrow;
            return;
        }

        Cursor = InteractionController.ActiveTool switch
        {
            GraphToolMode.Pan => Cursors.SizeAll,
            GraphToolMode.ZoomRect => Cursors.Cross,
            GraphToolMode.DataReader => Cursors.Cross,
            GraphToolMode.ScreenReader => Cursors.Cross,
            GraphToolMode.DataSelector => Cursors.Cross,
            _ => Cursors.Arrow
        };
    }

    protected override void OnDragOver(DragEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnDragOver(e);
        if (e.Data.GetDataPresent(typeof(IColumn)) || e.Data.GetDataPresent("PlotforgeColumn"))
        {
            e.Effects = DragDropEffects.Copy;
            e.Handled = true;
        }
        else
        {
            e.Effects = DragDropEffects.None;
        }
    }

    protected override void OnDrop(DragEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnDrop(e);
        if (e.Data.GetData(typeof(IColumn)) is IColumn col)
        {
            ColumnDropped?.Invoke(this, new ColumnDroppedEventArgs(col));
            e.Handled = true;
        }
        else if (e.Data.GetData("PlotforgeColumn") is IColumn pfCol)
        {
            ColumnDropped?.Invoke(this, new ColumnDroppedEventArgs(pfCol));
            e.Handled = true;
        }
    }

    protected override void OnPaintSurface(SKPaintSurfaceEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnPaintSurface(e);

        var canvas = e.Surface.Canvas;
        var info = e.Info;

        // Calculate DPI scaling factor
        var presentationSource = PresentationSource.FromVisual(this);
        float dpiScaleX = 1f;
        float dpiScaleY = 1f;
        if (presentationSource?.CompositionTarget != null)
        {
            dpiScaleX = (float)presentationSource.CompositionTarget.TransformToDevice.M11;
            dpiScaleY = (float)presentationSource.CompositionTarget.TransformToDevice.M22;
        }

        int saveCount = canvas.Save();
        canvas.Scale(dpiScaleX, dpiScaleY);

        float viewWidth = info.Width / dpiScaleX;
        float viewHeight = info.Height / dpiScaleY;

        if (InteractionController?.Graph != null)
        {
            _figureElements.Clear();
            var scene = InteractionController.Graph.BuildScene(viewWidth, viewHeight,
                (target, node) => _figureElements.Add((target, node, node.Parent?.ClipBounds)));
            scene.Render(canvas);
            DrawFigureSelection(canvas);
        }
        else if (Scene != null)
        {
            Scene.Width = viewWidth;
            Scene.Height = viewHeight;
            Scene.Render(canvas);
        }
        else
        {
            canvas.Clear(SKColors.White);
        }

        canvas.RestoreToCount(saveCount);
        _forceRedraw = false;
    }
    private void DrawFigureSelection(SKCanvas canvas)
    {
        if (SelectedFigureElement == null || InteractionController?.ActiveTool != GraphToolMode.Select) return;
        using var paint = new SKPaint { IsAntialias = true, IsStroke = true, StrokeWidth = 1.5f, Color = new SKColor(251, 133, 0) };
        foreach (var (target, node, clip) in _figureElements)
        {
            if (!ReferenceEquals(SelectedFigureElement, target)) continue;
            var bounds = FigureHitTesting.GetSelectionBounds(node);
            if (clip.HasValue) bounds = SKRect.Intersect(bounds, clip.Value);
            if (bounds.IsEmpty) continue;
            bounds.Inflate(3, 3);
            canvas.DrawRoundRect(bounds, 4, 4, paint);
        }
        if (SelectedFigureElement is Axis axis && InteractionController.Graph.Layers.FirstOrDefault(layer =>
            axis == layer.BottomAxis || axis == layer.LeftAxis || axis == layer.TopAxis || axis == layer.RightAxis) is { } owner)
        {
            var bounds = owner.LastDataArea;
            switch (axis.Position)
            {
                case AxisPosition.Bottom: canvas.DrawLine(bounds.Left, bounds.Bottom, bounds.Right, bounds.Bottom, paint); break;
                case AxisPosition.Left: canvas.DrawLine(bounds.Left, bounds.Top, bounds.Left, bounds.Bottom, paint); break;
                case AxisPosition.Top: canvas.DrawLine(bounds.Left, bounds.Top, bounds.Right, bounds.Top, paint); break;
                case AxisPosition.Right: canvas.DrawLine(bounds.Right, bounds.Top, bounds.Right, bounds.Bottom, paint); break;
            }
        }
    }

}
