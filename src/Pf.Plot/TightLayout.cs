using System;
using SkiaSharp;

namespace Pf.Plot;

public static class TightLayout
{
    public static SKRect ComputeDataArea(
        float canvasWidth,
        float canvasHeight,
        string title,
        Axis bottomAxis,
        Axis leftAxis,
        Axis? topAxis = null,
        Axis? rightAxis = null,
        Legend? legend = null)
    {
        ArgumentNullException.ThrowIfNull(bottomAxis);
        ArgumentNullException.ThrowIfNull(leftAxis);

        float minMargin = 15f;

        // 1. Top margin (Title + Top Axis)
        float topMargin = minMargin;
        if (!string.IsNullOrEmpty(title))
        {
            topMargin += 24f;
        }
        if (topAxis != null && topAxis.ShowLine)
        {
            topMargin += topAxis.MajorTickLength + topAxis.TickLabelFontSize + 8f;
            if (!string.IsNullOrEmpty(topAxis.Title)) topMargin += topAxis.TitleFontSize + 6f;
        }

        // 2. Bottom margin (Bottom Axis)
        float bottomMargin = minMargin;
        if (bottomAxis.ShowLine)
        {
            bottomMargin += bottomAxis.MajorTickLength + bottomAxis.TickLabelFontSize + 10f;
            if (!string.IsNullOrEmpty(bottomAxis.Title))
            {
                bottomMargin += bottomAxis.TitleFontSize + 8f;
            }
        }

        // 3. Left margin (Left Axis)
        float leftMargin = minMargin;
        if (leftAxis.ShowLine)
        {
            // Estimate max tick label width
            float estimatedLabelWidth = 35f;
            leftMargin += leftAxis.MajorTickLength + estimatedLabelWidth + 8f;
            if (!string.IsNullOrEmpty(leftAxis.Title))
            {
                leftMargin += leftAxis.TitleFontSize + 12f;
            }
        }

        // 4. Right margin (Right Axis + Legend)
        float rightMargin = minMargin;
        if (rightAxis != null && rightAxis.ShowLine)
        {
            rightMargin += rightAxis.MajorTickLength + 35f + 8f;
            if (!string.IsNullOrEmpty(rightAxis.Title)) rightMargin += rightAxis.TitleFontSize + 12f;
        }
        if (legend != null && legend.IsVisible && legend.Placement == LegendPlacement.OutsideRight)
        {
            rightMargin += 120f;
        }

        float left = Math.Max(minMargin, leftMargin);
        float top = Math.Max(minMargin, topMargin);
        float right = Math.Max(left + 50f, canvasWidth - rightMargin);
        float bottom = Math.Max(top + 50f, canvasHeight - bottomMargin);

        return new SKRect(left, top, right, bottom);
    }
}
