using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics.CodeAnalysis;
using SkiaSharp;

namespace Pf.Render;

public abstract class SceneNode
{
    private SKRect? _cachedBounds;
    private bool _isVisible = true;
    private SKRect? _clipBounds;
    private SKMatrix? _transform;
    private float _opacity = 1f;

    public bool IsVisible
    {
        get => _isVisible;
        set
        {
            if (_isVisible != value)
            {
                _isVisible = value;
                MarkDirty();
            }
        }
    }

    public SKRect? ClipBounds
    {
        get => _clipBounds;
        set
        {
            if (_clipBounds != value)
            {
                _clipBounds = value;
                MarkDirty();
            }
        }
    }

    public SKMatrix? Transform
    {
        get => _transform;
        set
        {
            if (_transform != value)
            {
                _transform = value;
                MarkDirty();
            }
        }
    }

    public float Opacity
    {
        get => _opacity;
        set
        {
            if (_opacity != value)
            {
                _opacity = value;
                MarkDirty();
            }
        }
    }

    public SceneNode? Parent { get; internal set; }

    public bool IsDirty { get; private set; } = true;

    internal void MarkRendered() => IsDirty = false;

    public virtual void MarkDirty()
    {
        IsDirty = true;
        _cachedBounds = null;
        Parent?.MarkDirty();
    }

    public SKRect GetBounds()
    {
        if (_cachedBounds.HasValue && !IsDirty)
        {
            return _cachedBounds.Value;
        }

        var bounds = ComputeBoundsCore();
        if (Transform.HasValue)
        {
            var m = Transform.Value;
            bounds = m.MapRect(bounds);
        }

        _cachedBounds = bounds;
        return bounds;
    }

    protected abstract SKRect ComputeBoundsCore();

    public void Render(SKCanvas canvas)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        if (!IsVisible || Opacity <= 0f) return;

        int count = canvas.Save();

        if (Transform.HasValue)
        {
            var m = Transform.Value;
            canvas.Concat(ref m);
        }

        if (ClipBounds.HasValue)
        {
            canvas.ClipRect(ClipBounds.Value);
        }

        if (Opacity < 1f)
        {
            using var alphaPaint = new SKPaint
            {
                Color = new SKColor(255, 255, 255, (byte)(Math.Clamp(Opacity, 0f, 1f) * 255))
            };
            canvas.SaveLayer(alphaPaint);
        }

        RenderCore(canvas);

        if (Opacity < 1f)
        {
            canvas.Restore();
        }

        canvas.RestoreToCount(count);
        IsDirty = false;
    }

    protected abstract void RenderCore(SKCanvas canvas);
}

public sealed class SceneNodeCollection : Collection<SceneNode>
{
    private readonly GroupNode _owner;

    public SceneNodeCollection(GroupNode owner)
    {
        _owner = owner ?? throw new ArgumentNullException(nameof(owner));
    }

    protected override void InsertItem(int index, SceneNode item)
    {
        ArgumentNullException.ThrowIfNull(item);
        item.Parent = _owner;
        base.InsertItem(index, item);
        _owner.MarkDirty();
    }

    protected override void RemoveItem(int index)
    {
        if (index >= 0 && index < Count)
        {
            this[index].Parent = null;
        }
        base.RemoveItem(index);
        _owner.MarkDirty();
    }

    protected override void SetItem(int index, SceneNode item)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (index >= 0 && index < Count)
        {
            this[index].Parent = null;
        }
        item.Parent = _owner;
        base.SetItem(index, item);
        _owner.MarkDirty();
    }

    protected override void ClearItems()
    {
        foreach (var child in this)
        {
            child.Parent = null;
        }
        base.ClearItems();
        _owner.MarkDirty();
    }
}

public class GroupNode : SceneNode
{
    public SceneNodeCollection Children { get; }

    /// <inheritdoc />
    public override void MarkDirty()
    {
        TextBatchCache.Invalidate(this);
        base.MarkDirty();
    }

    public GroupNode()
    {
        Children = new SceneNodeCollection(this);
    }

    public void AddChild(SceneNode child)
    {
        Children.Add(child);
    }

    public void RemoveChild(SceneNode child)
    {
        Children.Remove(child);
    }

    public void Clear()
    {
        Children.Clear();
    }

