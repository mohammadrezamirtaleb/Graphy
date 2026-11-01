using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using Pf.Render;
using SkiaSharp;

namespace Pf.Plot;

public enum LegendPlacement
{
    TopRight,
    TopLeft,
    BottomRight,
    BottomLeft,
    OutsideRight
}

public class Legend
{
    public bool IsVisible { get; set; } = true;
    public LegendPlacement Placement { get; set; } = LegendPlacement.TopRight;
    public SKPoint Offset { get; set; } = new SKPoint(15, 15);
    public string FontFamily { get; set; } = "Arial";
    public float FontSize { get; set; } = 10f;
    public SKColor TextColor { get; set; } = SKColors.Black;
    public SKColor BackgroundColor { get; set; } = new SKColor(255, 255, 255, 220); // semi-transparent white
    public SKColor BorderColor { get; set; } = new SKColor(180, 180, 180);
    public float BorderWidth { get; set; } = 1f;
    public float CornerRadius { get; set; } = 4f;

    [SuppressMessage("Reliability", "CA2000:Dispose objects before losing scope", Justification = "Nodes are transferred to GroupNode tree.")]
    public SceneNode GenerateSceneNode(IReadOnlyList<IPlotSeries> seriesList, SKRect dataArea)
    {
        ArgumentNullException.ThrowIfNull(seriesList);
        if (!IsVisible || seriesList.Count == 0) return new GroupNode();

        var group = new GroupNode();
        float padding = 8f;
        float itemHeight = Math.Max(FontSize * 1.4f, 16f);
        float sampleWidth = 24f;
        float gap = 6f;

        // 1. Measure legend dimensions
        float maxTextWidth = 0f;
        int visibleCount = 0;
        using var paint = new SKPaint
        {
            Typeface = SKTypeface.FromFamilyName(FontFamily),
            TextSize = FontSize
        };

        foreach (var s in seriesList)
        {
            if (!s.IsVisible) continue;
            visibleCount++;
            float w = paint.MeasureText(string.IsNullOrEmpty(s.Name) ? "Series" : s.Name);
            maxTextWidth = Math.Max(maxTextWidth, w);
        }

        if (visibleCount == 0) return group;

        float totalWidth = padding + sampleWidth + gap + maxTextWidth + padding;
        float totalHeight = padding + (visibleCount * itemHeight) + padding;

        // 2. Position box
        float left = Placement switch
        {
            LegendPlacement.TopLeft => dataArea.Left + Offset.X,
            LegendPlacement.BottomLeft => dataArea.Left + Offset.X,
            LegendPlacement.BottomRight => dataArea.Right - Offset.X - totalWidth,
            LegendPlacement.OutsideRight => dataArea.Right + Offset.X,
            _ => dataArea.Right - Offset.X - totalWidth // TopRight
        };

        float top = Placement switch
        {
            LegendPlacement.BottomLeft or LegendPlacement.BottomRight => dataArea.Bottom - Offset.Y - totalHeight,
            _ => dataArea.Top + Offset.Y // TopRight, TopLeft, OutsideRight
        };

        var boxRect = new SKRect(left, top, left + totalWidth, top + totalHeight);

        // Background and border
        group.AddChild(new RectNode
        {
            Rect = boxRect,
            FillColor = BackgroundColor,
            StrokeColor = BorderWidth > 0 ? BorderColor : null,
            StrokeWidth = BorderWidth,
            CornerRadius = CornerRadius
        });

        // 3. Render items
        float currentY = top + padding + (itemHeight / 2f);
        foreach (var s in seriesList)
        {
            if (!s.IsVisible) continue;

            float sampleX1 = left + padding;
            float sampleX2 = sampleX1 + sampleWidth;
            float sampleMidX = (sampleX1 + sampleX2) / 2f;

            // Draw series sample icon
            if (s is LineSeries ls)
            {
                group.AddChild(new LineNode
                {
                    P1 = new SKPoint(sampleX1, currentY),
                    P2 = new SKPoint(sampleX2, currentY),
                    Color = ls.Color,
                    StrokeWidth = ls.StrokeWidth
                });
            }
            else if (s is ScatterSeries ss)
            {
                group.AddChild(new MarkerNode
                {
                    Center = new SKPoint(sampleMidX, currentY),
                    Shape = ss.Shape,
                    Size = Math.Min(ss.Size, 8f),
                    FillColor = ss.FillColor,
                    StrokeColor = ss.StrokeColor,
                    StrokeWidth = ss.StrokeWidth
                });
            }
            else if (s is LineAndSymbolSeries lss)
            {
                group.AddChild(new LineNode
                {
                    P1 = new SKPoint(sampleX1, currentY),
                    P2 = new SKPoint(sampleX2, currentY),
                    Color = lss.LineColor,
                    StrokeWidth = lss.LineWidth
                });
                group.AddChild(new MarkerNode
                {
                    Center = new SKPoint(sampleMidX, currentY),
                    Shape = lss.SymbolShape,
                    Size = Math.Min(lss.SymbolSize, 7f),
                    FillColor = lss.SymbolFillColor,
                    StrokeColor = lss.SymbolStrokeColor,
                    StrokeWidth = lss.SymbolStrokeWidth
                });
            }
            else if (s is BarSeries bs)
            {
                float barHalf = 5f;
                group.AddChild(new RectNode
                {
                    Rect = new SKRect(sampleMidX - barHalf, currentY - barHalf, sampleMidX + barHalf, currentY + barHalf),
                    FillColor = bs.FillColor,
                    StrokeColor = bs.StrokeColor,
                    StrokeWidth = bs.StrokeWidth
                });
            }

            // Draw series name
            float textX = sampleX2 + gap;
            group.AddChild(new TextNode
            {
                Text = string.IsNullOrEmpty(s.Name) ? "Series" : s.Name,
                Position = new SKPoint(textX, currentY - (FontSize / 2f)),
                FontFamily = FontFamily,
                TextSize = FontSize,
                Color = TextColor,
                Alignment = SKTextAlign.Left
            });

            currentY += itemHeight;
        }

        return group;
    }
}
