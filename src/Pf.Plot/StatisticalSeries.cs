using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Linq;
using Pf.Data;
using Pf.Render;
using SkiaSharp;

namespace Pf.Plot;

// ============================================================================
// P5-01: STATISTICAL PLOT SERIES
// ============================================================================

/// <summary>
/// Histogram series with support for count, density, probability, cumulative modes,
/// and optional overlay distribution fit curve.
/// </summary>
public class HistogramPlotSeries : PlotSeriesBase
{
    public int BinCount { get; set; } = 20;
    public bool IsCumulative { get; set; }
    public bool ShowFitCurve { get; set; }
    public SKColor FillColor { get; set; } = new SKColor(70, 130, 180, 200); // SteelBlue translucent
    public SKColor StrokeColor { get; set; } = SKColors.SteelBlue;
    public float StrokeWidth { get; set; } = 1.0f;
    public SKColor FitCurveColor { get; set; } = SKColors.Crimson;
    public float FitCurveWidth { get; set; } = 2.0f;

    public override (double MinX, double MaxX, double MinY, double MaxY) GetDataBounds()
    {
        if (YColumn is not NativeColumn<double> col || col.RowCount == 0)
        {
            return (0, 1, 0, 1);
        }

        var (min, max, maxCount) = ComputeBins();
        return (min, max, 0, maxCount * 1.1);
    }

    private (double Min, double Max, double MaxCount) ComputeBins()
    {
        if (YColumn is not NativeColumn<double> col || col.RowCount == 0) return (0, 1, 1);
        var span = col.AsReadOnlySpan();
        double min = double.MaxValue, max = double.MinValue;
        int valid = 0;
        for (int i = 0; i < span.Length; i++)
        {
            if (col.Mask.IsMasked(i)) continue;
            double v = span[i];
            if (double.IsFinite(v))
            {
                min = Math.Min(min, v);
                max = Math.Max(max, v);
                valid++;
            }
        }
        if (valid == 0 || min >= max) return (min - 1, max + 1, 1);

        int bins = Math.Max(2, BinCount);
        double binWidth = (max - min) / bins;
        var counts = new double[bins];

        for (int i = 0; i < span.Length; i++)
        {
            if (col.Mask.IsMasked(i)) continue;
            double v = span[i];
            if (double.IsFinite(v))
            {
                int b = (int)((v - min) / binWidth);
                if (b >= bins) b = bins - 1;
                counts[b]++;
            }
        }

        if (IsCumulative)
        {
            double cum = 0;
            for (int b = 0; b < bins; b++)
            {
                cum += counts[b];
                counts[b] = cum;
            }
        }

        double maxCount = counts.Max();
        return (min, max, maxCount);
    }