    protected override SKRect ComputeBoundsCore()
    {
        if (Children.Count == 0) return SKRect.Empty;

        float minX = float.MaxValue, minY = float.MaxValue;
        float maxX = float.MinValue, maxY = float.MinValue;
        bool hasVisible = false;

        foreach (var child in Children)
        {
            if (!child.IsVisible) continue;
            var b = child.GetBounds();
            if (b.IsEmpty) continue;

            hasVisible = true;
            minX = Math.Min(minX, b.Left);
            minY = Math.Min(minY, b.Top);
            maxX = Math.Max(maxX, b.Right);
            maxY = Math.Max(maxY, b.Bottom);
        }

        return hasVisible ? new SKRect(minX, minY, maxX, maxY) : SKRect.Empty;
    }

    protected override void RenderCore(SKCanvas canvas)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        if (TextBatchCache.TryRender(this, canvas)) return;
        foreach (var child in Children)
        {
            child.Render(canvas);
        }
    }
}

public enum LinePattern
{
    Solid,
    Dash,
    Dot,
    DashDot,
    DashDotDot
}

public static class LinePatterns
{
    public static float[]? GetDashIntervals(LinePattern pattern) => pattern switch
    {
        LinePattern.Dash => [6f, 3f],
        LinePattern.Dot => [2f, 2f],
        LinePattern.DashDot => [6f, 3f, 2f, 3f],
        LinePattern.DashDotDot => [6f, 3f, 2f, 3f, 2f, 3f],
        _ => null
    };
}

public class LineNode : SceneNode
{
    private SKPoint _p1;
    private SKPoint _p2;
    private SKColor _color = SKColors.Black;
    private float _strokeWidth = 1f;
    private float[]? _dashPattern;

    public SKPoint P1
    {
        get => _p1;
        set { _p1 = value; MarkDirty(); }
    }

    public SKPoint P2
    {
        get => _p2;
        set { _p2 = value; MarkDirty(); }
    }

    public SKColor Color
    {
        get => _color;
        set { _color = value; MarkDirty(); }
    }

    public float StrokeWidth
    {
        get => _strokeWidth;
        set { _strokeWidth = value; MarkDirty(); }
    }

    [SuppressMessage("Performance", "CA1819:Properties should not return arrays", Justification = "Dash pattern interval array.")]
    public float[]? DashPattern
    {
        get => _dashPattern;
        set { _dashPattern = value; MarkDirty(); }
    }

    public bool IsAntialias { get; set; } = true;

    protected override SKRect ComputeBoundsCore()
    {
        float left = Math.Min(P1.X, P2.X) - (StrokeWidth / 2f);
        float top = Math.Min(P1.Y, P2.Y) - (StrokeWidth / 2f);
        float right = Math.Max(P1.X, P2.X) + (StrokeWidth / 2f);
        float bottom = Math.Max(P1.Y, P2.Y) + (StrokeWidth / 2f);
        return new SKRect(left, top, right, bottom);
    }

    protected override void RenderCore(SKCanvas canvas)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        using var paint = new SKPaint
        {
            Color = Color,
            StrokeWidth = StrokeWidth,
            IsStroke = true,
            IsAntialias = IsAntialias
        };
        if (DashPattern != null && DashPattern.Length > 1)
        {
            using var effect = SKPathEffect.CreateDash(DashPattern, 0);
            paint.PathEffect = effect;
            canvas.DrawLine(P1, P2, paint);
        }
        else
        {
            canvas.DrawLine(P1, P2, paint);
        }
    }
}

public class RectNode : SceneNode
{
    private SKRect _rect;
    private SKColor? _fillColor;
    private SKColor? _strokeColor;
    private float _strokeWidth = 1f;
    private float _cornerRadius;

    public SKRect Rect
    {
        get => _rect;
        set { _rect = value; MarkDirty(); }
    }

    public SKColor? FillColor
    {
        get => _fillColor;
        set { _fillColor = value; MarkDirty(); }
    }

    public SKColor? StrokeColor
    {
        get => _strokeColor;
        set { _strokeColor = value; MarkDirty(); }
    }

    public float StrokeWidth
    {
        get => _strokeWidth;
        set { _strokeWidth = value; MarkDirty(); }
    }

    public float CornerRadius
    {
        get => _cornerRadius;
        set { _cornerRadius = value; MarkDirty(); }
    }

    protected override SKRect ComputeBoundsCore()
    {
        float halfStroke = StrokeWidth > 0 ? StrokeWidth / 2f : 0f;
        return new SKRect(
            Rect.Left - halfStroke,
            Rect.Top - halfStroke,
            Rect.Right + halfStroke,
            Rect.Bottom + halfStroke);
    }

    protected override void RenderCore(SKCanvas canvas)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        if (FillColor.HasValue)
        {
            using var fillPaint = new SKPaint
            {
                Color = FillColor.Value,
                IsStroke = false,
                IsAntialias = true
            };

            if (CornerRadius > 0)
                canvas.DrawRoundRect(Rect, CornerRadius, CornerRadius, fillPaint);
            else
                canvas.DrawRect(Rect, fillPaint);
        }

