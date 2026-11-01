using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Linq;
using Pf.Core;
using Pf.Render;
using SkiaSharp;

namespace Pf.Plot;

public enum CoordinateBinding
{
    DataCoordinates,
    NormalizedCoordinates,
    AbsolutePixels
}

public abstract class AnnotationBase : ProjectObject
{
    public bool IsVisible { get; set; } = true;
    public CoordinateBinding Binding { get; set; } = CoordinateBinding.DataCoordinates;
    public int TargetLayerIndex { get; set; }
    public bool IsSelected { get; set; }
    public string? GroupId { get; set; }

    protected AnnotationBase(string name) : base(name) { }

    public abstract SceneNode GenerateSceneNodes(CoordinateTransform transform, SKRect canvasRect);
    public abstract SKRect GetBoundingBox(CoordinateTransform transform, SKRect canvasRect);

    protected SKPoint ResolvePoint(double x, double y, CoordinateTransform transform, SKRect canvasRect)
    {
        ArgumentNullException.ThrowIfNull(transform);
        return Binding switch
        {
            CoordinateBinding.DataCoordinates => transform.ToScreen(x, y),
            CoordinateBinding.NormalizedCoordinates => new SKPoint(
                canvasRect.Left + (float)(x * canvasRect.Width),
                canvasRect.Top + (float)(y * canvasRect.Height)),
            CoordinateBinding.AbsolutePixels => new SKPoint((float)x, (float)y),
            _ => transform.ToScreen(x, y)
        };
    }
}

public class TextAnnotation : AnnotationBase
{
    public double X { get; set; }
    public double Y { get; set; }
    public string Text { get; set; } = string.Empty;
    public SKColor TextColor { get; set; } = SKColors.Black;
    public float FontSize { get; set; } = 12f;
    public string FontFamily { get; set; } = "Arial";
    public float RotationDegrees { get; set; }
    public SKColor? BackgroundColor { get; set; }
    public SKColor? BorderColor { get; set; }
    public float BorderWidth { get; set; } = 1f;
    public float Padding { get; set; } = 4f;
    public SKTextAlign Alignment { get; set; } = SKTextAlign.Left;

    public TextAnnotation(string name = "Text") : base(name) { }

    [SuppressMessage("Reliability", "CA2000:Dispose objects before losing scope", Justification = "Scene takes ownership of created nodes.")]
    public override SceneNode GenerateSceneNodes(CoordinateTransform transform, SKRect canvasRect)
    {
        ArgumentNullException.ThrowIfNull(transform);
        if (!IsVisible || string.IsNullOrEmpty(Text)) return new GroupNode();

        var pos = ResolvePoint(X, Y, transform, canvasRect);
        var group = new GroupNode();

        // Background box if needed
        if (BackgroundColor.HasValue || (BorderColor.HasValue && BorderWidth > 0))
        {
            float estWidth = Text.Length * (FontSize * 0.6f) + (Padding * 2f);
            float estHeight = FontSize + (Padding * 2f);
            float left = Alignment switch
            {
                SKTextAlign.Center => pos.X - (estWidth / 2f),
                SKTextAlign.Right => pos.X - estWidth + Padding,
                _ => pos.X - Padding
            };
            float top = pos.Y - FontSize - Padding;

            group.AddChild(new RectNode
            {
                Rect = new SKRect(left, top, left + estWidth, top + estHeight),
                FillColor = BackgroundColor,
                StrokeColor = BorderColor,
                StrokeWidth = BorderWidth
            });
        }

        var textNode = new TextNode
        {
            Text = Text,
            Position = pos,
            Color = TextColor,
            TextSize = FontSize,
            FontFamily = FontFamily,
            Alignment = Alignment
        };
        if (RotationDegrees != 0f)
        {
            textNode.Transform = SKMatrix.CreateRotationDegrees(RotationDegrees, pos.X, pos.Y);
        }
        group.AddChild(textNode);

        return group;
    }

    public override SKRect GetBoundingBox(CoordinateTransform transform, SKRect canvasRect)
    {
        var pos = ResolvePoint(X, Y, transform, canvasRect);
        float estWidth = Math.Max(20f, Text.Length * (FontSize * 0.6f));
        return new SKRect(pos.X - 5f, pos.Y - FontSize, pos.X + estWidth, pos.Y + 5f);
    }
}

