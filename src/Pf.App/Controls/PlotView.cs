using System;
using System.Diagnostics.CodeAnalysis;
using System.Windows;
using System.Windows.Media;
using Pf.Render;
using SkiaSharp;
using SkiaSharp.Views.Desktop;
using SkiaSharp.Views.WPF;

namespace Pf.App.Controls;

public class PlotView : SKElement
{
    private bool _isHookedToCompositionTarget;
    private bool _forceRedraw = true;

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

    public PlotView()
    {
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
        if (Scene != null && (Scene.IsDirty || _forceRedraw))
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

    public void InvalidatePlot(bool force = true)
    {
        if (force)
        {
            _forceRedraw = true;
        }
        InvalidateVisual();
    }

    protected override void OnPaintSurface(SKPaintSurfaceEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnPaintSurface(e);

        var canvas = e.Surface.Canvas;
        var info = e.Info;

        if (Scene == null)
        {
            canvas.Clear(SKColors.White);
            return;
        }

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

        // Update Scene viewport dimensions if unconstrained
        Scene.Width = info.Width / dpiScaleX;
        Scene.Height = info.Height / dpiScaleY;

        Scene.Render(canvas);

        canvas.RestoreToCount(saveCount);
        _forceRedraw = false;
    }
}