    [SuppressMessage("Reliability", "CA2000:Dispose objects before losing scope", Justification = "PathNode takes ownership.")]
    public override SceneNode GenerateSceneNodes(CoordinateTransform transform)
    {
        ArgumentNullException.ThrowIfNull(transform);
        if (!IsVisible || YColumn is not NativeColumn<double> col || col.RowCount == 0)
        {
            return new GroupNode();
        }

        var group = new GroupNode();
        var span = col.AsReadOnlySpan();
        double min = double.MaxValue, max = double.MinValue;
        var validData = new List<double>(span.Length);

        for (int i = 0; i < span.Length; i++)
        {
            if (col.Mask.IsMasked(i)) continue;
            double v = span[i];
            if (double.IsFinite(v))
            {
                min = Math.Min(min, v);
                max = Math.Max(max, v);
                validData.Add(v);
            }
        }

        if (validData.Count == 0 || min >= max) return group;

        int bins = Math.Max(2, BinCount);
        double binWidth = (max - min) / bins;
        var counts = new double[bins];

        foreach (double v in validData)
        {
            int b = (int)((v - min) / binWidth);
            if (b >= bins) b = bins - 1;
            counts[b]++;
        }

        if (IsCumulative)
        {
            double cum = 0;
            for (int b = 0; b < bins; b++)
            {
                cum += counts[b];
                counts[b] = cum;
            }
        }

        // Draw histogram bars
        for (int b = 0; b < bins; b++)
        {
            double xLeft = min + b * binWidth;
            double xRight = xLeft + binWidth;
            double yVal = counts[b];

            float sLeft = transform.ToScreenX(xLeft);
            float sRight = transform.ToScreenX(xRight);
            float sTop = transform.ToScreenY(yVal);
            float sBottom = transform.ToScreenY(0);

            var rect = new SKRect(Math.Min(sLeft, sRight), Math.Min(sTop, sBottom), Math.Max(sLeft, sRight), Math.Max(sTop, sBottom));
            group.AddChild(new RectNode
            {
                Rect = rect,
                FillColor = FillColor,
                StrokeColor = StrokeColor,
                StrokeWidth = StrokeWidth
            });
        }

        // Overlay Gaussian fit curve if requested
        if (ShowFitCurve && validData.Count > 1)
        {
            double mean = validData.Average();
            double sumSq = validData.Sum(v => (v - mean) * (v - mean));
            double sd = Math.Sqrt(sumSq / (validData.Count - 1));

            if (sd > 1e-12)
            {
                var curvePath = new SKPath();
                int steps = 100;
                double stepX = (max - min) / steps;
                bool first = true;

                for (int s = 0; s <= steps; s++)
                {
                    double curX = min + s * stepX;
                    // Standard normal density scaled to histogram peak
                    double z = (curX - mean) / sd;
                    double pdf = Math.Exp(-0.5 * z * z) / (sd * Math.Sqrt(2 * Math.PI));
                    double curveY = pdf * validData.Count * binWidth;

                    float ptX = transform.ToScreenX(curX);
                    float ptY = transform.ToScreenY(curveY);

                    if (first) { curvePath.MoveTo(ptX, ptY); first = false; }
                    else { curvePath.LineTo(ptX, ptY); }
                }

                group.AddChild(new PathNode
                {
                    Path = curvePath,
                    StrokeColor = FitCurveColor,
                    StrokeWidth = FitCurveWidth,
                    IsAntialias = true
                });
            }
        }

        return group;
    }
}

/// <summary>
/// Box and whisker series (Tukey box plot) with outlier points.
/// </summary>
public class BoxPlotSeries : PlotSeriesBase
{
    public double PositionX { get; set; } = 1.0;
    public float BoxWidth { get; set; } = 0.5f;
    public SKColor BoxColor { get; set; } = new SKColor(70, 130, 180, 180);
    public SKColor WhiskerColor { get; set; } = SKColors.Black;
    public float WhiskerWidth { get; set; } = 1.5f;
    public SKColor MedianColor { get; set; } = SKColors.Crimson;
    public float MedianWidth { get; set; } = 2.0f;
    public bool ShowOutliers { get; set; } = true;
    public SKColor OutlierColor { get; set; } = SKColors.DarkRed;

    public override (double MinX, double MaxX, double MinY, double MaxY) GetDataBounds()
    {
        if (YColumn is not NativeColumn<double> col || col.RowCount == 0) return (0, 2, 0, 1);
        var stats = ComputeStats();
        return (PositionX - 1.0, PositionX + 1.0, stats.Min, stats.Max);
    }

    private (double Min, double Q1, double Median, double Q3, double Max, List<double> Outliers) ComputeStats()
    {
        if (YColumn is not NativeColumn<double> col || col.RowCount == 0) return (0, 0, 0, 0, 0, []);
        var span = col.AsReadOnlySpan();
        var vals = new List<double>(span.Length);
        for (int i = 0; i < span.Length; i++)
        {
            if (col.Mask.IsMasked(i)) continue;
            double v = span[i];
            if (double.IsFinite(v)) vals.Add(v);
        }
        if (vals.Count == 0) return (0, 0, 0, 0, 0, []);

        vals.Sort();
        int n = vals.Count;
        double median = GetPercentile(vals, 0.5);
        double q1 = GetPercentile(vals, 0.25);
        double q3 = GetPercentile(vals, 0.75);
        double iqr = q3 - q1;

        double lowLimit = q1 - 1.5 * iqr;
        double highLimit = q3 + 1.5 * iqr;

        var outliers = new List<double>();
        double whiskerLow = q1;
        double whiskerHigh = q3;

        foreach (var v in vals)
        {
            if (v < lowLimit || v > highLimit) outliers.Add(v);
            else
            {
                whiskerLow = Math.Min(whiskerLow, v);
                whiskerHigh = Math.Max(whiskerHigh, v);
            }
        }

        return (vals[0], q1, median, q3, vals[^1], outliers);
    }

