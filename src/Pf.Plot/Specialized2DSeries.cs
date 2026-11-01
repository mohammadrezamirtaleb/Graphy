using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Pf.Data;
using Pf.Render;
using SkiaSharp;

namespace Pf.Plot;

// ============================================================================
// P5-03: SPECIALIZED 2D PLOTS (Polar, Ternary, Radar, Quiver, Bubble, Step, Pie)
// ============================================================================

/// <summary>
/// Polar plot series mapping radius (r) and angle (theta in degrees or radians) to circular coordinates.
/// </summary>
public class PolarPlotSeries : PlotSeriesBase
{
    public bool AnglesInDegrees { get; set; } = true;
    public SKColor LineColor { get; set; } = SKColors.Navy;
    public float LineWidth { get; set; } = 2.0f;
    public bool ShowSymbols { get; set; } = true;
    public MarkerShape SymbolShape { get; set; } = MarkerShape.Circle;
    public float SymbolSize { get; set; } = 5.0f;

    public override (double MinX, double MaxX, double MinY, double MaxY) GetDataBounds()
    {
        if (YColumn is not NativeColumn<double> rCol || rCol.RowCount == 0) return (-1, 1, -1, 1);
        double maxR = 0;
        foreach (var r in rCol.AsReadOnlySpan()) if (double.IsFinite(r)) maxR = Math.Max(maxR, Math.Abs(r));
        if (maxR <= 0) maxR = 1.0;
        return (-maxR, maxR, -maxR, maxR);
    }

    [SuppressMessage("Reliability", "CA2000:Dispose objects before losing scope", Justification = "PathNode takes ownership.")]
    public override SceneNode GenerateSceneNodes(CoordinateTransform transform)
    {
        ArgumentNullException.ThrowIfNull(transform);
        if (!IsVisible || XColumn is not NativeColumn<double> thetaCol || YColumn is not NativeColumn<double> rCol)
        {
            return new GroupNode();
        }

        var group = new GroupNode();
        var thetas = thetaCol.AsReadOnlySpan();
        var radii = rCol.AsReadOnlySpan();
        int count = Math.Min(thetas.Length, radii.Length);
        if (count == 0) return group;

        float cx = transform.DataArea.MidX;
        float cy = transform.DataArea.MidY;
        float maxR = Math.Min(transform.DataArea.Width, transform.DataArea.Height) * 0.45f;

        // Find max radius in data
        double dataMaxR = 0;
        for (int i = 0; i < count; i++)
        {
            if (rCol.Mask.IsMasked(i)) continue;
            double r = radii[i];
            if (double.IsFinite(r)) dataMaxR = Math.Max(dataMaxR, r);
        }
        if (dataMaxR <= 0) dataMaxR = 1.0;

        // Render polar grid: concentric rings & radial spokes
        for (int ring = 1; ring <= 4; ring++)
        {
            float ringRadius = maxR * (ring / 4f);
            var circlePath = new SKPath();
            circlePath.AddCircle(cx, cy, ringRadius);
            group.AddChild(new PathNode
            {
                Path = circlePath,
                StrokeColor = new SKColor(200, 200, 200),
                StrokeWidth = 1f,
                DashPattern = [4, 4]
            });
        }

        for (int spoke = 0; spoke < 8; spoke++)
        {
            double angleRad = spoke * (Math.PI / 4.0);
            float sx = cx + (float)(maxR * Math.Cos(angleRad));
            float sy = cy - (float)(maxR * Math.Sin(angleRad));

            var spokePath = new SKPath();
            spokePath.MoveTo(cx, cy);
            spokePath.LineTo(sx, sy);
            group.AddChild(new PathNode
            {
                Path = spokePath,
                StrokeColor = new SKColor(210, 210, 210),
                StrokeWidth = 1f
            });
        }

        // Plot polar curve
        var curvePath = new SKPath();
        var points = new List<SKPoint>(count);
        bool first = true;

        for (int i = 0; i < count; i++)
        {
            if (thetaCol.Mask.IsMasked(i) || rCol.Mask.IsMasked(i)) { first = true; continue; }
            double t = thetas[i];
            double r = radii[i];
            if (!double.IsFinite(t) || !double.IsFinite(r)) continue;

            double angleRad = AnglesInDegrees ? (t * Math.PI / 180.0) : t;
            float screenRadius = (float)(r / dataMaxR * maxR);

            float ptX = cx + (float)(screenRadius * Math.Cos(angleRad));
            float ptY = cy - (float)(screenRadius * Math.Sin(angleRad));
            var pt = new SKPoint(ptX, ptY);
            points.Add(pt);

            if (first) { curvePath.MoveTo(pt); first = false; }
            else { curvePath.LineTo(pt); }
        }

        group.AddChild(new PathNode
        {
            Path = curvePath,
            StrokeColor = LineColor,
            StrokeWidth = LineWidth,
            IsAntialias = true
        });

        if (ShowSymbols && points.Count > 0)
        {
            group.AddChild(new MarkerNode
            {
                Points = points.ToArray(),
                Shape = SymbolShape,
                Size = SymbolSize,
                FillColor = LineColor,
                StrokeColor = SKColors.White,
                StrokeWidth = 1f
            });
        }

        return group;
    }
}

