using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using SkiaSharp;

namespace Pf.Render;

public enum MarkerShape
{
    Circle,
    Square,
    Triangle,
    Diamond
}

public abstract class SceneNode
{
    public bool IsVisible { get; set; } = true;
    public abstract void Render(SKCanvas canvas);
}

public class GroupNode : SceneNode
{
    public Collection<SceneNode> Children { get; } = [];

    public override void Render(SKCanvas canvas)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        if (!IsVisible) return;
        foreach (var child in Children)
        {
            child.Render(canvas);
        }
    }
}

public class LineNode : SceneNode
{
    public SKPoint P1 { get; set; }
    public SKPoint P2 { get; set; }
    public SKColor Color { get; set; } = SKColors.Black;
    public float StrokeWidth { get; set; } = 1f;

    public override void Render(SKCanvas canvas)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        if (!IsVisible) return;
        using var paint = new SKPaint
        {
            Color = Color,
            StrokeWidth = StrokeWidth,
            IsStroke = true,
            IsAntialias = true
        };
        canvas.DrawLine(P1, P2, paint);
    }
}

public class RectNode : SceneNode
{
    public SKRect Rect { get; set; }
    public SKColor? FillColor { get; set; }
    public SKColor? StrokeColor { get; set; }
    public float StrokeWidth { get; set; } = 1f;

    public override void Render(SKCanvas canvas)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        if (!IsVisible) return;
        if (FillColor.HasValue)
        {
            using var fillPaint = new SKPaint
            {
                Color = FillColor.Value,
                IsStroke = false,
                IsAntialias = true
            };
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
            canvas.DrawRect(Rect, strokePaint);
        }
    }
}

public class TextNode : SceneNode
{
    public string Text { get; set; } = string.Empty;
    public SKPoint Position { get; set; }
    public string FontFamily { get; set; } = "Arial";
    public float TextSize { get; set; } = 12f;
    public SKColor Color { get; set; } = SKColors.Black;

    public override void Render(SKCanvas canvas)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        if (!IsVisible || string.IsNullOrEmpty(Text)) return;
        using var font = new SKFont(SKTypeface.FromFamilyName(FontFamily), TextSize);
        using var paint = new SKPaint
        {
            Color = Color,
            IsAntialias = true
        };
        canvas.DrawText(Text, Position.X, Position.Y, font, paint);
    }
}

public class MarkerNode : SceneNode
{
    public SKPoint Center { get; set; }
    public float Size { get; set; } = 6f;
    public MarkerShape Shape { get; set; } = MarkerShape.Circle;
    public SKColor FillColor { get; set; } = SKColors.SteelBlue;
    public SKColor StrokeColor { get; set; } = SKColors.Black;
    public float StrokeWidth { get; set; } = 1f;

    public override void Render(SKCanvas canvas)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        if (!IsVisible) return;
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
                canvas.DrawCircle(Center, r, fillPaint);
                if (StrokeWidth > 0) canvas.DrawCircle(Center, r, strokePaint);
                break;

            case MarkerShape.Square:
                var rect = new SKRect(Center.X - r, Center.Y - r, Center.X + r, Center.Y + r);
                canvas.DrawRect(rect, fillPaint);
                if (StrokeWidth > 0) canvas.DrawRect(rect, strokePaint);
                break;

            case MarkerShape.Diamond:
                using (var path = new SKPath())
                {
                    path.MoveTo(Center.X, Center.Y - r);
                    path.LineTo(Center.X + r, Center.Y);
                    path.LineTo(Center.X, Center.Y + r);
                    path.LineTo(Center.X - r, Center.Y);
                    path.Close();
                    canvas.DrawPath(path, fillPaint);
                    if (StrokeWidth > 0) canvas.DrawPath(path, strokePaint);
                }
                break;

            case MarkerShape.Triangle:
                using (var path = new SKPath())
                {
                    path.MoveTo(Center.X, Center.Y - r);
                    path.LineTo(Center.X + r, Center.Y + r);
                    path.LineTo(Center.X - r, Center.Y + r);
                    path.Close();
                    canvas.DrawPath(path, fillPaint);
                    if (StrokeWidth > 0) canvas.DrawPath(path, strokePaint);
                }
                break;
        }
    }
}

public class Scene
{
    public float Width { get; set; } = 800f;
    public float Height { get; set; } = 600f;
    public SKColor BackgroundColor { get; set; } = SKColors.White;
    public GroupNode Root { get; } = new();

    public void Render(SKCanvas canvas)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        canvas.Clear(BackgroundColor);
        Root.Render(canvas);
    }
}