    private static double GetPercentile(List<double> sorted, double p)
    {
        if (sorted.Count == 1) return sorted[0];
        double idx = p * (sorted.Count - 1);
        int lower = (int)Math.Floor(idx);
        int upper = (int)Math.Ceiling(idx);
        if (lower == upper) return sorted[lower];
        double fraction = idx - lower;
        return sorted[lower] * (1 - fraction) + sorted[upper] * fraction;
    }

    [SuppressMessage("Reliability", "CA2000:Dispose objects before losing scope", Justification = "PathNode takes ownership.")]
    public override SceneNode GenerateSceneNodes(CoordinateTransform transform)
    {
        ArgumentNullException.ThrowIfNull(transform);
        if (!IsVisible || YColumn is not NativeColumn<double> col || col.RowCount == 0)
        {
            return new GroupNode();
        }

        var group = new GroupNode();
        var stats = ComputeStats();

        float centerScreenX = transform.ToScreenX(PositionX);
        float halfBoxWidthPixels = Math.Abs(transform.ToScreenX(PositionX + BoxWidth / 2.0) - centerScreenX);

        float sQ1 = transform.ToScreenY(stats.Q1);
        float sQ3 = transform.ToScreenY(stats.Q3);
        float sMed = transform.ToScreenY(stats.Median);
        float sLow = transform.ToScreenY(stats.Min);
        float sHigh = transform.ToScreenY(stats.Max);

        // Whiskers line
        var whiskerPath = new SKPath();
        whiskerPath.MoveTo(centerScreenX, sQ1);
        whiskerPath.LineTo(centerScreenX, sLow);
        whiskerPath.MoveTo(centerScreenX - halfBoxWidthPixels * 0.4f, sLow);
        whiskerPath.LineTo(centerScreenX + halfBoxWidthPixels * 0.4f, sLow);

        whiskerPath.MoveTo(centerScreenX, sQ3);
        whiskerPath.LineTo(centerScreenX, sHigh);
        whiskerPath.MoveTo(centerScreenX - halfBoxWidthPixels * 0.4f, sHigh);
        whiskerPath.LineTo(centerScreenX + halfBoxWidthPixels * 0.4f, sHigh);

        group.AddChild(new PathNode
        {
            Path = whiskerPath,
            StrokeColor = WhiskerColor,
            StrokeWidth = WhiskerWidth
        });

        // Box rect (Q1 to Q3)
        var boxRect = new SKRect(
            centerScreenX - halfBoxWidthPixels,
            Math.Min(sQ1, sQ3),
            centerScreenX + halfBoxWidthPixels,
            Math.Max(sQ1, sQ3)
        );

        group.AddChild(new RectNode
        {
            Rect = boxRect,
            FillColor = BoxColor,
            StrokeColor = WhiskerColor,
            StrokeWidth = WhiskerWidth
        });

        // Median line
        var medianPath = new SKPath();
        medianPath.MoveTo(centerScreenX - halfBoxWidthPixels, sMed);
        medianPath.LineTo(centerScreenX + halfBoxWidthPixels, sMed);

        group.AddChild(new PathNode
        {
            Path = medianPath,
            StrokeColor = MedianColor,
            StrokeWidth = MedianWidth
        });

        // Outlier dots
        if (ShowOutliers && stats.Outliers.Count > 0)
        {
            var pts = stats.Outliers.Select(o => new SKPoint(centerScreenX, transform.ToScreenY(o))).ToArray();
            group.AddChild(new MarkerNode
            {
                Points = pts,
                Shape = MarkerShape.Circle,
                Size = 4f,
                FillColor = OutlierColor,
                StrokeColor = SKColors.Black,
                StrokeWidth = 1f
            });
        }

        return group;
    }
}

/// <summary>
/// Violin plot series combining kernel density estimation (KDE) contour with inner box summary.
/// </summary>
public class ViolinPlotSeries : PlotSeriesBase
{
    public double PositionX { get; set; } = 1.0;
    public float ViolinWidth { get; set; } = 0.6f;
    public SKColor BodyColor { get; set; } = new SKColor(144, 238, 144, 180); // LightGreen
    public SKColor OutlineColor { get; set; } = SKColors.ForestGreen;
    public float OutlineWidth { get; set; } = 1.5f;