/// <summary>
/// Ternary plot series mapping 3 components (A, B, C) where A + B + C = 100% to equilateral triangle barycentric space.
/// </summary>
public class TernaryPlotSeries : PlotSeriesBase
{
    public IColumn? CColumn { get; set; }
    public SKColor SymbolColor { get; set; } = SKColors.SteelBlue;
    public float SymbolSize { get; set; } = 6f;
    public MarkerShape SymbolShape { get; set; } = MarkerShape.Circle;

    public override (double MinX, double MaxX, double MinY, double MaxY) GetDataBounds()
    {
        return (0.0, 1.0, 0.0, 1.0);
    }

    [SuppressMessage("Reliability", "CA2000:Dispose objects before losing scope", Justification = "PathNode takes ownership.")]
    public override SceneNode GenerateSceneNodes(CoordinateTransform transform)
    {
        ArgumentNullException.ThrowIfNull(transform);
        if (!IsVisible || XColumn is not NativeColumn<double> aCol ||
            YColumn is not NativeColumn<double> bCol ||
            CColumn is not NativeColumn<double> cCol)
        {
            return new GroupNode();
        }

        var group = new GroupNode();
        float left = transform.DataArea.Left + 20f;
        float right = transform.DataArea.Right - 20f;
        float bottom = transform.DataArea.Bottom - 20f;
        float top = transform.DataArea.Top + 20f;
        float midX = (left + right) / 2f;

        // Equilateral triangle vertices:
        // Top: (midX, top) -> 100% Component A
        // Bottom-Left: (left, bottom) -> 100% Component B
        // Bottom-Right: (right, bottom) -> 100% Component C
        var vA = new SKPoint(midX, top);
        var vB = new SKPoint(left, bottom);
        var vC = new SKPoint(right, bottom);

        var triPath = new SKPath();
        triPath.MoveTo(vA);
        triPath.LineTo(vB);
        triPath.LineTo(vC);
        triPath.Close();

        // Draw ternary triangle frame
        group.AddChild(new PathNode
        {
            Path = triPath,
            StrokeColor = SKColors.Black,
            StrokeWidth = 1.5f
        });

        // Barycentric mapping of data points
        var aSpan = aCol.AsReadOnlySpan();
        var bSpan = bCol.AsReadOnlySpan();
        var cSpan = cCol.AsReadOnlySpan();
        int count = Math.Min(aSpan.Length, Math.Min(bSpan.Length, cSpan.Length));
        var points = new List<SKPoint>(count);

        for (int i = 0; i < count; i++)
        {
            if (aCol.Mask.IsMasked(i) || bCol.Mask.IsMasked(i) || cCol.Mask.IsMasked(i)) continue;
            double a = aSpan[i], b = bSpan[i], c = cSpan[i];
            double sum = a + b + c;
            if (sum <= 0) continue;

            // Normalize to 1.0
            double nA = a / sum;
            double nB = b / sum;
            double nC = c / sum;

            float px = (float)(nA * vA.X + nB * vB.X + nC * vC.X);
            float py = (float)(nA * vA.Y + nB * vB.Y + nC * vC.Y);
            points.Add(new SKPoint(px, py));
        }

        group.AddChild(new MarkerNode
        {
            Points = points.ToArray(),
            Shape = SymbolShape,
            Size = SymbolSize,
            FillColor = SymbolColor,
            StrokeColor = SKColors.Black,
            StrokeWidth = 1f
        });

        return group;
    }
}

