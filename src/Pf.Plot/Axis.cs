using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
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
    public float TickLabelRotation { get; set; }

    public bool ShowMajorGrid { get; set; }
    public bool ShowMinorGrid { get; set; }
    public SKColor MajorGridColor { get; set; } = new SKColor(220, 220, 220);
    public SKColor MinorGridColor { get; set; } = new SKColor(240, 240, 240);
    public float GridLineWidth { get; set; } = 0.8f;

    public TickFormatter Formatter { get; } = new();
    public int TargetTickCount { get; set; } = 6;

    public AxisLinkage? Linkage { get; set; }
    public AxisBreak? Break { get; set; }
    public LiveFieldContext? Context { get; set; }

    [SuppressMessage("Usage", "CA2227:Collection properties should be read only", Justification = "Allows setting custom tick label dictionary directly.")]
    public Dictionary<double, string>? CustomTickLabels { get; set; }

    [SuppressMessage("Design", "CA1002:Do not expose generic lists", Justification = "Explicit tick list for custom tick positions.")]
    [SuppressMessage("Usage", "CA2227:Collection properties should be read only", Justification = "Allows setting explicit ticks directly.")]
    public List<Tick>? ExplicitTicks { get; set; }

    public bool ShowOppositeLine { get; set; }
    public bool ShowOppositeTicks { get; set; }
    public float AxisOffset { get; set; }

    public Axis(AxisPosition position, IScale scale)
    {
        Position = position;
        Scale = scale ?? throw new ArgumentNullException(nameof(scale));
    }

    public void AddBreak(double start, double end, float breakPositionRatio = 0.5f)
    {
        var axisBreak = new AxisBreak(start, end, breakPositionRatio);
        Break = axisBreak;
        if (Scale is not BrokenScale)
        {
            Scale = new BrokenScale(Scale, axisBreak);
        }
    }

    public void RemoveBreak()
    {
        if (Scale is BrokenScale bs)
        {
            Scale = bs.BaseScale;
        }
        Break = null;
    }

    public void LinkWithFormula(Axis masterAxis, Func<double, double> forward, Func<double, double>? inverse = null)
    {
        ArgumentNullException.ThrowIfNull(masterAxis);
        Linkage = AxisLinkage.CreateFormula(masterAxis, forward, inverse);
        Linkage.ApplyToSlave(this);
    }

    [SuppressMessage("Reliability", "CA2000:Dispose objects before losing scope", Justification = "Nodes are transferred to GroupNode tree.")]
    public GroupNode GenerateSceneNodes(CoordinateTransform transform)
    {
        ArgumentNullException.ThrowIfNull(transform);

        var group = new GroupNode();
        var dataArea = transform.DataArea;

        // 1. Grid lines (added first so they render under data)
        var majorTicks = ExplicitTicks ?? Scale.GenerateMajorTicks(TargetTickCount);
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

        // 2. Axis base line (with support for AxisOffset and AxisBreak)
        if (ShowLine)
        {
            AddBaseLineNodes(group, dataArea, transform);
        }

        // Opposite base line & ticks
        if (ShowOppositeLine)
        {
            AddOppositeLineNodes(group, dataArea, transform, majorTicks);
        }

        // 3. Minor ticks
        if (TickDirection != TickDirection.None && MinorTickLength > 0f)
        {
            var minorTickGroup = new GroupNode();
            foreach (var mt in minorTicks)
            {
                var tickLine = CreateTickLine(mt.Value, MinorTickLength, transform, AxisOffset);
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
                var tickLine = CreateTickLine(maj.Value, MajorTickLength, transform, AxisOffset);
                if (tickLine != null) majorTickGroup.AddChild(tickLine);
            }

            if (ShowTickLabels)
            {
                string text = CustomTickLabels != null && CustomTickLabels.TryGetValue(maj.Value, out var custom)
                    ? custom
                    : (!string.IsNullOrEmpty(maj.Label) ? maj.Label : Formatter.Format(maj.Value));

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

    private void AddBaseLineNodes(GroupNode group, SKRect dataArea, CoordinateTransform transform)
    {
        if (Break != null && Break.IsEnabled)
        {
            // Broken baseline: draw Segment 1, Gap, Segment 2, and diagonal break slash marks
            float gap = Break.GapPixels;
            float halfGap = gap / 2f;

            if (Position is AxisPosition.Bottom or AxisPosition.Top)
            {
                float y = Position == AxisPosition.Bottom ? dataArea.Bottom + AxisOffset : dataArea.Top - AxisOffset;
                float breakScreenX = dataArea.Left + (Break.BreakPositionRatio * dataArea.Width);

                // Segment 1
                group.AddChild(new LineNode
                {
                    P1 = new SKPoint(dataArea.Left, y),
                    P2 = new SKPoint(breakScreenX - halfGap, y),
                    Color = LineColor,
                    StrokeWidth = LineWidth
                });

                // Segment 2
                group.AddChild(new LineNode
                {
                    P1 = new SKPoint(breakScreenX + halfGap, y),
                    P2 = new SKPoint(dataArea.Right, y),
                    Color = LineColor,
                    StrokeWidth = LineWidth
                });

                // Break slashes (two slanted parallel lines '//')
                if (Break.Style == BreakStyle.DiagonalLines)
                {
                    float slashH = 6f;
                    float slashW = 3f;
                    group.AddChild(new LineNode
                    {
                        P1 = new SKPoint(breakScreenX - 3f - slashW, y + slashH),
                        P2 = new SKPoint(breakScreenX - 3f + slashW, y - slashH),
                        Color = LineColor,
                        StrokeWidth = LineWidth
                    });
                    group.AddChild(new LineNode
                    {
                        P1 = new SKPoint(breakScreenX + 3f - slashW, y + slashH),
                        P2 = new SKPoint(breakScreenX + 3f + slashW, y - slashH),
                        Color = LineColor,
                        StrokeWidth = LineWidth
                    });
                }
            }
            else
            {
                // Vertical axis (Left or Right)
                float x = Position == AxisPosition.Left ? dataArea.Left - AxisOffset : dataArea.Right + AxisOffset;
                float breakScreenY = dataArea.Bottom - (Break.BreakPositionRatio * dataArea.Height);

                // Segment 1 (bottom up to break)
                group.AddChild(new LineNode
                {
                    P1 = new SKPoint(x, dataArea.Bottom),
                    P2 = new SKPoint(x, breakScreenY + halfGap),
                    Color = LineColor,
                    StrokeWidth = LineWidth
                });

                // Segment 2 (break up to top)
                group.AddChild(new LineNode
                {
                    P1 = new SKPoint(x, breakScreenY - halfGap),
                    P2 = new SKPoint(x, dataArea.Top),
                    Color = LineColor,
                    StrokeWidth = LineWidth
                });

                // Break slashes
                if (Break.Style == BreakStyle.DiagonalLines)
                {
                    float slashH = 3f;
                    float slashW = 6f;
                    group.AddChild(new LineNode
                    {
                        P1 = new SKPoint(x - slashW, breakScreenY - 3f + slashH),
                        P2 = new SKPoint(x + slashW, breakScreenY - 3f - slashH),
                        Color = LineColor,
                        StrokeWidth = LineWidth
                    });
                    group.AddChild(new LineNode
                    {
                        P1 = new SKPoint(x - slashW, breakScreenY + 3f + slashH),
                        P2 = new SKPoint(x + slashW, breakScreenY + 3f - slashH),
                        Color = LineColor,
                        StrokeWidth = LineWidth
                    });
                }
            }
        }
        else
        {
            // Continuous baseline
            var baseLine = Position switch
            {
                AxisPosition.Bottom => new LineNode { P1 = new SKPoint(dataArea.Left, dataArea.Bottom + AxisOffset), P2 = new SKPoint(dataArea.Right, dataArea.Bottom + AxisOffset), Color = LineColor, StrokeWidth = LineWidth },
                AxisPosition.Top => new LineNode { P1 = new SKPoint(dataArea.Left, dataArea.Top - AxisOffset), P2 = new SKPoint(dataArea.Right, dataArea.Top - AxisOffset), Color = LineColor, StrokeWidth = LineWidth },
                AxisPosition.Left => new LineNode { P1 = new SKPoint(dataArea.Left - AxisOffset, dataArea.Bottom), P2 = new SKPoint(dataArea.Left - AxisOffset, dataArea.Top), Color = LineColor, StrokeWidth = LineWidth },
                AxisPosition.Right => new LineNode { P1 = new SKPoint(dataArea.Right + AxisOffset, dataArea.Bottom), P2 = new SKPoint(dataArea.Right + AxisOffset, dataArea.Top), Color = LineColor, StrokeWidth = LineWidth },
                _ => new LineNode()
            };
            group.AddChild(baseLine);
        }
    }

    private void AddOppositeLineNodes(GroupNode group, SKRect dataArea, CoordinateTransform transform, IReadOnlyList<Tick> ticks)
    {
        var oppositeLine = Position switch
        {
            AxisPosition.Bottom => new LineNode { P1 = new SKPoint(dataArea.Left, dataArea.Top), P2 = new SKPoint(dataArea.Right, dataArea.Top), Color = LineColor, StrokeWidth = LineWidth },
            AxisPosition.Top => new LineNode { P1 = new SKPoint(dataArea.Left, dataArea.Bottom), P2 = new SKPoint(dataArea.Right, dataArea.Bottom), Color = LineColor, StrokeWidth = LineWidth },
            AxisPosition.Left => new LineNode { P1 = new SKPoint(dataArea.Right, dataArea.Bottom), P2 = new SKPoint(dataArea.Right, dataArea.Top), Color = LineColor, StrokeWidth = LineWidth },
            AxisPosition.Right => new LineNode { P1 = new SKPoint(dataArea.Left, dataArea.Bottom), P2 = new SKPoint(dataArea.Left, dataArea.Top), Color = LineColor, StrokeWidth = LineWidth },
            _ => null
        };
        if (oppositeLine != null) group.AddChild(oppositeLine);

        if (ShowOppositeTicks && MajorTickLength > 0f)
        {
            foreach (var t in ticks)
            {
                LineNode? oppTick = Position switch
                {
                    AxisPosition.Bottom => new LineNode { P1 = new SKPoint(transform.ToScreenX(t.Value), dataArea.Top), P2 = new SKPoint(transform.ToScreenX(t.Value), dataArea.Top + MajorTickLength), Color = LineColor, StrokeWidth = LineWidth },
                    AxisPosition.Top => new LineNode { P1 = new SKPoint(transform.ToScreenX(t.Value), dataArea.Bottom), P2 = new SKPoint(transform.ToScreenX(t.Value), dataArea.Bottom - MajorTickLength), Color = LineColor, StrokeWidth = LineWidth },
                    AxisPosition.Left => new LineNode { P1 = new SKPoint(dataArea.Right, transform.ToScreenY(t.Value)), P2 = new SKPoint(dataArea.Right - MajorTickLength, transform.ToScreenY(t.Value)), Color = LineColor, StrokeWidth = LineWidth },
                    AxisPosition.Right => new LineNode { P1 = new SKPoint(dataArea.Left, transform.ToScreenY(t.Value)), P2 = new SKPoint(dataArea.Left + MajorTickLength, transform.ToScreenY(t.Value)), Color = LineColor, StrokeWidth = LineWidth },
                    _ => null
                };
                if (oppTick != null) group.AddChild(oppTick);
            }
        }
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

    private LineNode? CreateTickLine(double val, float length, CoordinateTransform transform, float offset = 0f)
    {
        var area = transform.DataArea;
        float halfLen = length / 2f;

        return Position switch
        {
            AxisPosition.Bottom => TickDirection switch
            {
                TickDirection.Outside => new LineNode { P1 = new SKPoint(transform.ToScreenX(val), area.Bottom + offset), P2 = new SKPoint(transform.ToScreenX(val), area.Bottom + offset + length), Color = LineColor, StrokeWidth = LineWidth },
                TickDirection.Inside => new LineNode { P1 = new SKPoint(transform.ToScreenX(val), area.Bottom + offset), P2 = new SKPoint(transform.ToScreenX(val), area.Bottom + offset - length), Color = LineColor, StrokeWidth = LineWidth },
                TickDirection.Both => new LineNode { P1 = new SKPoint(transform.ToScreenX(val), area.Bottom + offset - halfLen), P2 = new SKPoint(transform.ToScreenX(val), area.Bottom + offset + halfLen), Color = LineColor, StrokeWidth = LineWidth },
                _ => null
            },
            AxisPosition.Top => TickDirection switch
            {
                TickDirection.Outside => new LineNode { P1 = new SKPoint(transform.ToScreenX(val), area.Top - offset), P2 = new SKPoint(transform.ToScreenX(val), area.Top - offset - length), Color = LineColor, StrokeWidth = LineWidth },
                TickDirection.Inside => new LineNode { P1 = new SKPoint(transform.ToScreenX(val), area.Top - offset), P2 = new SKPoint(transform.ToScreenX(val), area.Top - offset + length), Color = LineColor, StrokeWidth = LineWidth },
                TickDirection.Both => new LineNode { P1 = new SKPoint(transform.ToScreenX(val), area.Top - offset - halfLen), P2 = new SKPoint(transform.ToScreenX(val), area.Top - offset + halfLen), Color = LineColor, StrokeWidth = LineWidth },
                _ => null
            },
            AxisPosition.Left => TickDirection switch
            {
                TickDirection.Outside => new LineNode { P1 = new SKPoint(area.Left - offset, transform.ToScreenY(val)), P2 = new SKPoint(area.Left - offset - length, transform.ToScreenY(val)), Color = LineColor, StrokeWidth = LineWidth },
                TickDirection.Inside => new LineNode { P1 = new SKPoint(area.Left - offset, transform.ToScreenY(val)), P2 = new SKPoint(area.Left - offset + length, transform.ToScreenY(val)), Color = LineColor, StrokeWidth = LineWidth },
                TickDirection.Both => new LineNode { P1 = new SKPoint(area.Left - offset - halfLen, transform.ToScreenY(val)), P2 = new SKPoint(area.Left - offset + halfLen, transform.ToScreenY(val)), Color = LineColor, StrokeWidth = LineWidth },
                _ => null
            },
            AxisPosition.Right => TickDirection switch
            {
                TickDirection.Outside => new LineNode { P1 = new SKPoint(area.Right + offset, transform.ToScreenY(val)), P2 = new SKPoint(area.Right + offset + length, transform.ToScreenY(val)), Color = LineColor, StrokeWidth = LineWidth },
                TickDirection.Inside => new LineNode { P1 = new SKPoint(area.Right + offset, transform.ToScreenY(val)), P2 = new SKPoint(area.Right + offset - length, transform.ToScreenY(val)), Color = LineColor, StrokeWidth = LineWidth },
                TickDirection.Both => new LineNode { P1 = new SKPoint(area.Right + offset - halfLen, transform.ToScreenY(val)), P2 = new SKPoint(area.Right + offset + halfLen, transform.ToScreenY(val)), Color = LineColor, StrokeWidth = LineWidth },
                _ => null
            },
            _ => null
        };
    }

    private TextNode? CreateTickLabel(double val, string label, CoordinateTransform transform)
    {
        var area = transform.DataArea;
        float tickOffset = MajorTickLength + 4f + AxisOffset;

        var alignment = SKTextAlign.Center;
        if (TickLabelRotation != 0f)
        {
            alignment = Position == AxisPosition.Bottom ? SKTextAlign.Right : SKTextAlign.Left;
        }
        else
        {
            alignment = Position switch
            {
                AxisPosition.Left => SKTextAlign.Right,
                AxisPosition.Right => SKTextAlign.Left,
                _ => SKTextAlign.Center
            };
        }

        return Position switch
        {
            AxisPosition.Bottom => new TextNode
            {
                Text = label,
                Position = new SKPoint(transform.ToScreenX(val), area.Bottom + tickOffset),
                FontFamily = TickLabelFontFamily,
                TextSize = TickLabelFontSize,
                Color = TickLabelColor,
                Alignment = alignment,
                RotationDegrees = TickLabelRotation
            },
            AxisPosition.Top => new TextNode
            {
                Text = label,
                Position = new SKPoint(transform.ToScreenX(val), area.Top - tickOffset - TickLabelFontSize),
                FontFamily = TickLabelFontFamily,
                TextSize = TickLabelFontSize,
                Color = TickLabelColor,
                Alignment = alignment,
                RotationDegrees = TickLabelRotation
            },
            AxisPosition.Left => new TextNode
            {
                Text = label,
                Position = new SKPoint(area.Left - tickOffset, transform.ToScreenY(val) - (TickLabelFontSize / 2f)),
                FontFamily = TickLabelFontFamily,
                TextSize = TickLabelFontSize,
                Color = TickLabelColor,
                Alignment = alignment,
                RotationDegrees = TickLabelRotation
            },
            AxisPosition.Right => new TextNode
            {
                Text = label,
                Position = new SKPoint(area.Right + tickOffset, transform.ToScreenY(val) - (TickLabelFontSize / 2f)),
                FontFamily = TickLabelFontFamily,
                TextSize = TickLabelFontSize,
                Color = TickLabelColor,
                Alignment = alignment,
                RotationDegrees = TickLabelRotation
            },
            _ => null
        };
    }

    private TextNode? CreateTitleNode(SKRect dataArea)
    {
        float offset = AxisOffset;
        string resolvedTitle = Context != null ? LiveFieldResolver.Resolve(Title, Context) : Title;

        return Position switch
        {
            AxisPosition.Bottom => new TextNode
            {
                Text = resolvedTitle,
                Position = new SKPoint(dataArea.MidX, dataArea.Bottom + offset + MajorTickLength + TickLabelFontSize + 16f),
                FontFamily = TitleFontFamily,
                TextSize = TitleFontSize,
                Color = TitleColor,
                Alignment = SKTextAlign.Center
            },
            AxisPosition.Top => new TextNode
            {
                Text = resolvedTitle,
                Position = new SKPoint(dataArea.MidX, dataArea.Top - offset - MajorTickLength - TickLabelFontSize - 16f),
                FontFamily = TitleFontFamily,
                TextSize = TitleFontSize,
                Color = TitleColor,
                Alignment = SKTextAlign.Center
            },
            AxisPosition.Left => new TextNode
            {
                Text = resolvedTitle,
                Position = new SKPoint(dataArea.Left - offset - MajorTickLength - 40f, dataArea.MidY),
                FontFamily = TitleFontFamily,
                TextSize = TitleFontSize,
                Color = TitleColor,
                Alignment = SKTextAlign.Center,
                RotationDegrees = 270f
            },
            AxisPosition.Right => new TextNode
            {
                Text = resolvedTitle,
                Position = new SKPoint(dataArea.Right + offset + MajorTickLength + 40f, dataArea.MidY),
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