    [SuppressMessage("Reliability", "CA2000:Dispose objects before losing scope", Justification = "PathNode takes ownership.")]
    public override SceneNode GenerateSceneNodes(CoordinateTransform transform)
    {
        ArgumentNullException.ThrowIfNull(transform);
        if (!IsVisible || YColumn is not NativeColumn<double> col || col.RowCount < 2)
        {
            return new GroupNode();
        }

        var group = new GroupNode();
        var span = col.AsReadOnlySpan();
        var vals = new List<double>();
        for (int i = 0; i < span.Length; i++)
        {
            if (col.Mask.IsMasked(i)) continue;
            double v = span[i];
            if (double.IsFinite(v)) vals.Add(v);
        }
        if (vals.Count < 2) return group;

        vals.Sort();
        double min = vals[0], max = vals[^1];
        if (min >= max) return group;

        // Silverman's rule of thumb for bandwidth
        double mean = vals.Average();
        double variance = vals.Sum(v => (v - mean) * (v - mean)) / (vals.Count - 1);
        double sd = Math.Sqrt(variance);
        double bandwidth = 1.06 * sd * Math.Pow(vals.Count, -0.2);
        if (bandwidth <= 0) bandwidth = (max - min) / 10.0;

        int samplePoints = 60;
        double step = (max - min) / (samplePoints - 1);
        var densityValues = new double[samplePoints];
        double maxDensity = 0;

        for (int i = 0; i < samplePoints; i++)
        {
            double yVal = min + i * step;
            double dens = 0;
            foreach (double dataPt in vals)
            {
                double u = (yVal - dataPt) / bandwidth;
                dens += Math.Exp(-0.5 * u * u) / (Math.Sqrt(2 * Math.PI) * bandwidth);
            }
            dens /= vals.Count;
            densityValues[i] = dens;
            maxDensity = Math.Max(maxDensity, dens);
        }

        if (maxDensity <= 0) maxDensity = 1.0;

        // Generate mirrored violin polygon
        var violinPath = new SKPath();
        float centerX = transform.ToScreenX(PositionX);
        float maxScreenOffset = Math.Abs(transform.ToScreenX(PositionX + ViolinWidth / 2.0) - centerX);

        // Right side
        for (int i = 0; i < samplePoints; i++)
        {
            double yVal = min + i * step;
            float sY = transform.ToScreenY(yVal);
            float sX = centerX + (float)(densityValues[i] / maxDensity * maxScreenOffset);
            if (i == 0) violinPath.MoveTo(sX, sY);
            else violinPath.LineTo(sX, sY);
        }

        // Left side (reverse order)
        for (int i = samplePoints - 1; i >= 0; i--)
        {
            double yVal = min + i * step;
            float sY = transform.ToScreenY(yVal);
            float sX = centerX - (float)(densityValues[i] / maxDensity * maxScreenOffset);
            violinPath.LineTo(sX, sY);
        }
        violinPath.Close();

        group.AddChild(new PathNode
        {
            Path = violinPath,
            FillColor = BodyColor,
            StrokeColor = OutlineColor,
            StrokeWidth = OutlineWidth,
            IsAntialias = true
        });

        // Median white circle
        double median = vals[vals.Count / 2];
        group.AddChild(new MarkerNode
        {
            Points = [new SKPoint(centerX, transform.ToScreenY(median))],
            Shape = MarkerShape.Circle,
            Size = 5f,
            FillColor = SKColors.White,
            StrokeColor = SKColors.Black,
            StrokeWidth = 1.5f
        });

        return group;
    }
}

/// <summary>
/// Dot / strip / swarm plot with deterministic jitter to prevent overlap.
/// </summary>
public class DotPlotSeries : PlotSeriesBase
{
    public double PositionX { get; set; } = 1.0;
    public float JitterWidth { get; set; } = 0.3f;
    public float DotSize { get; set; } = 5f;
    public SKColor DotColor { get; set; } = new SKColor(65, 105, 225, 200); // RoyalBlue translucent
    public MarkerShape Shape { get; set; } = MarkerShape.Circle;