public class ArrowAnnotation : AnnotationBase
{
    public double X1 { get; set; }
    public double Y1 { get; set; }
    public double X2 { get; set; }
    public double Y2 { get; set; }
    public SKColor Color { get; set; } = SKColors.Black;
    public float StrokeWidth { get; set; } = 2f;
    public float ArrowHeadLength { get; set; } = 10f;
    public float ArrowHeadWidth { get; set; } = 6f;
    public bool IsDoubleHeaded { get; set; }
    public LinePattern Pattern { get; set; } = LinePattern.Solid;

    public ArrowAnnotation(string name = "Arrow") : base(name) { }

    [SuppressMessage("Reliability", "CA2000:Dispose objects before losing scope", Justification = "PathNode takes ownership.")]
    [SuppressMessage("Reliability", "CA2000:Dispose objects before losing scope", Justification = "Scene takes ownership of created nodes.")]
    public override SceneNode GenerateSceneNodes(CoordinateTransform transform, SKRect canvasRect)
    {
        ArgumentNullException.ThrowIfNull(transform);
        if (!IsVisible) return new GroupNode();

        var p1 = ResolvePoint(X1, Y1, transform, canvasRect);
        var p2 = ResolvePoint(X2, Y2, transform, canvasRect);

        var group = new GroupNode();

        // Main shaft
        group.AddChild(new LineNode
        {
            P1 = p1,
            P2 = p2,
            Color = Color,
            StrokeWidth = StrokeWidth,
            DashPattern = LinePatterns.GetDashIntervals(Pattern)
        });

        // Head at P2
        group.AddChild(CreateArrowHeadNode(p1, p2, ArrowHeadLength, ArrowHeadWidth, Color));

        // Optional head at P1
        if (IsDoubleHeaded)
        {
            group.AddChild(CreateArrowHeadNode(p2, p1, ArrowHeadLength, ArrowHeadWidth, Color));
        }

        return group;
    }

    [SuppressMessage("Reliability", "CA2000:Dispose objects before losing scope", Justification = "PathNode takes ownership.")]
    private static PathNode CreateArrowHeadNode(SKPoint from, SKPoint to, float length, float width, SKColor color)
    {
        float dx = to.X - from.X;
        float dy = to.Y - from.Y;
        float dist = (float)Math.Sqrt((dx * dx) + (dy * dy));

        if (dist <= 0.001f) return new PathNode();

        float uX = dx / dist;
        float uY = dy / dist;
        float perpX = -uY;
        float perpY = uX;

        var basePt = new SKPoint(to.X - (uX * length), to.Y - (uY * length));
        var left = new SKPoint(basePt.X + (perpX * (width / 2f)), basePt.Y + (perpY * (width / 2f)));
        var right = new SKPoint(basePt.X - (perpX * (width / 2f)), basePt.Y - (perpY * (width / 2f)));

        var headPath = new SKPath();
        headPath.MoveTo(to);
        headPath.LineTo(left);
        headPath.LineTo(right);
        headPath.Close();

        return new PathNode
        {
            Path = headPath,
            FillColor = color,
            StrokeColor = color,
            StrokeWidth = 1f
        };
    }

    public override SKRect GetBoundingBox(CoordinateTransform transform, SKRect canvasRect)
    {
        var p1 = ResolvePoint(X1, Y1, transform, canvasRect);
        var p2 = ResolvePoint(X2, Y2, transform, canvasRect);
        return new SKRect(
            Math.Min(p1.X, p2.X) - 5f,
            Math.Min(p1.Y, p2.Y) - 5f,
            Math.Max(p1.X, p2.X) + 5f,
            Math.Max(p1.Y, p2.Y) + 5f);
    }
}

public enum ShapeType
{
    Rectangle,
    Ellipse
}

public class ShapeAnnotation : AnnotationBase
{
    public ShapeType Type { get; set; } = ShapeType.Rectangle;
    public double X1 { get; set; }
    public double Y1 { get; set; }
    public double X2 { get; set; }
    public double Y2 { get; set; }
    public SKColor? FillColor { get; set; } = new SKColor(100, 150, 200, 60);
    public SKColor? StrokeColor { get; set; } = SKColors.Black;
    public float StrokeWidth { get; set; } = 1.5f;
    public LinePattern Pattern { get; set; } = LinePattern.Solid;