        if (StrokeColor.HasValue && StrokeWidth > 0)
        {
            using var strokePaint = new SKPaint
            {
                Color = StrokeColor.Value,
                StrokeWidth = StrokeWidth,
                IsStroke = true,
                IsAntialias = true
            };

            if (CornerRadius > 0)
                canvas.DrawRoundRect(Rect, CornerRadius, CornerRadius, strokePaint);
            else
                canvas.DrawRect(Rect, strokePaint);
        }
    }
}

public class PathNode : SceneNode
{
    private SKPath? _path;
    private SKColor? _fillColor;
    private SKColor? _strokeColor;
    private float _strokeWidth = 1f;
    private float[]? _dashPattern;

    public SKPath? Path
    {
        get => _path;
        set { _path = value; MarkDirty(); }
    }

    public SKColor? FillColor
    {
        get => _fillColor;
        set { _fillColor = value; MarkDirty(); }
    }

    public SKColor? StrokeColor
    {
        get => _strokeColor;
        set { _strokeColor = value; MarkDirty(); }
    }

    public float StrokeWidth
    {
        get => _strokeWidth;
        set { _strokeWidth = value; MarkDirty(); }
    }

    [SuppressMessage("Performance", "CA1819:Properties should not return arrays", Justification = "Dash pattern interval array.")]
    public float[]? DashPattern
    {
        get => _dashPattern;
        set { _dashPattern = value; MarkDirty(); }
    }

    public bool IsAntialias { get; set; } = true;

    protected override SKRect ComputeBoundsCore()
    {
        if (Path == null) return SKRect.Empty;
        var b = Path.Bounds;
        float half = StrokeWidth > 0 ? StrokeWidth / 2f : 0f;
        return new SKRect(b.Left - half, b.Top - half, b.Right + half, b.Bottom + half);
    }

    protected override void RenderCore(SKCanvas canvas)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        if (Path == null) return;

        if (FillColor.HasValue)
        {
            using var fillPaint = new SKPaint
            {
                Color = FillColor.Value,
                IsStroke = false,
                IsAntialias = IsAntialias
            };
            canvas.DrawPath(Path, fillPaint);
        }

        if (StrokeColor.HasValue && StrokeWidth > 0)
        {
            using var strokePaint = new SKPaint
            {
                Color = StrokeColor.Value,
                StrokeWidth = StrokeWidth,
                IsStroke = true,
                IsAntialias = IsAntialias
            };
            if (DashPattern != null && DashPattern.Length > 1)
            {
                using var effect = SKPathEffect.CreateDash(DashPattern, 0);
                strokePaint.PathEffect = effect;
                canvas.DrawPath(Path, strokePaint);
            }
            else
            {
                canvas.DrawPath(Path, strokePaint);
            }
        }
    }
}

public class ImageNode : SceneNode
{
    private SKImage? _image;
    private SKRect _destRect;
    private SKRect? _sourceRect;

    public SKImage? Image
    {
        get => _image;
        set { _image = value; MarkDirty(); }
    }

    public SKRect DestRect
    {
        get => _destRect;
        set { _destRect = value; MarkDirty(); }
    }

    public SKRect? SourceRect
    {
        get => _sourceRect;
        set { _sourceRect = value; MarkDirty(); }
    }

    protected override SKRect ComputeBoundsCore() => DestRect;

    protected override void RenderCore(SKCanvas canvas)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        if (Image == null) return;
        if (SourceRect.HasValue)
        {
            canvas.DrawImage(Image, SourceRect.Value, DestRect);
        }
        else
        {
            canvas.DrawImage(Image, DestRect);
        }
    }
}

public class MarkerNode : SceneNode
{
    private SKPoint _center;
    private float _size = 6f;
    private MarkerShape _shape = MarkerShape.Circle;
    private SKColor _fillColor = SKColors.SteelBlue;
    private SKColor _strokeColor = SKColors.Black;
    private float _strokeWidth = 1f;
    private IReadOnlyList<SKPoint>? _points;

    public SKPoint Center
    {
        get => _center;
        set { _center = value; MarkDirty(); }
    }

    public float Size
    {
        get => _size;
        set { _size = value; MarkDirty(); }
    }

    public MarkerShape Shape
    {
        get => _shape;
        set { _shape = value; MarkDirty(); }
    }

    public SKColor FillColor
    {
        get => _fillColor;
        set { _fillColor = value; MarkDirty(); }
    }