/// <summary>
/// Radar / Spider chart series comparing multiple quantitative dimensions along radial axes.
/// </summary>
public class RadarPlotSeries : PlotSeriesBase
{
    public SKColor FillColor { get; set; } = new SKColor(70, 130, 180, 100);
    public SKColor LineColor { get; set; } = SKColors.SteelBlue;
    public float LineWidth { get; set; } = 2.0f;

    [SuppressMessage("Reliability", "CA2000:Dispose objects before losing scope", Justification = "PathNode takes ownership.")]
    public override SceneNode GenerateSceneNodes(CoordinateTransform transform)
    {
        ArgumentNullException.ThrowIfNull(transform);
        if (!IsVisible || YColumn is not NativeColumn<double> valCol || valCol.RowCount < 3)
        {
            return new GroupNode();
        }

        var group = new GroupNode();
        var vals = valCol.AsReadOnlySpan();
        int k = vals.Length;

        float cx = transform.DataArea.MidX;
        float cy = transform.DataArea.MidY;
        float maxR = Math.Min(transform.DataArea.Width, transform.DataArea.Height) * 0.42f;

        double maxVal = 0;
        foreach (var v in vals) if (double.IsFinite(v)) maxVal = Math.Max(maxVal, v);
        if (maxVal <= 0) maxVal = 1.0;

        // Radial grid polygons
        for (int gridStep = 1; gridStep <= 4; gridStep++)
        {
            float r = maxR * (gridStep / 4f);
            var polyPath = new SKPath();
            for (int i = 0; i < k; i++)
            {
                double angle = i * (2.0 * Math.PI / k) - Math.PI / 2.0;
                float px = cx + (float)(r * Math.Cos(angle));
                float py = cy + (float)(r * Math.Sin(angle));
                if (i == 0) polyPath.MoveTo(px, py);
                else polyPath.LineTo(px, py);
            }
            polyPath.Close();
            group.AddChild(new PathNode { Path = polyPath, StrokeColor = new SKColor(210, 210, 210), StrokeWidth = 1f });
        }

        // Radar data polygon
        var dataPath = new SKPath();
        var markerPts = new SKPoint[k];

        for (int i = 0; i < k; i++)
        {
            double v = vals[i];
            double norm = Math.Clamp(v / maxVal, 0.0, 1.0);
            float r = (float)(norm * maxR);
            double angle = i * (2.0 * Math.PI / k) - Math.PI / 2.0;

            float px = cx + (float)(r * Math.Cos(angle));
            float py = cy + (float)(r * Math.Sin(angle));
            markerPts[i] = new SKPoint(px, py);

            if (i == 0) dataPath.MoveTo(px, py);
            else dataPath.LineTo(px, py);
        }
        dataPath.Close();

        group.AddChild(new PathNode
        {
            Path = dataPath,
            FillColor = FillColor,
            StrokeColor = LineColor,
            StrokeWidth = LineWidth,
            IsAntialias = true
        });

        group.AddChild(new MarkerNode
        {
            Points = markerPts,
            Shape = MarkerShape.Circle,
            Size = 5f,
            FillColor = LineColor,
            StrokeColor = SKColors.White,
            StrokeWidth = 1f
        });

        return group;
    }
}

/// <summary>
/// Vector / Quiver plot series rendering directional arrows with velocity/magnitude (u, v) at (x, y).
/// </summary>
public class QuiverPlotSeries : PlotSeriesBase
{
    public IColumn? UColumn { get; set; }
    public IColumn? VColumn { get; set; }
    public SKColor ArrowColor { get; set; } = SKColors.DarkSlateBlue;
    public float ArrowScale { get; set; } = 1.0f;