    public override SceneNode GenerateSceneNodes(CoordinateTransform transform)
    {
        ArgumentNullException.ThrowIfNull(transform);
        if (!IsVisible || YColumn is not NativeColumn<double> col || col.RowCount == 0)
        {
            return new GroupNode();
        }

        var span = col.AsReadOnlySpan();
        var pts = new List<SKPoint>(span.Length);

        for (int i = 0; i < span.Length; i++)
        {
            if (col.Mask.IsMasked(i)) continue;
            double yVal = span[i];
            if (!double.IsFinite(yVal)) continue;

            // Pseudo-random deterministic hash jitter based on index
            double pseudoRandom = (Math.Sin(i * 12.9898 + 78.233) * 43758.5453) % 1.0;
            double offsetX = (pseudoRandom - 0.5) * JitterWidth;

            pts.Add(transform.ToScreen(PositionX + offsetX, yVal));
        }

        var group = new GroupNode();
        group.AddChild(new MarkerNode
        {
            Points = pts.ToArray(),
            Shape = Shape,
            Size = DotSize,
            FillColor = DotColor,
            StrokeColor = SKColors.Navy,
            StrokeWidth = 1f
        });

        return group;
    }
}

/// <summary>
/// Quantile-Quantile (Q-Q) normal probability plot with reference diagonal line.
/// </summary>
public class QQPlotSeries : PlotSeriesBase
{
    public SKColor PointColor { get; set; } = SKColors.DarkSlateGray;
    public SKColor ReferenceLineColor { get; set; } = SKColors.Crimson;
    public float ReferenceLineWidth { get; set; } = 1.5f;

    public override (double MinX, double MaxX, double MinY, double MaxY) GetDataBounds()
    {
        if (YColumn is not NativeColumn<double> col || col.RowCount == 0) return (-3, 3, 0, 1);
        var span = col.AsReadOnlySpan();
        double minY = double.MaxValue, maxY = double.MinValue;
        foreach (var v in span)
        {
            if (double.IsFinite(v)) { minY = Math.Min(minY, v); maxY = Math.Max(maxY, v); }
        }
        return (-3.0, 3.0, minY, maxY);
    }

    [SuppressMessage("Reliability", "CA2000:Dispose objects before losing scope", Justification = "PathNode takes ownership.")]
    public override SceneNode GenerateSceneNodes(CoordinateTransform transform)
    {
        ArgumentNullException.ThrowIfNull(transform);
        if (!IsVisible || YColumn is not NativeColumn<double> col || col.RowCount == 0)
        {
            return new GroupNode();
        }

        var group = new GroupNode();
        var span = col.AsReadOnlySpan();
        var vals = new List<double>();
        for (int i = 0; i < span.Length; i++)
        {
            if (col.Mask.IsMasked(i)) continue;
            double v = span[i];
            if (double.IsFinite(v)) vals.Add(v);
        }
        if (vals.Count == 0) return group;

        vals.Sort();
        int n = vals.Count;

        // Compute sample and theoretical quantiles
        var pts = new SKPoint[n];
        for (int i = 0; i < n; i++)
        {
            // Blom's plotting position: (i - 3/8) / (n + 1/4)
            double p = (i + 1 - 0.375) / (n + 0.25);
            double theoreticalZ = InvNorm(p);
            pts[i] = transform.ToScreen(theoreticalZ, vals[i]);
        }

        // Q1 and Q3 for reference line
        double q1Y = vals[(int)(0.25 * n)];
        double q3Y = vals[(int)(0.75 * n)];
        double q1Z = InvNorm(0.25);
        double q3Z = InvNorm(0.75);

        double slope = (q3Y - q1Y) / (q3Z - q1Z);
        double intercept = q1Y - slope * q1Z;

        double lineZ1 = -3.5, lineZ2 = 3.5;
        var refLinePath = new SKPath();
        refLinePath.MoveTo(transform.ToScreen(lineZ1, intercept + slope * lineZ1));
        refLinePath.LineTo(transform.ToScreen(lineZ2, intercept + slope * lineZ2));

        group.AddChild(new PathNode
        {
            Path = refLinePath,
            StrokeColor = ReferenceLineColor,
            StrokeWidth = ReferenceLineWidth,
            DashPattern = [6, 4]
        });

        group.AddChild(new MarkerNode
        {
            Points = pts,
            Shape = MarkerShape.Circle,
            Size = 5f,
            FillColor = PointColor,
            StrokeColor = SKColors.Black,
            StrokeWidth = 1f
        });

        return group;
    }