    public ShapeAnnotation(string name = "Shape") : base(name) { }

    [SuppressMessage("Reliability", "CA2000:Dispose objects before losing scope", Justification = "PathNode takes ownership.")]
    [SuppressMessage("Reliability", "CA2000:Dispose objects before losing scope", Justification = "Scene takes ownership of created nodes.")]
    public override SceneNode GenerateSceneNodes(CoordinateTransform transform, SKRect canvasRect)
    {
        ArgumentNullException.ThrowIfNull(transform);
        if (!IsVisible) return new GroupNode();

        var p1 = ResolvePoint(X1, Y1, transform, canvasRect);
        var p2 = ResolvePoint(X2, Y2, transform, canvasRect);

        var rect = new SKRect(
            Math.Min(p1.X, p2.X),
            Math.Min(p1.Y, p2.Y),
            Math.Max(p1.X, p2.X),
            Math.Max(p1.Y, p2.Y));

        if (Type == ShapeType.Rectangle)
        {
            return new RectNode
            {
                Rect = rect,
                FillColor = FillColor,
                StrokeColor = StrokeColor,
                StrokeWidth = StrokeWidth
            };
        }
        else
        {
            var path = new SKPath();
            path.AddOval(rect);
            return new PathNode
            {
                Path = path,
                FillColor = FillColor,
                StrokeColor = StrokeColor,
                StrokeWidth = StrokeWidth,
                DashPattern = LinePatterns.GetDashIntervals(Pattern)
            };
        }
    }

    public override SKRect GetBoundingBox(CoordinateTransform transform, SKRect canvasRect)
    {
        var p1 = ResolvePoint(X1, Y1, transform, canvasRect);
        var p2 = ResolvePoint(X2, Y2, transform, canvasRect);
        return new SKRect(
            Math.Min(p1.X, p2.X) - StrokeWidth,
            Math.Min(p1.Y, p2.Y) - StrokeWidth,
            Math.Max(p1.X, p2.X) + StrokeWidth,
            Math.Max(p1.Y, p2.Y) + StrokeWidth);
    }
}

public class CurlyBraceAnnotation : AnnotationBase
{
    public double X1 { get; set; }
    public double Y1 { get; set; }
    public double X2 { get; set; }
    public double Y2 { get; set; }
    public float TipOffset { get; set; } = 15f; // outward distance in pixels
    public string Label { get; set; } = string.Empty;
    public SKColor Color { get; set; } = SKColors.Black;
    public float StrokeWidth { get; set; } = 1.5f;
    public float FontSize { get; set; } = 11f;

    public CurlyBraceAnnotation(string name = "CurlyBrace") : base(name) { }

    [SuppressMessage("Reliability", "CA2000:Dispose objects before losing scope", Justification = "PathNode takes ownership.")]
    [SuppressMessage("Reliability", "CA2000:Dispose objects before losing scope", Justification = "Scene takes ownership of created nodes.")]
    public override SceneNode GenerateSceneNodes(CoordinateTransform transform, SKRect canvasRect)
    {
        ArgumentNullException.ThrowIfNull(transform);
        if (!IsVisible) return new GroupNode();

        var p1 = ResolvePoint(X1, Y1, transform, canvasRect);
        var p2 = ResolvePoint(X2, Y2, transform, canvasRect);

        float dx = p2.X - p1.X;
        float dy = p2.Y - p1.Y;
        float dist = (float)Math.Sqrt((dx * dx) + (dy * dy));
        if (dist <= 0.001f) return new GroupNode();

        float uX = dx / dist;
        float uY = dy / dist;
        float perpX = -uY;
        float perpY = uX;

        var mid = new SKPoint((p1.X + p2.X) / 2f, (p1.Y + p2.Y) / 2f);
        var tip = new SKPoint(mid.X + (perpX * TipOffset), mid.Y + (perpY * TipOffset));

        var q1 = new SKPoint(p1.X + (perpX * (TipOffset * 0.5f)), p1.Y + (perpY * (TipOffset * 0.5f)));
        var q2 = new SKPoint(p2.X + (perpX * (TipOffset * 0.5f)), p2.Y + (perpY * (TipOffset * 0.5f)));
        var midP1 = new SKPoint((p1.X + mid.X) / 2f, (p1.Y + mid.Y) / 2f);
        var midP2 = new SKPoint((p2.X + mid.X) / 2f, (p2.Y + mid.Y) / 2f);

        var path = new SKPath();
        path.MoveTo(p1);
        path.QuadTo(q1, midP1);
        path.QuadTo(new SKPoint(mid.X + (perpX * TipOffset * 0.8f), mid.Y + (perpY * TipOffset * 0.8f)), tip);
        path.QuadTo(new SKPoint(mid.X + (perpX * TipOffset * 0.8f), mid.Y + (perpY * TipOffset * 0.8f)), midP2);
        path.QuadTo(q2, p2);

        var group = new GroupNode();
        group.AddChild(new PathNode
        {
            Path = path,
            StrokeColor = Color,
            StrokeWidth = StrokeWidth,
            IsAntialias = true
        });

        if (!string.IsNullOrEmpty(Label))
        {
            var textPos = new SKPoint(tip.X + (perpX * 6f), tip.Y + (perpY * 6f) + (FontSize * 0.35f));
            group.AddChild(new TextNode
            {
                Text = Label,
                Position = textPos,
                Color = Color,
                TextSize = FontSize,
                Alignment = SKTextAlign.Center
            });
        }

        return group;
    }

