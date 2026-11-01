using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Pf.Data;
using Pf.Render;
using SkiaSharp;

namespace Pf.Plot;

// ============================================================================
// P5-02: MATRIX OBJECTS & GRIDDED PLOTS (Heatmaps, Contours, Profiles)
// ============================================================================

/// <summary>
/// 2D Heatmap series that maps matrix cell values to a continuous perceptual colormap.
/// </summary>
public class HeatmapPlotSeries : PlotSeriesBase
{
    public MatrixData? Matrix { get; set; }
    public Colormap Colormap { get; set; } = Colormap.Viridis;
    public double? ValueMin { get; set; }
    public double? ValueMax { get; set; }
    public bool ShowCellBorders { get; set; }
    public SKColor CellBorderColor { get; set; } = new SKColor(0, 0, 0, 40);
    public bool ShowColorScaleBar { get; set; } = true;

    public override (double MinX, double MaxX, double MinY, double MaxY) GetDataBounds()
    {
        if (Matrix == null || Matrix.RowCount == 0 || Matrix.ColumnCount == 0)
        {
            return (0, 1, 0, 1);
        }
        return (Matrix.XMin, Matrix.XMax, Matrix.YMin, Matrix.YMax);
    }

    public override SceneNode GenerateSceneNodes(CoordinateTransform transform)
    {
        ArgumentNullException.ThrowIfNull(transform);
        if (!IsVisible || Matrix == null || Matrix.RowCount == 0 || Matrix.ColumnCount == 0)
        {
            return new GroupNode();
        }

        var group = new GroupNode();
        var (autoMin, autoMax) = Matrix.GetZRange();
        double minZ = ValueMin ?? autoMin;
        double maxZ = ValueMax ?? autoMax;
        if (minZ >= maxZ) { minZ -= 0.5; maxZ += 0.5; }

        int rows = Matrix.RowCount;
        int cols = Matrix.ColumnCount;
        double halfStepX = Matrix.StepX / 2.0;
        double halfStepY = Matrix.StepY / 2.0;

        // Group tiles by color into buckets for high-speed batch rendering
        var colorBuckets = new Dictionary<SKColor, List<SKRect>>();

        for (int r = 0; r < rows; r++)
        {
            double yCenter = Matrix.GetY(r);
            double y0 = yCenter - halfStepY;
            double y1 = yCenter + halfStepY;
            float sY0 = transform.ToScreenY(y0);
            float sY1 = transform.ToScreenY(y1);

            for (int c = 0; c < cols; c++)
            {
                double val = Matrix[r, c];
                if (!double.IsFinite(val)) continue;

                double xCenter = Matrix.GetX(c);
                double x0 = xCenter - halfStepX;
                double x1 = xCenter + halfStepX;
                float sX0 = transform.ToScreenX(x0);
                float sX1 = transform.ToScreenX(x1);

                SKColor cellColor = Colormap.Map(val, minZ, maxZ);
                var cellRect = new SKRect(Math.Min(sX0, sX1), Math.Min(sY0, sY1), Math.Max(sX0, sX1), Math.Max(sY0, sY1));

                if (!colorBuckets.TryGetValue(cellColor, out var rectList))
                {
                    rectList = [];
                    colorBuckets[cellColor] = rectList;
                }
                rectList.Add(cellRect);
            }
        }

        foreach (var (color, rects) in colorBuckets)
        {
            foreach (var rect in rects)
            {
                group.AddChild(new RectNode
                {
                    Rect = rect,
                    FillColor = color,
                    StrokeColor = ShowCellBorders ? CellBorderColor : SKColors.Transparent,
                    StrokeWidth = ShowCellBorders ? 1f : 0f
                });
            }
        }

        // Render Color Scale Bar if enabled
        if (ShowColorScaleBar)
        {
            group.AddChild(GenerateColorScaleBar(transform, minZ, maxZ));
        }

        return group;
    }

    [SuppressMessage("Reliability", "CA2000:Dispose objects before losing scope", Justification = "barGroup takes ownership.")]
    private GroupNode GenerateColorScaleBar(CoordinateTransform transform, double minZ, double maxZ)
    {
        var barGroup = new GroupNode();
        float barWidth = 14f;
        float barHeight = Math.Min(200f, transform.DataArea.Height * 0.7f);
        float barRight = transform.DataArea.Right + 35f;
        float barTop = transform.DataArea.Top + (transform.DataArea.Height - barHeight) / 2f;

        int slices = 40;
        float sliceHeight = barHeight / slices;

        for (int i = 0; i < slices; i++)
        {
            float norm = (float)i / (slices - 1);
            double val = minZ + norm * (maxZ - minZ);
            SKColor sliceColor = Colormap.Map(val, minZ, maxZ);

            float curTop = barTop + barHeight - (i + 1) * sliceHeight;
            barGroup.AddChild(new RectNode
            {
                Rect = new SKRect(barRight, curTop, barRight + barWidth, curTop + sliceHeight),
                FillColor = sliceColor,
                StrokeColor = SKColors.Transparent
            });
        }

        // Border around bar
        barGroup.AddChild(new RectNode
        {
            Rect = new SKRect(barRight, barTop, barRight + barWidth, barTop + barHeight),
            FillColor = SKColors.Transparent,
            StrokeColor = SKColors.Black,
            StrokeWidth = 1f
        });

        // Min and Max text labels
        barGroup.AddChild(new TextNode
        {
            Text = maxZ.ToString("G4", CultureInfo.InvariantCulture),
            Position = new SKPoint(barRight + barWidth + 6, barTop + 10),
            TextSize = 10f,
            Color = SKColors.Black
        });
        barGroup.AddChild(new TextNode
        {
            Text = minZ.ToString("G4", CultureInfo.InvariantCulture),
            Position = new SKPoint(barRight + barWidth + 6, barTop + barHeight),
            TextSize = 10f,
            Color = SKColors.Black
        });

        return barGroup;
    }
}