    private static double InvNorm(double p)
    {
        // Acklam's inverse normal approximation
        double a1 = -39.69683028665376, a2 = 220.9460984245205, a3 = -275.9285104469687;
        double a4 = 138.3577518672690, a5 = -30.66479806614716, a6 = 2.506628277459239;
        double b1 = -54.47609879822406, b2 = 161.5858368580409, b3 = -155.6989798598866;
        double b4 = 66.80131188771972, b5 = -13.28068155288572;
        double c1 = -0.007784894002430293, c2 = -0.3223964580411365, c3 = -2.400758277161838;
        double c4 = -2.549732539343734, c5 = 4.374664141464968, c6 = 2.938163982698783;
        double d1 = 0.007784695709041462, d2 = 0.3224671290700398, d3 = 2.445134137142996, d4 = 3.754408661907416;

        if (p <= 0) return -6.0;
        if (p >= 1) return 6.0;

        double q, r;
        if (p < 0.02425)
        {
            q = Math.Sqrt(-2 * Math.Log(p));
            return (((((c1 * q + c2) * q + c3) * q + c4) * q + c5) * q + c6) /
                   ((((d1 * q + d2) * q + d3) * q + d4) * q + 1);
        }
        if (p <= 1 - 0.02425)
        {
            q = p - 0.5;
            r = q * q;
            return (((((a1 * r + a2) * r + a3) * r + a4) * r + a5) * r + a6) * q /
                   (((((b1 * r + b2) * r + b3) * r + b4) * r + b5) * r + 1);
        }
        q = Math.Sqrt(-2 * Math.Log(1 - p));
        return -(((((c1 * q + c2) * q + c3) * q + c4) * q + c5) * q + c6) /
                ((((d1 * q + d2) * q + d3) * q + d4) * q + 1);
    }
}

/// <summary>
/// Pareto chart series: sorted descending bars + cumulative 80/20 percentage polyline.
/// </summary>
public class ParetoSeries : PlotSeriesBase
{
    public SKColor BarColor { get; set; } = new SKColor(65, 105, 225, 220); // RoyalBlue
    public SKColor LineColor { get; set; } = SKColors.DarkOrange;
    public float LineWidth { get; set; } = 2.5f;

    [SuppressMessage("Reliability", "CA2000:Dispose objects before losing scope", Justification = "PathNode takes ownership.")]
    public override SceneNode GenerateSceneNodes(CoordinateTransform transform)
    {
        ArgumentNullException.ThrowIfNull(transform);
        if (!IsVisible || YColumn is not NativeColumn<double> col || col.RowCount == 0) return new GroupNode();

        var group = new GroupNode();
        var span = col.AsReadOnlySpan();
        var items = new List<double>();
        for (int i = 0; i < span.Length; i++)
        {
            if (col.Mask.IsMasked(i)) continue;
            double v = span[i];
            if (double.IsFinite(v) && v >= 0) items.Add(v);
        }
        if (items.Count == 0) return group;

        // Sort descending for Pareto
        items.Sort((a, b) => b.CompareTo(a));
        double total = items.Sum();
        if (total <= 0) total = 1.0;

        int n = items.Count;
        float slotWidth = transform.DataArea.Width / n;
        float barWidth = slotWidth * 0.8f;

        var cumPath = new SKPath();
        var markerPts = new SKPoint[n];
        double cumSum = 0;

        for (int i = 0; i < n; i++)
        {
            double val = items[i];
            cumSum += val;
            double cumPercent = (cumSum / total) * 100.0;

            float xCenter = transform.DataArea.Left + (i + 0.5f) * slotWidth;
            float yTop = transform.ToScreenY(val);
            float yBottom = transform.ToScreenY(0);

            // Bar
            var rect = new SKRect(xCenter - barWidth / 2, Math.Min(yTop, yBottom), xCenter + barWidth / 2, Math.Max(yTop, yBottom));
            group.AddChild(new RectNode
            {
                Rect = rect,
                FillColor = BarColor,
                StrokeColor = SKColors.DarkSlateBlue,
                StrokeWidth = 1f
            });

            // Cumulative point (scaled to graph height: 0 to 100%)
            float cumY = transform.DataArea.Bottom - (float)((cumPercent / 100.0) * transform.DataArea.Height);
            markerPts[i] = new SKPoint(xCenter, cumY);

            if (i == 0) cumPath.MoveTo(markerPts[i]);
            else cumPath.LineTo(markerPts[i]);
        }

        // Cumulative line
        group.AddChild(new PathNode
        {
            Path = cumPath,
            StrokeColor = LineColor,
            StrokeWidth = LineWidth,
            IsAntialias = true
        });

        // Cumulative point markers
        group.AddChild(new MarkerNode
        {
            Points = markerPts,
            Shape = MarkerShape.Diamond,
            Size = 6f,
            FillColor = SKColors.Gold,
            StrokeColor = LineColor,
            StrokeWidth = 1.5f
        });

        return group;
    }
}