    public SKColor StrokeColor
    {
        get => _strokeColor;
        set { _strokeColor = value; MarkDirty(); }
    }

    public float StrokeWidth
    {
        get => _strokeWidth;
        set { _strokeWidth = value; MarkDirty(); }
    }

    public IReadOnlyList<SKPoint>? Points
    {
        get => _points;
        set { _points = value; MarkDirty(); }
    }

    protected override SKRect ComputeBoundsCore()
    {
        float r = (Size / 2f) + (StrokeWidth / 2f);
        if (Points == null || Points.Count == 0)
        {
            return new SKRect(Center.X - r, Center.Y - r, Center.X + r, Center.Y + r);
        }

        float minX = float.MaxValue, minY = float.MaxValue;
        float maxX = float.MinValue, maxY = float.MinValue;
        for (int i = 0; i < Points.Count; i++)
        {
            var p = Points[i];
            minX = Math.Min(minX, p.X);
            minY = Math.Min(minY, p.Y);
            maxX = Math.Max(maxX, p.X);
            maxY = Math.Max(maxY, p.Y);
        }

        return new SKRect(minX - r, minY - r, maxX + r, maxY + r);
    }

    protected override void RenderCore(SKCanvas canvas)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        if (Points != null && Points.Count > 0)
        {
            // Batch rendering
            RenderBatch(canvas);
        }
        else
        {
            // Single marker rendering
            RenderSingle(canvas, Center);
        }
    }

    private void RenderBatch(SKCanvas canvas)
    {
        if (Points == null || Points.Count == 0) return;

        // If large batch on a bitmap surface, use MarkerAtlas stamp acceleration
        if (Points is SKPoint[] ptArray)
        {
            // Vector/DrawPoints path for hardware / PDF / SVG
            using var paint = new SKPaint
            {
                Color = FillColor,
                StrokeWidth = Size,
                StrokeCap = Shape == MarkerShape.Square ? SKStrokeCap.Square : SKStrokeCap.Round,
                IsAntialias = true
            };

            if (Shape == MarkerShape.Circle || Shape == MarkerShape.Square)
            {
                canvas.DrawPoints(SKPointMode.Points, ptArray, paint);
                return;
            }
        }

        // Draw individual symbols
        for (int i = 0; i < Points.Count; i++)
        {
            RenderSingle(canvas, Points[i]);
        }
    }

    private void RenderSingle(SKCanvas canvas, SKPoint pos)
    {
        using var fillPaint = new SKPaint
        {
            Color = FillColor,
            IsStroke = false,
            IsAntialias = true
        };
        using var strokePaint = new SKPaint
        {
            Color = StrokeColor,
            StrokeWidth = StrokeWidth,
            IsStroke = true,
            IsAntialias = true
        };

        float r = Size / 2f;
        switch (Shape)
        {
            case MarkerShape.Circle:
                canvas.DrawCircle(pos, r, fillPaint);
                if (StrokeWidth > 0) canvas.DrawCircle(pos, r, strokePaint);
                break;

            case MarkerShape.Square:
                var rect = new SKRect(pos.X - r, pos.Y - r, pos.X + r, pos.Y + r);
                canvas.DrawRect(rect, fillPaint);
                if (StrokeWidth > 0) canvas.DrawRect(rect, strokePaint);
                break;

            case MarkerShape.Diamond:
                using (var path = new SKPath())
                {
                    path.MoveTo(pos.X, pos.Y - r);
                    path.LineTo(pos.X + r, pos.Y);
                    path.LineTo(pos.X, pos.Y + r);
                    path.LineTo(pos.X - r, pos.Y);
                    path.Close();
                    canvas.DrawPath(path, fillPaint);
                    if (StrokeWidth > 0) canvas.DrawPath(path, strokePaint);
                }
                break;

            case MarkerShape.Triangle:
                using (var path = new SKPath())
                {
                    path.MoveTo(pos.X, pos.Y - r);
                    path.LineTo(pos.X + r, pos.Y + r);
                    path.LineTo(pos.X - r, pos.Y + r);
                    path.Close();
                    canvas.DrawPath(path, fillPaint);
                    if (StrokeWidth > 0) canvas.DrawPath(path, strokePaint);
                }
                break;

            case MarkerShape.Cross:
                canvas.DrawLine(pos.X - r, pos.Y - r, pos.X + r, pos.Y + r, strokePaint);
                canvas.DrawLine(pos.X - r, pos.Y + r, pos.X + r, pos.Y - r, strokePaint);
                break;

            case MarkerShape.Plus:
                canvas.DrawLine(pos.X, pos.Y - r, pos.X, pos.Y + r, strokePaint);
                canvas.DrawLine(pos.X - r, pos.Y, pos.X + r, pos.Y, strokePaint);
                break;

            case MarkerShape.Star:
                using (var path = new SKPath())
                {
                    for (int i = 0; i < 5; i++)
                    {
                        double aOuter = (i * 4 * Math.PI / 5) - (Math.PI / 2);
                        float x = pos.X + (float)(r * Math.Cos(aOuter));
                        float y = pos.Y + (float)(r * Math.Sin(aOuter));
                        if (i == 0) path.MoveTo(x, y);
                        else path.LineTo(x, y);
                    }
                    path.Close();
                    canvas.DrawPath(path, fillPaint);
                    if (StrokeWidth > 0) canvas.DrawPath(path, strokePaint);
                }
                break;
        }
    }
}

