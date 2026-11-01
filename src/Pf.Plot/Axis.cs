using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using Pf.Render;
using SkiaSharp;

namespace Pf.Plot;

public enum AxisPosition
{
    Bottom,
    Top,
    Left,
    Right
}

public enum TickDirection
{
    Outside,
    Inside,
    Both,
    None
}

public class Axis
{
    public AxisPosition Position { get; set; }
    public IScale Scale { get; set; }
    public string Title { get; set; } = string.Empty;
    public float TitleFontSize { get; set; } = 12f;
    public string TitleFontFamily { get; set; } = "Arial";
    public SKColor TitleColor { get; set; } = SKColors.Black;

    public bool ShowLine { get; set; } = true;
    public SKColor LineColor { get; set; } = SKColors.Black;
    public float LineWidth { get; set; } = 1.2f;

    public TickDirection TickDirection { get; set; } = TickDirection.Outside;
    public float MajorTickLength { get; set; } = 6f;
    public float MinorTickLength { get; set; } = 3.5f;

    public bool ShowTickLabels { get; set; } = true;
    public float TickLabelFontSize { get; set; } = 10f;
    public string TickLabelFontFamily { get; set; } = "Arial";
    public SKColor TickLabelColor { get; set; } = SKColors.Black;

    public bool ShowMajorGrid { get; set; }
    public bool ShowMinorGrid { get; set; }
    public SKColor MajorGridColor { get; set; } = new SKColor(220, 220, 220);
    public SKColor MinorGridColor { get; set; } = new SKColor(240, 240, 240);
    public float GridLineWidth { get; set; } = 0.8f;

    public TickFormatter Formatter { get; } = new();
    public int TargetTickCount { get; set; } = 6;

    public AxisLinkage? Linkage { get; set; }

    public Axis(AxisPosition position, IScale scale)
    {
        Position = position;
        Scale = scale ?? throw new ArgumentNullException(nameof(scale));
    }

    [SuppressMessage("Reliability", "CA2000:Dispose objects before losing scope", Justification = "Nodes are transferred to GroupNode tree.")]
    public GroupNode GenerateSceneNodes(CoordinateTransform transform)
    {
        ArgumentNullException.ThrowIfNull(transform);

        var group = new GroupNode();
        var dataArea = transform.DataArea;

        // 1. Grid lines (added first so they render under data)
        var majorTicks = Scale.GenerateMajorTicks(TargetTickCount);
        var minorTicks = Scale.GenerateMinorTicks(majorTicks);

        if (ShowMinorGrid)
        {
            var minorGridGroup = new GroupNode();
            foreach (var mt in minorTicks)
            {
                var line = CreateGridLine(mt.Value, transform, MinorGridColor, GridLineWidth);
                if (line != null) minorGridGroup.AddChild(line);
            }
            group.AddChild(minorGridGroup);
        }

        if (ShowMajorGrid)
        {
            var majorGridGroup = new GroupNode();
            foreach (var maj in majorTicks)
            {
                var line = CreateGridLine(maj.Value, transform, MajorGridColor, GridLineWidth);
                if (line != null) majorGridGroup.AddChild(line);
            }
            group.AddChild(majorGridGroup);
        }

        // 2. Axis base line
        if (ShowLine)
        {
            var baseLine = CreateBaseLine(dataArea);
            group.AddChild(baseLine);
        }

        // 3. Minor ticks
        if (TickDirection != TickDirection.None && MinorTickLength > 0f)
        {
            var minorTickGroup = new GroupNode();
            foreach (var mt in minorTicks)
            {
                var tickLine = CreateTickLine(mt.Value, MinorTickLength, transform);
                if (tickLine != null) minorTickGroup.AddChild(tickLine);
            }
            group.AddChild(minorTickGroup);
        }

        // 4. Major ticks and labels
        var majorTickGroup = new GroupNode();
        var labelGroup = new GroupNode();

        foreach (var maj in majorTicks)
        {
            if (TickDirection != TickDirection.None && MajorTickLength > 0f)
            {
                var tickLine = CreateTickLine(maj.Value, MajorTickLength, transform);
                if (tickLine != null) majorTickGroup.AddChild(tickLine);
            }

            if (ShowTickLabels)
            {
                string text = string.IsNullOrEmpty(maj.Label) ? Formatter.Format(maj.Value) : maj.Label;
                var textNode = CreateTickLabel(maj.Value, text, transform);
                if (textNode != null) labelGroup.AddChild(textNode);
            }
        }
        group.AddChild(majorTickGroup);
        group.AddChild(labelGroup);

        // 5. Axis title
        if (!string.IsNullOrEmpty(Title))
        {
            var titleNode = CreateTitleNode(dataArea);
            if (titleNode != null) group.AddChild(titleNode);
        }

        return group;
    }