    [SuppressMessage("Reliability", "CA2000:Dispose objects before losing scope", Justification = "PathNode takes ownership.")]
    public override SceneNode GenerateSceneNodes(CoordinateTransform transform)
    {
        ArgumentNullException.ThrowIfNull(transform);
        if (!IsVisible || XColumn is not NativeColumn<double> xCol ||
            YColumn is not NativeColumn<double> yCol ||
            UColumn is not NativeColumn<double> uCol ||
            VColumn is not NativeColumn<double> vCol)
        {
            return new GroupNode();
        }

        var group = new GroupNode();
        var xs = xCol.AsReadOnlySpan();
        var ys = yCol.AsReadOnlySpan();
        var us = uCol.AsReadOnlySpan();
        var vs = vCol.AsReadOnlySpan();
        int count = Math.Min(Math.Min(xs.Length, ys.Length), Math.Min(us.Length, vs.Length));

        var quiverPath = new SKPath();

        for (int i = 0; i < count; i++)
        {
            if (xCol.Mask.IsMasked(i) || yCol.Mask.IsMasked(i)) continue;
            double x = xs[i], y = ys[i], u = us[i], v = vs[i];
            if (!double.IsFinite(x) || !double.IsFinite(y) || !double.IsFinite(u) || !double.IsFinite(v)) continue;

            var start = transform.ToScreen(x, y);
            var end = transform.ToScreen(x + u * ArrowScale, y + v * ArrowScale);

            // Arrow shaft
            quiverPath.MoveTo(start);
            quiverPath.LineTo(end);

            // Arrow head
            float angle = MathF.Atan2(end.Y - start.Y, end.X - start.X);
            float headLength = 7f;
            float headAngle = 0.45f;

            float h1X = end.X - headLength * MathF.Cos(angle - headAngle);
            float h1Y = end.Y - headLength * MathF.Sin(angle - headAngle);
            float h2X = end.X - headLength * MathF.Cos(angle + headAngle);
            float h2Y = end.Y - headLength * MathF.Sin(angle + headAngle);

            quiverPath.MoveTo(end);
            quiverPath.LineTo(h1X, h1Y);
            quiverPath.MoveTo(end);
            quiverPath.LineTo(h2X, h2Y);
        }

        group.AddChild(new PathNode
        {
            Path = quiverPath,
            StrokeColor = ArrowColor,
            StrokeWidth = 1.5f,
            IsAntialias = true
        });

        return group;
    }
}

/// <summary>
/// Step / staircase series with pre, post, or mid step modes.
/// </summary>
public enum StepMode
{
    Post,
    Pre,
    Mid
}

public class StepPlotSeries : PlotSeriesBase
{
    public StepMode Mode { get; set; } = StepMode.Post;
    public SKColor Color { get; set; } = SKColors.SteelBlue;
    public float StrokeWidth { get; set; } = 2.0f;

    [SuppressMessage("Reliability", "CA2000:Dispose objects before losing scope", Justification = "PathNode takes ownership.")]
    public override SceneNode GenerateSceneNodes(CoordinateTransform transform)
    {
        ArgumentNullException.ThrowIfNull(transform);
        if (!IsVisible || YColumn is not NativeColumn<double> yCol || yCol.RowCount == 0) return new GroupNode();

        var group = new GroupNode();
        var ySpan = yCol.AsReadOnlySpan();
        var xSpan = (XColumn is NativeColumn<double> xc) ? xc.AsReadOnlySpan() : default;
        int count = xSpan.IsEmpty ? ySpan.Length : Math.Min(xSpan.Length, ySpan.Length);

        var path = new SKPath();
        bool first = true;
        SKPoint prevPt = default;

        for (int i = 0; i < count; i++)
        {
            if (yCol.Mask.IsMasked(i)) { first = true; continue; }
            double x = xSpan.IsEmpty ? i : xSpan[i];
            double y = ySpan[i];
            if (!double.IsFinite(x) || !double.IsFinite(y)) { first = true; continue; }

            var curPt = transform.ToScreen(x, y);

            if (first)
            {
                path.MoveTo(curPt);
                first = false;
            }
            else
            {
                switch (Mode)
                {
                    case StepMode.Post:
                        // Move horizontally to curX, then vertically to curY
                        path.LineTo(curPt.X, prevPt.Y);
                        path.LineTo(curPt.X, curPt.Y);
                        break;
                    case StepMode.Pre:
                        // Move vertically to curY, then horizontally to curX
                        path.LineTo(prevPt.X, curPt.Y);
                        path.LineTo(curPt.X, curPt.Y);
                        break;
                    case StepMode.Mid:
                        float midX = (prevPt.X + curPt.X) / 2f;
                        path.LineTo(midX, prevPt.Y);
                        path.LineTo(midX, curPt.Y);
                        path.LineTo(curPt.X, curPt.Y);
                        break;
                }
            }
            prevPt = curPt;
        }

        group.AddChild(new PathNode
        {
            Path = path,
            StrokeColor = Color,
            StrokeWidth = StrokeWidth,
            IsAntialias = true
        });

        return group;
    }
}