public class TextNode : SceneNode, IDisposable
{
    private string _text = string.Empty;
    private SKPoint _position;
    private string _fontFamily = "Arial";
    private float _textSize = 12f;
    private SKColor _color = SKColors.Black;
    private SKTextAlign _alignment = SKTextAlign.Left;
    private float _rotationDegrees;
    private RichTextLayout? _cachedLayout;
    private bool _renderAsOutlines;

    public bool RenderAsOutlines
    {
        get => _renderAsOutlines;
        set
        {
            if (_renderAsOutlines == value) return;
            _renderAsOutlines = value;
            MarkDirty();
        }
    }

    public string Text
    {
        get => _text;
        set
        {
            if (_text != value)
            {
                _text = value;
                InvalidateLayout();
            }
        }
    }

    public SKPoint Position
    {
        get => _position;
        set
        {
            if (_position != value)
            {
                _position = value;
                MarkDirty();
            }
        }
    }

    public string FontFamily
    {
        get => _fontFamily;
        set
        {
            if (!string.Equals(_fontFamily, value, StringComparison.OrdinalIgnoreCase))
            {
                _fontFamily = value;
                InvalidateLayout();
            }
        }
    }

    public float TextSize
    {
        get => _textSize;
        set
        {
            if (_textSize != value)
            {
                _textSize = value;
                InvalidateLayout();
            }
        }
    }

    public SKColor Color
    {
        get => _color;
        set
        {
            if (_color != value)
            {
                _color = value;
                InvalidateLayout();
            }
        }
    }

    public SKTextAlign Alignment
    {
        get => _alignment;
        set
        {
            if (_alignment != value)
            {
                _alignment = value;
                InvalidateLayout();
            }
        }
    }

    public float RotationDegrees
    {
        get => _rotationDegrees;
        set
        {
            if (_rotationDegrees != value)
            {
                _rotationDegrees = value;
                InvalidateLayout();
            }
        }
    }

    private void InvalidateLayout()
    {
        _cachedLayout?.Dispose();
        _cachedLayout = null;
        MarkDirty();
    }

    public RichTextLayout Layout
    {
        get
        {
            _cachedLayout ??= new RichTextLayout(Text, FontFamily, TextSize, Color, Alignment, RotationDegrees);
            return _cachedLayout;
        }
    }

    protected override SKRect ComputeBoundsCore()
    {
        var layout = Layout;
        var b = layout.Bounds;
        return new SKRect(
            Position.X + b.Left,
            Position.Y + b.Top,
            Position.X + b.Right,
            Position.Y + b.Bottom);
    }

    protected override void RenderCore(SKCanvas canvas)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        var layout = Layout;
        if (RenderAsOutlines)
        {
            layout.RenderOutlines(canvas, Position);
        }
        else
        {
            layout.Render(canvas, Position);
        }
    }

    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    protected virtual void Dispose(bool disposing)
    {
        if (disposing)
        {
            _cachedLayout?.Dispose();
            _cachedLayout = null;
            MarkDirty();
        }
    }
}

public class Scene
{
    public float Width { get; set; } = 800f;
    public float Height { get; set; } = 600f;
    public SKColor BackgroundColor { get; set; } = SKColors.White;
    public SKColorFilter? ColorFilter { get; set; }
    public GroupNode Root { get; } = new();

    public bool IsDirty => Root.IsDirty;

    public void Render(SKCanvas canvas)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        canvas.Clear(BackgroundColor);
        if (ColorFilter != null)
        {
            using var paint = new SKPaint { ColorFilter = ColorFilter };
            canvas.SaveLayer(paint);
            Root.Render(canvas);
            canvas.Restore();
        }
        else
        {
            Root.Render(canvas);
        }
    }
}