/// <summary>
/// Bland-Altman agreement plot: (A+B)/2 vs (A-B) with mean bias and 95% limits of agreement.
/// </summary>
public class BlandAltmanSeries : PlotSeriesBase
{
    public SKColor PointColor { get; set; } = SKColors.SteelBlue;
    public SKColor BiasLineColor { get; set; } = SKColors.Blue;
    public SKColor LimitLineColor { get; set; } = SKColors.Red;

    public override (double MinX, double MaxX, double MinY, double MaxY) GetDataBounds()
    {
        if (XColumn is not NativeColumn<double> xCol || YColumn is not NativeColumn<double> yCol)
            return (0, 1, -1, 1);
        var xSpan = xCol.AsReadOnlySpan();
        var ySpan = yCol.AsReadOnlySpan();
        int n = Math.Min(xSpan.Length, ySpan.Length);
        if (n == 0) return (0, 1, -1, 1);

        double minMean = double.MaxValue, maxMean = double.MinValue;
        double minDiff = double.MaxValue, maxDiff = double.MinValue;
        for (int i = 0; i < n; i++)
        {
            if (xCol.Mask.IsMasked(i) || yCol.Mask.IsMasked(i)) continue;
            double a = xSpan[i], b = ySpan[i];
            if (double.IsFinite(a) && double.IsFinite(b))
            {
                double mean = (a + b) / 2.0;
                double diff = a - b;
                minMean = Math.Min(minMean, mean);
                maxMean = Math.Max(maxMean, mean);
                minDiff = Math.Min(minDiff, diff);
                maxDiff = Math.Max(maxDiff, diff);
            }
        }
        if (minMean >= maxMean) { minMean -= 1; maxMean += 1; }
        if (minDiff >= maxDiff) { minDiff -= 1; maxDiff += 1; }
        return (minMean, maxMean, minDiff, maxDiff);
    }

    [SuppressMessage("Reliability", "CA2000:Dispose objects before losing scope", Justification = "PathNode takes ownership.")]
    public override SceneNode GenerateSceneNodes(CoordinateTransform transform)
    {
        ArgumentNullException.ThrowIfNull(transform);
        if (!IsVisible || XColumn is not NativeColumn<double> xCol || YColumn is not NativeColumn<double> yCol)
        {
            return new GroupNode();
        }

        var group = new GroupNode();
        var xSpan = xCol.AsReadOnlySpan();
        var ySpan = yCol.AsReadOnlySpan();
        int n = Math.Min(xSpan.Length, ySpan.Length);
        if (n < 2) return group;

        var means = new List<double>(n);
        var diffs = new List<double>(n);

        for (int i = 0; i < n; i++)
        {
            if (xCol.Mask.IsMasked(i) || yCol.Mask.IsMasked(i)) continue;
            double a = xSpan[i], b = ySpan[i];
            if (double.IsFinite(a) && double.IsFinite(b))
            {
                means.Add((a + b) / 2.0);
                diffs.Add(a - b);
            }
        }
        if (means.Count < 2) return group;

        double meanDiff = diffs.Average();
        double sdDiff = Math.Sqrt(diffs.Sum(d => (d - meanDiff) * (d - meanDiff)) / (diffs.Count - 1));
        double upperLimit = meanDiff + 1.96 * sdDiff;
        double lowerLimit = meanDiff - 1.96 * sdDiff;

        // Points
        var pts = new SKPoint[means.Count];
        for (int i = 0; i < means.Count; i++)
        {
            pts[i] = transform.ToScreen(means[i], diffs[i]);
        }

        group.AddChild(new MarkerNode
        {
            Points = pts,
            Shape = MarkerShape.Circle,
            Size = 5f,
            FillColor = PointColor,
            StrokeColor = SKColors.Black,
            StrokeWidth = 1f
        });

        // Mean bias line
        var biasPath = new SKPath();
        biasPath.MoveTo(transform.DataArea.Left, transform.ToScreenY(meanDiff));
        biasPath.LineTo(transform.DataArea.Right, transform.ToScreenY(meanDiff));
        group.AddChild(new PathNode { Path = biasPath, StrokeColor = BiasLineColor, StrokeWidth = 2f });

        // Upper limit line
        var upperPath = new SKPath();
        upperPath.MoveTo(transform.DataArea.Left, transform.ToScreenY(upperLimit));
        upperPath.LineTo(transform.DataArea.Right, transform.ToScreenY(upperLimit));
        group.AddChild(new PathNode { Path = upperPath, StrokeColor = LimitLineColor, StrokeWidth = 1.5f, DashPattern = [6, 4] });

        // Lower limit line
        var lowerPath = new SKPath();
        lowerPath.MoveTo(transform.DataArea.Left, transform.ToScreenY(lowerLimit));
        lowerPath.LineTo(transform.DataArea.Right, transform.ToScreenY(lowerLimit));
        group.AddChild(new PathNode { Path = lowerPath, StrokeColor = LimitLineColor, StrokeWidth = 1.5f, DashPattern = [6, 4] });

        return group;
    }
}