/// <summary>
/// Pie and Donut chart series with proportional slices, custom inner hole radius, and labels.
/// </summary>
public class PieDonutPlotSeries : PlotSeriesBase
{
    public float HoleRatio { get; set; } // 0.0 = Pie, 0.5 = Donut
    public IReadOnlyList<SKColor>? SliceColors { get; set; }
    public bool ShowPercentageLabels { get; set; } = true;

    [SuppressMessage("Reliability", "CA2000:Dispose objects before losing scope", Justification = "PathNode takes ownership.")]
    public override SceneNode GenerateSceneNodes(CoordinateTransform transform)
    {
        ArgumentNullException.ThrowIfNull(transform);
        if (!IsVisible || YColumn is not NativeColumn<double> col || col.RowCount == 0) return new GroupNode();

        var group = new GroupNode();
        var span = col.AsReadOnlySpan();
        var vals = new List<double>();
        for (int i = 0; i < span.Length; i++)
        {
            if (col.Mask.IsMasked(i)) continue;
            double v = span[i];
            if (double.IsFinite(v) && v > 0) vals.Add(v);
        }
        if (vals.Count == 0) return group;

        double total = vals.Sum();
        float cx = transform.DataArea.MidX;
        float cy = transform.DataArea.MidY;
        float outerR = Math.Min(transform.DataArea.Width, transform.DataArea.Height) * 0.42f;
        float innerR = outerR * Math.Clamp(HoleRatio, 0f, 0.85f);

        var defaultColors = PerceptualPalettes.OkabeIto;

        float curAngle = -90f; // Start at 12 o'clock

        for (int i = 0; i < vals.Count; i++)
        {
            double sweep = (vals[i] / total) * 360.0;
            float sweepAngle = (float)sweep;

            SKColor sliceColor = (SliceColors != null && i < SliceColors.Count)
                ? SliceColors[i]
                : defaultColors[i % defaultColors.Count];

            var slicePath = new SKPath();
            var outerRect = new SKRect(cx - outerR, cy - outerR, cx + outerR, cy + outerR);

            if (innerR <= 1e-3f) // Pie slice
            {
                slicePath.MoveTo(cx, cy);
                slicePath.ArcTo(outerRect, curAngle, sweepAngle, false);
                slicePath.Close();
            }
            else // Donut ring slice
            {
                var innerRect = new SKRect(cx - innerR, cy - innerR, cx + innerR, cy + innerR);
                slicePath.ArcTo(outerRect, curAngle, sweepAngle, false);
                slicePath.ArcTo(innerRect, curAngle + sweepAngle, -sweepAngle, false);
                slicePath.Close();
            }

            group.AddChild(new PathNode
            {
                Path = slicePath,
                FillColor = sliceColor,
                StrokeColor = SKColors.White,
                StrokeWidth = 1.5f,
                IsAntialias = true
            });

            // Percentage text label
            if (ShowPercentageLabels && sweepAngle > 10f)
            {
                float midAngleRad = (curAngle + sweepAngle / 2f) * MathF.PI / 180f;
                float labelR = (outerR + innerR) / 2f;
                float lx = cx + labelR * MathF.Cos(midAngleRad);
                float ly = cy + labelR * MathF.Sin(midAngleRad);

                string pctText = ((vals[i] / total) * 100.0).ToString("F1", CultureInfo.InvariantCulture) + "%";
                group.AddChild(new TextNode
                {
                    Text = pctText,
                    Position = new SKPoint(lx, ly),
                    TextSize = 11f,
                    Color = SKColors.White
                });
            }

            curAngle += sweepAngle;
        }

        return group;
    }
}