    public override SKRect GetBoundingBox(CoordinateTransform transform, SKRect canvasRect)
    {
        var p1 = ResolvePoint(X1, Y1, transform, canvasRect);
        var p2 = ResolvePoint(X2, Y2, transform, canvasRect);
        return new SKRect(
            Math.Min(p1.X, p2.X) - Math.Abs(TipOffset) - 10f,
            Math.Min(p1.Y, p2.Y) - Math.Abs(TipOffset) - 10f,
            Math.Max(p1.X, p2.X) + Math.Abs(TipOffset) + 10f,
            Math.Max(p1.Y, p2.Y) + Math.Abs(TipOffset) + 10f);
    }
}

public class ScaleBarAnnotation : AnnotationBase
{
    public double X { get; set; }
    public double Y { get; set; }
    public double DataLength { get; set; } = 10.0;
    public string UnitLabel { get; set; } = "µm";
    public SKColor Color { get; set; } = SKColors.Black;
    public float BarThickness { get; set; } = 3f;
    public float FontSize { get; set; } = 11f;

    public ScaleBarAnnotation(string name = "ScaleBar") : base(name) { }

    [SuppressMessage("Reliability", "CA2000:Dispose objects before losing scope", Justification = "Scene takes ownership of created nodes.")]
    public override SceneNode GenerateSceneNodes(CoordinateTransform transform, SKRect canvasRect)
    {
        ArgumentNullException.ThrowIfNull(transform);
        if (!IsVisible) return new GroupNode();

        var pStart = ResolvePoint(X, Y, transform, canvasRect);
        var pEnd = ResolvePoint(X + DataLength, Y, transform, canvasRect);

        var group = new GroupNode();

        // Horizontal bar
        group.AddChild(new LineNode
        {
            P1 = pStart,
            P2 = pEnd,
            Color = Color,
            StrokeWidth = BarThickness
        });

        // Upward ticks at endpoints
        group.AddChild(new LineNode
        {
            P1 = new SKPoint(pStart.X, pStart.Y - 4f),
            P2 = new SKPoint(pStart.X, pStart.Y + 4f),
            Color = Color,
            StrokeWidth = BarThickness * 0.8f
        });
        group.AddChild(new LineNode
        {
            P1 = new SKPoint(pEnd.X, pEnd.Y - 4f),
            P2 = new SKPoint(pEnd.X, pEnd.Y + 4f),
            Color = Color,
            StrokeWidth = BarThickness * 0.8f
        });

        // Text label centered above bar
        string label = string.Format(CultureInfo.InvariantCulture, "{0:G} {1}", DataLength, UnitLabel);
        group.AddChild(new TextNode
        {
            Text = label,
            Position = new SKPoint((pStart.X + pEnd.X) / 2f, pStart.Y - 6f),
            Color = Color,
            TextSize = FontSize,
            Alignment = SKTextAlign.Center
        });

        return group;
    }