/// <summary>
/// Kaplan-Meier step-down survival curve with censored event tick markers.
/// </summary>
public class KaplanMeierSeries : PlotSeriesBase
{
    public IColumn? CensorColumn { get; set; }
    public SKColor CurveColor { get; set; } = SKColors.Navy;
    public float CurveWidth { get; set; } = 2.5f;
    public SKColor CensorColor { get; set; } = SKColors.Crimson;

    public override (double MinX, double MaxX, double MinY, double MaxY) GetDataBounds()
    {
        if (XColumn is not NativeColumn<double> xCol || xCol.RowCount == 0)
            return (0.0, 1.0, 0.0, 1.0);
        double maxT = 0;
        foreach (var t in xCol.AsReadOnlySpan()) if (double.IsFinite(t)) maxT = Math.Max(maxT, t);
        if (maxT <= 0) maxT = 1.0;
        return (0.0, maxT, 0.0, 1.0);
    }

    [SuppressMessage("Reliability", "CA2000:Dispose objects before losing scope", Justification = "PathNode takes ownership.")]
    public override SceneNode GenerateSceneNodes(CoordinateTransform transform)
    {
        ArgumentNullException.ThrowIfNull(transform);
        var censorCol = CensorColumn as NativeColumn<double> ?? YColumn as NativeColumn<double>;
        if (!IsVisible || XColumn is not NativeColumn<double> xCol || censorCol == null)
        {
            return new GroupNode();
        }

        var group = new GroupNode();
        var times = xCol.AsReadOnlySpan();
        var events = censorCol.AsReadOnlySpan(); // 1 = event occurred, 0 = censored
        int n = Math.Min(times.Length, events.Length);
        if (n == 0) return group;

        // Pair and sort by time
        var records = new List<(double Time, int Status)>(n);
        for (int i = 0; i < n; i++)
        {
            if (xCol.Mask.IsMasked(i) || censorCol.Mask.IsMasked(i)) continue;
            double t = times[i];
            int e = events[i] > 0 ? 1 : 0;
            if (double.IsFinite(t)) records.Add((t, e));
        }
        records.Sort((a, b) => a.Time.CompareTo(b.Time));

        var stepPath = new SKPath();
        var censorCrosses = new List<SKPoint>();

        double s = 1.0; // Initial survival = 100%
        int atRisk = records.Count;

        stepPath.MoveTo(transform.ToScreen(0, 1.0));

        foreach (var rec in records)
        {
            if (rec.Status == 1) // Event
            {
                double nextS = s * (1.0 - (1.0 / atRisk));
                // Horizontal step to event time, then vertical drop to new survival probability
                stepPath.LineTo(transform.ToScreen(rec.Time, s));
                stepPath.LineTo(transform.ToScreen(rec.Time, nextS));
                s = nextS;
            }
            else // Censored
            {
                censorCrosses.Add(transform.ToScreen(rec.Time, s));
            }
            atRisk--;
        }

        group.AddChild(new PathNode
        {
            Path = stepPath,
            StrokeColor = CurveColor,
            StrokeWidth = CurveWidth,
            IsAntialias = true
        });

        // Censored markers
        if (censorCrosses.Count > 0)
        {
            group.AddChild(new MarkerNode
            {
                Points = censorCrosses.ToArray(),
                Shape = MarkerShape.Cross,
                Size = 7f,
                FillColor = CensorColor,
                StrokeColor = CensorColor,
                StrokeWidth = 1.5f
            });
        }

        return group;
    }
}