    private LineNode CreateBaseLine(SKRect dataArea)
    {
        return Position switch
        {
            AxisPosition.Bottom => new LineNode { P1 = new SKPoint(dataArea.Left, dataArea.Bottom), P2 = new SKPoint(dataArea.Right, dataArea.Bottom), Color = LineColor, StrokeWidth = LineWidth },
            AxisPosition.Top => new LineNode { P1 = new SKPoint(dataArea.Left, dataArea.Top), P2 = new SKPoint(dataArea.Right, dataArea.Top), Color = LineColor, StrokeWidth = LineWidth },
            AxisPosition.Left => new LineNode { P1 = new SKPoint(dataArea.Left, dataArea.Bottom), P2 = new SKPoint(dataArea.Left, dataArea.Top), Color = LineColor, StrokeWidth = LineWidth },
            AxisPosition.Right => new LineNode { P1 = new SKPoint(dataArea.Right, dataArea.Bottom), P2 = new SKPoint(dataArea.Right, dataArea.Top), Color = LineColor, StrokeWidth = LineWidth },
            _ => new LineNode()
        };
    }

    private LineNode? CreateGridLine(double val, CoordinateTransform transform, SKColor color, float width)
    {
        var area = transform.DataArea;
        return Position switch
        {
            AxisPosition.Bottom or AxisPosition.Top =>
                new LineNode { P1 = new SKPoint(transform.ToScreenX(val), area.Top), P2 = new SKPoint(transform.ToScreenX(val), area.Bottom), Color = color, StrokeWidth = width },
            AxisPosition.Left or AxisPosition.Right =>
                new LineNode { P1 = new SKPoint(area.Left, transform.ToScreenY(val)), P2 = new SKPoint(area.Right, transform.ToScreenY(val)), Color = color, StrokeWidth = width },
            _ => null
        };
    }

    private LineNode? CreateTickLine(double val, float length, CoordinateTransform transform)
    {
        var area = transform.DataArea;
        float halfLen = length / 2f;

        return Position switch
        {
            AxisPosition.Bottom => TickDirection switch
            {
                TickDirection.Outside => new LineNode { P1 = new SKPoint(transform.ToScreenX(val), area.Bottom), P2 = new SKPoint(transform.ToScreenX(val), area.Bottom + length), Color = LineColor, StrokeWidth = LineWidth },
                TickDirection.Inside => new LineNode { P1 = new SKPoint(transform.ToScreenX(val), area.Bottom), P2 = new SKPoint(transform.ToScreenX(val), area.Bottom - length), Color = LineColor, StrokeWidth = LineWidth },
                TickDirection.Both => new LineNode { P1 = new SKPoint(transform.ToScreenX(val), area.Bottom - halfLen), P2 = new SKPoint(transform.ToScreenX(val), area.Bottom + halfLen), Color = LineColor, StrokeWidth = LineWidth },
                _ => null
            },
            AxisPosition.Top => TickDirection switch
            {
                TickDirection.Outside => new LineNode { P1 = new SKPoint(transform.ToScreenX(val), area.Top), P2 = new SKPoint(transform.ToScreenX(val), area.Top - length), Color = LineColor, StrokeWidth = LineWidth },
                TickDirection.Inside => new LineNode { P1 = new SKPoint(transform.ToScreenX(val), area.Top), P2 = new SKPoint(transform.ToScreenX(val), area.Top + length), Color = LineColor, StrokeWidth = LineWidth },
                TickDirection.Both => new LineNode { P1 = new SKPoint(transform.ToScreenX(val), area.Top - halfLen), P2 = new SKPoint(transform.ToScreenX(val), area.Top + halfLen), Color = LineColor, StrokeWidth = LineWidth },
                _ => null
            },
            AxisPosition.Left => TickDirection switch
            {
                TickDirection.Outside => new LineNode { P1 = new SKPoint(area.Left, transform.ToScreenY(val)), P2 = new SKPoint(area.Left - length, transform.ToScreenY(val)), Color = LineColor, StrokeWidth = LineWidth },
                TickDirection.Inside => new LineNode { P1 = new SKPoint(area.Left, transform.ToScreenY(val)), P2 = new SKPoint(area.Left + length, transform.ToScreenY(val)), Color = LineColor, StrokeWidth = LineWidth },
                TickDirection.Both => new LineNode { P1 = new SKPoint(area.Left - halfLen, transform.ToScreenY(val)), P2 = new SKPoint(area.Left + halfLen, transform.ToScreenY(val)), Color = LineColor, StrokeWidth = LineWidth },
                _ => null
            },
            AxisPosition.Right => TickDirection switch
            {
                TickDirection.Outside => new LineNode { P1 = new SKPoint(area.Right, transform.ToScreenY(val)), P2 = new SKPoint(area.Right + length, transform.ToScreenY(val)), Color = LineColor, StrokeWidth = LineWidth },
                TickDirection.Inside => new LineNode { P1 = new SKPoint(area.Right, transform.ToScreenY(val)), P2 = new SKPoint(area.Right - length, transform.ToScreenY(val)), Color = LineColor, StrokeWidth = LineWidth },
                TickDirection.Both => new LineNode { P1 = new SKPoint(area.Right - halfLen, transform.ToScreenY(val)), P2 = new SKPoint(area.Right + halfLen, transform.ToScreenY(val)), Color = LineColor, StrokeWidth = LineWidth },
                _ => null
            },
            _ => null
        };
    }

