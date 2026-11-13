using Pf.Render;
using SkiaSharp;

namespace Pf.Plot;

/// <summary>Matches pointer positions against the shapes actually rendered for a figure.</summary>
public static class FigureHitTesting
{
    /// <summary>Tests a rendered element in logical canvas coordinates.</summary>
    public static bool Contains(SceneNode node, SKPoint point, float tolerance = 5)
    {
        ArgumentNullException.ThrowIfNull(node);
        if (!node.IsVisible || node.Opacity <= 0) return false;
        var bounds = GetSelectionBounds(node);
        bounds.Inflate(tolerance, tolerance);
        if (!bounds.Contains(point)) return false;
        if (node.Transform is { } transform)
        {
            if (!transform.TryInvert(out var inverse)) return false;
            point = inverse.MapPoint(point);
        }
        if (node.ClipBounds is { } clip && !clip.Contains(point)) return false;

        return node switch
        {
            GroupNode group => group.Children.Any(child => Contains(child, point, tolerance)),
            LineNode line => NearSegment(point, line.P1, line.P2, tolerance + line.StrokeWidth / 2),
            MarkerNode marker => marker.Points is { Count: > 0 } points
                ? points.Any(center => NearSegment(point, center, center, tolerance + marker.Size / 2))
                : NearSegment(point, marker.Center, marker.Center, tolerance + marker.Size / 2),
            PathNode { Path: { } path } shape => NearPath(shape, path, point, tolerance),
            _ => true
        };
    }

    /// <summary>Returns the visible bounds of an element, accounting for text alignment.</summary>
    public static SKRect GetSelectionBounds(SceneNode node)
    {
        ArgumentNullException.ThrowIfNull(node);
        var bounds = node.GetBounds();
        if (node is TextNode { Transform: null } text)
        {
            float shift = text.Alignment switch
            {
                SKTextAlign.Center => -bounds.Width / 2,
                SKTextAlign.Right => -bounds.Width,
                _ => 0
            };
            bounds.Offset(shift, 0);
        }
        return bounds;
    }

    private static bool NearPath(PathNode shape, SKPath path, SKPoint point, float tolerance)
    {
        if (shape.FillColor.HasValue && path.Contains(point.X, point.Y)) return true;
        if (!shape.StrokeColor.HasValue) return false;
        using var paint = new SKPaint { IsStroke = true, StrokeWidth = shape.StrokeWidth + 2 * tolerance };
        using var outline = paint.GetFillPath(path);
        return outline.Contains(point.X, point.Y);
    }

    private static bool NearSegment(SKPoint point, SKPoint start, SKPoint end, float tolerance)
    {
        float dx = end.X - start.X, dy = end.Y - start.Y;
        float length = dx * dx + dy * dy;
        float t = length > 0 ? Math.Clamp(((point.X - start.X) * dx + (point.Y - start.Y) * dy) / length, 0, 1) : 0;
        float x = point.X - start.X - t * dx, y = point.Y - start.Y - t * dy;
        return x * x + y * y <= tolerance * tolerance;
    }
}
