using System;
using System.Diagnostics.CodeAnalysis;
using Pf.Data;
using Pf.Render;
using SkiaSharp;

namespace Pf.Plot;

public enum FillMode
{
    None,
    ToZeroBaseline,
    ToCustomBaseline,
    BetweenSeries
}

public class AreaFillConfig
{
    public FillMode Mode { get; set; } = FillMode.None;
    public double BaselineValue { get; set; }
    public IPlotSeries? BetweenWithSeries { get; set; }
    public SKColor FillColor { get; set; } = new SKColor(70, 130, 180, 80); // translucent SteelBlue

    [SuppressMessage("Reliability", "CA2000:Dispose objects before losing scope", Justification = "PathNode takes ownership.")]
    public SceneNode GenerateFillNodes(CoordinateTransform transform, IColumn? xCol, IColumn? yCol)
    {
        ArgumentNullException.ThrowIfNull(transform);
        if (Mode == FillMode.None || yCol == null || yCol.RowCount < 2)
        {
            return new GroupNode();
        }

        int count = yCol.RowCount;
        var path = new SKPath();

        if (Mode is FillMode.ToZeroBaseline or FillMode.ToCustomBaseline)
        {
            double baseline = Mode == FillMode.ToZeroBaseline ? 0.0 : BaselineValue;

            double firstX = (xCol is NativeColumn<double> xc0 && xc0.RowCount > 0) ? xc0[0] : 0.0;
            double lastX = (xCol is NativeColumn<double> xcL && xcL.RowCount >= count) ? xcL[count - 1] : count - 1;

            SKPoint firstScreenPt = transform.ToScreen(firstX, (yCol is NativeColumn<double> yc0 && yc0.RowCount > 0) ? yc0[0] : 0.0);
            path.MoveTo(transform.ToScreen(firstX, baseline));
            path.LineTo(firstScreenPt);

            for (int i = 0; i < count; i++)
            {
                if (yCol.Mask.IsMasked(i)) continue;

                double x = (xCol is NativeColumn<double> xc && i < xc.RowCount) ? xc[i] : i;
                double y = (yCol is NativeColumn<double> yc && i < yc.RowCount) ? yc[i] : 0.0;

                path.LineTo(transform.ToScreen(x, y));
            }

            path.LineTo(transform.ToScreen(lastX, baseline));
            path.Close();
        }
        else if (Mode == FillMode.BetweenSeries && BetweenWithSeries?.YColumn != null)
        {
            var otherYCol = BetweenWithSeries.YColumn;
            var otherXCol = BetweenWithSeries.XColumn ?? xCol;
            int otherCount = otherYCol.RowCount;
            int ptCount = Math.Min(count, otherCount);

            if (ptCount < 2) return new GroupNode();

            // Forward along master series
            bool first = true;
            for (int i = 0; i < ptCount; i++)
            {
                if (yCol.Mask.IsMasked(i) || otherYCol.Mask.IsMasked(i)) continue;

                double x = (xCol is NativeColumn<double> xc && i < xc.RowCount) ? xc[i] : i;
                double y = (yCol is NativeColumn<double> yc && i < yc.RowCount) ? yc[i] : 0.0;
                var pt = transform.ToScreen(x, y);

                if (first)
                {
                    path.MoveTo(pt);
                    first = false;
                }
                else
                {
                    path.LineTo(pt);
                }
            }

            // Backward along secondary series
            for (int i = ptCount - 1; i >= 0; i--)
            {
                if (yCol.Mask.IsMasked(i) || otherYCol.Mask.IsMasked(i)) continue;

                double x = (otherXCol is NativeColumn<double> oxc && i < oxc.RowCount) ? oxc[i] : i;
                double y = (otherYCol is NativeColumn<double> oyc && i < oyc.RowCount) ? oyc[i] : 0.0;

                path.LineTo(transform.ToScreen(x, y));
            }

            path.Close();
        }

        return new PathNode
        {
            Path = path,
            FillColor = FillColor,
            StrokeWidth = 0f,
            IsAntialias = true
        };
    }
}