    private TextNode? CreateTickLabel(double val, string label, CoordinateTransform transform)
    {
        var area = transform.DataArea;
        float tickOffset = MajorTickLength + 4f;

        return Position switch
        {
            AxisPosition.Bottom => new TextNode
            {
                Text = label,
                Position = new SKPoint(transform.ToScreenX(val), area.Bottom + tickOffset),
                FontFamily = TickLabelFontFamily,
                TextSize = TickLabelFontSize,
                Color = TickLabelColor,
                Alignment = SKTextAlign.Center
            },
            AxisPosition.Top => new TextNode
            {
                Text = label,
                Position = new SKPoint(transform.ToScreenX(val), area.Top - tickOffset - TickLabelFontSize),
                FontFamily = TickLabelFontFamily,
                TextSize = TickLabelFontSize,
                Color = TickLabelColor,
                Alignment = SKTextAlign.Center
            },
            AxisPosition.Left => new TextNode
            {
                Text = label,
                Position = new SKPoint(area.Left - tickOffset, transform.ToScreenY(val) - (TickLabelFontSize / 2f)),
                FontFamily = TickLabelFontFamily,
                TextSize = TickLabelFontSize,
                Color = TickLabelColor,
                Alignment = SKTextAlign.Right
            },
            AxisPosition.Right => new TextNode
            {
                Text = label,
                Position = new SKPoint(area.Right + tickOffset, transform.ToScreenY(val) - (TickLabelFontSize / 2f)),
                FontFamily = TickLabelFontFamily,
                TextSize = TickLabelFontSize,
                Color = TickLabelColor,
                Alignment = SKTextAlign.Left
            },
            _ => null
        };
    }

    private TextNode? CreateTitleNode(SKRect dataArea)
    {
        return Position switch
        {
            AxisPosition.Bottom => new TextNode
            {
                Text = Title,
                Position = new SKPoint(dataArea.MidX, dataArea.Bottom + MajorTickLength + TickLabelFontSize + 16f),
                FontFamily = TitleFontFamily,
                TextSize = TitleFontSize,
                Color = TitleColor,
                Alignment = SKTextAlign.Center
            },
            AxisPosition.Top => new TextNode
            {
                Text = Title,
                Position = new SKPoint(dataArea.MidX, dataArea.Top - MajorTickLength - TickLabelFontSize - 16f),
                FontFamily = TitleFontFamily,
                TextSize = TitleFontSize,
                Color = TitleColor,
                Alignment = SKTextAlign.Center
            },
            AxisPosition.Left => new TextNode
            {
                Text = Title,
                Position = new SKPoint(dataArea.Left - MajorTickLength - 40f, dataArea.MidY),
                FontFamily = TitleFontFamily,
                TextSize = TitleFontSize,
                Color = TitleColor,
                Alignment = SKTextAlign.Center,
                RotationDegrees = 270f
            },
            AxisPosition.Right => new TextNode
            {
                Text = Title,
                Position = new SKPoint(dataArea.Right + MajorTickLength + 40f, dataArea.MidY),
                FontFamily = TitleFontFamily,
                TextSize = TitleFontSize,
                Color = TitleColor,
                Alignment = SKTextAlign.Center,
                RotationDegrees = 90f
            },
            _ => null
        };
    }
}