    public override SKRect GetBoundingBox(CoordinateTransform transform, SKRect canvasRect)
    {
        var pStart = ResolvePoint(X, Y, transform, canvasRect);
        var pEnd = ResolvePoint(X + DataLength, Y, transform, canvasRect);
        return new SKRect(
            Math.Min(pStart.X, pEnd.X) - 5f,
            pStart.Y - FontSize - 10f,
            Math.Max(pStart.X, pEnd.X) + 5f,
            pStart.Y + 10f);
    }
}

public class CalloutAnnotation : AnnotationBase
{
    public double TargetX { get; set; }
    public double TargetY { get; set; }
    public double BoxX { get; set; }
    public double BoxY { get; set; }
    public string Text { get; set; } = string.Empty;
    public SKColor BackgroundColor { get; set; } = new SKColor(255, 255, 230); // pale yellow
    public SKColor BorderColor { get; set; } = SKColors.DarkGoldenrod;
    public SKColor TextColor { get; set; } = SKColors.Black;
    public float FontSize { get; set; } = 11f;

    public CalloutAnnotation(string name = "Callout") : base(name) { }

    [SuppressMessage("Reliability", "CA2000:Dispose objects before losing scope", Justification = "Scene takes ownership of created nodes.")]
    public override SceneNode GenerateSceneNodes(CoordinateTransform transform, SKRect canvasRect)
    {
        ArgumentNullException.ThrowIfNull(transform);
        if (!IsVisible) return new GroupNode();

        var targetPt = ResolvePoint(TargetX, TargetY, transform, canvasRect);
        var boxPt = ResolvePoint(BoxX, BoxY, transform, canvasRect);

        var group = new GroupNode();

        // Pointer line
        group.AddChild(new LineNode
        {
            P1 = boxPt,
            P2 = targetPt,
            Color = BorderColor,
            StrokeWidth = 1.2f
        });

        // Box
        float boxWidth = Math.Max(30f, Text.Length * (FontSize * 0.6f) + 12f);
        float boxHeight = FontSize + 12f;
        var boxRect = new SKRect(boxPt.X - (boxWidth / 2f), boxPt.Y - (boxHeight / 2f), boxPt.X + (boxWidth / 2f), boxPt.Y + (boxHeight / 2f));

        group.AddChild(new RectNode
        {
            Rect = boxRect,
            FillColor = BackgroundColor,
            StrokeColor = BorderColor,
            StrokeWidth = 1f,
            CornerRadius = 3f
        });

        // Text
        group.AddChild(new TextNode
        {
            Text = Text,
            Position = new SKPoint(boxPt.X, boxPt.Y + (FontSize * 0.35f)),
            Color = TextColor,
            TextSize = FontSize,
            Alignment = SKTextAlign.Center
        });

        return group;
    }

    public override SKRect GetBoundingBox(CoordinateTransform transform, SKRect canvasRect)
    {
        var targetPt = ResolvePoint(TargetX, TargetY, transform, canvasRect);
        var boxPt = ResolvePoint(BoxX, BoxY, transform, canvasRect);
        return new SKRect(
            Math.Min(targetPt.X, boxPt.X) - 20f,
            Math.Min(targetPt.Y, boxPt.Y) - 20f,
            Math.Max(targetPt.X, boxPt.X) + 20f,
            Math.Max(targetPt.Y, boxPt.Y) + 20f);
    }
}

public class InkAnnotation : AnnotationBase
{
    [SuppressMessage("Performance", "CA1819:Properties should not return arrays", Justification = "Serialized stroke points collection.")]
    [SuppressMessage("Design", "CA1002:Do not expose generic lists", Justification = "Direct list access for performance and ink strokes collection.")]
    public List<List<SKPoint>> Strokes { get; } = [];
    public SKColor Color { get; set; } = SKColors.Blue;
    public float StrokeWidth { get; set; } = 2.5f;

    public InkAnnotation(string name = "Ink") : base(name) { }

    [SuppressMessage("Reliability", "CA2000:Dispose objects before losing scope", Justification = "PathNode takes ownership.")]
    public override SceneNode GenerateSceneNodes(CoordinateTransform transform, SKRect canvasRect)
    {
        ArgumentNullException.ThrowIfNull(transform);
        if (!IsVisible || Strokes.Count == 0) return new GroupNode();

        var path = new SKPath();
        foreach (var stroke in Strokes)
        {
            if (stroke.Count < 2) continue;

            path.MoveTo(stroke[0]);
            for (int i = 1; i < stroke.Count; i++)
            {
                path.LineTo(stroke[i]);
            }
        }

        return new PathNode
        {
            Path = path,
            StrokeColor = Color,
            StrokeWidth = StrokeWidth,
            IsAntialias = true
        };
    }