/// <summary>
/// 2D Contour isoline plot series generated from regular matrix grids via Marching Squares.
/// </summary>
public class ContourPlotSeries : PlotSeriesBase
{
    public MatrixData? Matrix { get; set; }
    public int LevelCount { get; set; } = 10;
    public Colormap Colormap { get; set; } = Colormap.Turbo;
    public float ContourLineWidth { get; set; } = 1.5f;
    public bool ShowLabels { get; set; } = true;

    public override (double MinX, double MaxX, double MinY, double MaxY) GetDataBounds()
    {
        if (Matrix == null) return (0, 1, 0, 1);
        return (Matrix.XMin, Matrix.XMax, Matrix.YMin, Matrix.YMax);
    }

    [SuppressMessage("Reliability", "CA2000:Dispose objects before losing scope", Justification = "PathNode takes ownership.")]
    public override SceneNode GenerateSceneNodes(CoordinateTransform transform)
    {
        ArgumentNullException.ThrowIfNull(transform);
        if (!IsVisible || Matrix == null || Matrix.RowCount < 2 || Matrix.ColumnCount < 2)
        {
            return new GroupNode();
        }

        var group = new GroupNode();
        var (minZ, maxZ) = Matrix.GetZRange();
        if (minZ >= maxZ) return group;

        int levels = Math.Max(2, LevelCount);
        double stepZ = (maxZ - minZ) / (levels + 1);

        // For each contour level, run marching squares
        for (int l = 1; l <= levels; l++)
        {
            double isoLevel = minZ + l * stepZ;
            SKColor levelColor = Colormap.Map(isoLevel, minZ, maxZ);

            var path = new SKPath();
            var segments = MarchingSquares(Matrix, isoLevel);

            if (segments.Count == 0) continue;

            for (int i = 0; i < segments.Count; i++)
            {
                var (p1, p2) = segments[i];
                var s1 = transform.ToScreen(p1.X, p1.Y);
                var s2 = transform.ToScreen(p2.X, p2.Y);

                path.MoveTo(s1);
                path.LineTo(s2);

                // Add contour numeric label at midpoint of middle segment
                if (ShowLabels && i == segments.Count / 2)
                {
                    var mid = new SKPoint((s1.X + s2.X) / 2f, (s1.Y + s2.Y) / 2f);
                    group.AddChild(new TextNode
                    {
                        Text = isoLevel.ToString("G3", CultureInfo.InvariantCulture),
                        Position = mid,
                        TextSize = 9f,
                        Color = levelColor
                    });
                }
            }

            group.AddChild(new PathNode
            {
                Path = path,
                StrokeColor = levelColor,
                StrokeWidth = ContourLineWidth,
                IsAntialias = true
            });
        }

        return group;
    }

    /// <summary>
    /// Marching squares cell-by-cell linear interpolation.
    /// </summary>
    private static List<((double X, double Y) P1, (double X, double Y) P2)> MarchingSquares(MatrixData mat, double level)
    {
        var segments = new List<((double, double), (double, double))>();
        int rows = mat.RowCount;
        int cols = mat.ColumnCount;

        for (int r = 0; r < rows - 1; r++)
        {
            for (int c = 0; c < cols - 1; c++)
            {
                double zBL = mat[r, c];         // Bottom-Left
                double zBR = mat[r, c + 1];     // Bottom-Right
                double zTR = mat[r + 1, c + 1]; // Top-Right
                double zTL = mat[r + 1, c];     // Top-Left

                int cellIndex = 0;
                if (zBL >= level) cellIndex |= 1;
                if (zBR >= level) cellIndex |= 2;
                if (zTR >= level) cellIndex |= 4;
                if (zTL >= level) cellIndex |= 8;

                if (cellIndex is 0 or 15) continue; // All above or all below

                double xL = mat.GetX(c);
                double xR = mat.GetX(c + 1);
                double yB = mat.GetY(r);
                double yT = mat.GetY(r + 1);

                // Midpoints with linear interpolation
                (double X, double Y) bottom = (Lerp(xL, xR, zBL, zBR, level), yB);
                (double X, double Y) right  = (xR, Lerp(yB, yT, zBR, zTR, level));
                (double X, double Y) top    = (Lerp(xL, xR, zTL, zTR, level), yT);
                (double X, double Y) left   = (xL, Lerp(yB, yT, zBL, zTL, level));

                switch (cellIndex)
                {
                    case 1 or 14: segments.Add((bottom, left)); break;
                    case 2 or 13: segments.Add((bottom, right)); break;
                    case 3 or 12: segments.Add((left, right)); break;
                    case 4 or 11: segments.Add((top, right)); break;
                    case 5: segments.Add((bottom, left)); segments.Add((top, right)); break; // Saddle
                    case 6 or 9:  segments.Add((bottom, top)); break;
                    case 7 or 8:  segments.Add((top, left)); break;
                    case 10: segments.Add((bottom, right)); segments.Add((top, left)); break; // Saddle
                }
            }
        }

        return segments;
    }

    private static double Lerp(double pA, double pB, double zA, double zB, double target)
    {
        double diff = zB - zA;
        if (Math.Abs(diff) < 1e-12) return (pA + pB) / 2.0;
        double frac = (target - zA) / diff;
        return pA + frac * (pB - pA);
    }
}