    public override SKRect GetBoundingBox(CoordinateTransform transform, SKRect canvasRect)
    {
        if (Strokes.Count == 0) return SKRect.Empty;
        float minX = float.MaxValue, minY = float.MaxValue;
        float maxX = float.MinValue, maxY = float.MinValue;

        foreach (var stroke in Strokes)
        {
            foreach (var pt in stroke)
            {
                minX = Math.Min(minX, pt.X);
                minY = Math.Min(minY, pt.Y);
                maxX = Math.Max(maxX, pt.X);
                maxY = Math.Max(maxY, pt.Y);
            }
        }

        return minX <= maxX ? new SKRect(minX, minY, maxX, maxY) : SKRect.Empty;
    }
}

public enum AnnotationAlignment
{
    AlignLeft,
    AlignRight,
    AlignTop,
    AlignBottom,
    AlignCenterHorizontal,
    AlignCenterVertical,
    DistributeHorizontally,
    DistributeVertically
}

public static class AnnotationAligner
{
    public static void Align(IReadOnlyList<AnnotationBase> annotations, AnnotationAlignment alignment, CoordinateTransform transform, SKRect canvasRect)
    {
        ArgumentNullException.ThrowIfNull(annotations);
        ArgumentNullException.ThrowIfNull(transform);
        if (annotations.Count < 2) return;

        var boxes = annotations.Select(a => a.GetBoundingBox(transform, canvasRect)).ToList();

        switch (alignment)
        {
            case AnnotationAlignment.AlignLeft:
                float minLeft = boxes.Min(b => b.Left);
                for (int i = 0; i < annotations.Count; i++)
                {
                    ShiftAnnotation(annotations[i], minLeft - boxes[i].Left, 0f, transform);
                }
                break;

            case AnnotationAlignment.AlignTop:
                float minTop = boxes.Min(b => b.Top);
                for (int i = 0; i < annotations.Count; i++)
                {
                    ShiftAnnotation(annotations[i], 0f, minTop - boxes[i].Top, transform);
                }
                break;

            case AnnotationAlignment.AlignCenterHorizontal:
                float avgCenterX = boxes.Average(b => (b.Left + b.Right) / 2f);
                for (int i = 0; i < annotations.Count; i++)
                {
                    float currCenterX = (boxes[i].Left + boxes[i].Right) / 2f;
                    ShiftAnnotation(annotations[i], avgCenterX - currCenterX, 0f, transform);
                }
                break;

            case AnnotationAlignment.AlignCenterVertical:
                float avgCenterY = boxes.Average(b => (b.Top + b.Bottom) / 2f);
                for (int i = 0; i < annotations.Count; i++)
                {
                    float currCenterY = (boxes[i].Top + boxes[i].Bottom) / 2f;
                    ShiftAnnotation(annotations[i], 0f, avgCenterY - currCenterY, transform);
                }
                break;
        }
    }

    private static void ShiftAnnotation(AnnotationBase annotation, float dScreenX, float dScreenY, CoordinateTransform transform)
    {
        double dDataX = transform.ToDataX(transform.DataArea.Left + dScreenX) - transform.ToDataX(transform.DataArea.Left);
        double dDataY = transform.ToDataY(transform.DataArea.Top + dScreenY) - transform.ToDataY(transform.DataArea.Top);

        if (annotation is TextAnnotation txt)
        {
            txt.X += dDataX;
            txt.Y += dDataY;
        }
        else if (annotation is ArrowAnnotation arr)
        {
            arr.X1 += dDataX; arr.Y1 += dDataY;
            arr.X2 += dDataX; arr.Y2 += dDataY;
        }
        else if (annotation is ShapeAnnotation shp)
        {
            shp.X1 += dDataX; shp.Y1 += dDataY;
            shp.X2 += dDataX; shp.Y2 += dDataY;
        }
        else if (annotation is CurlyBraceAnnotation brc)
        {
            brc.X1 += dDataX; brc.Y1 += dDataY;
            brc.X2 += dDataX; brc.Y2 += dDataY;
        }
    }
}
