using System;
using System.Diagnostics.CodeAnalysis;
using Pf.Data;
using Pf.Render;
using SkiaSharp;

namespace Pf.Plot;

public enum ErrorBarDirection
{
    None,
    Y,
    X,
    Both
}

public enum ErrorBarType
{
    Column,
    Percentage,
    FixedValue,
    StandardDeviation,
    StandardError
}

public class ErrorBarConfig
{
    public ErrorBarDirection Direction { get; set; } = ErrorBarDirection.None;
    public ErrorBarType Type { get; set; } = ErrorBarType.Column;

    public IColumn? UpperYErrorColumn { get; set; }
    public IColumn? LowerYErrorColumn { get; set; }
    public IColumn? UpperXErrorColumn { get; set; }
    public IColumn? LowerXErrorColumn { get; set; }

    public double Value { get; set; } = 5.0; // Percentage or Fixed value
    public bool IsSymmetric { get; set; } = true;

    public SKColor Color { get; set; } = SKColors.Black;
    public float StrokeWidth { get; set; } = 1.2f;
    public float CapSize { get; set; } = 6f; // width of cap in screen pixels
    public bool ShowCaps { get; set; } = true;

    public (double MinX, double MaxX, double MinY, double MaxY) ExpandBounds(
        IColumn? xCol, IColumn? yCol,
        double minX, double maxX, double minY, double maxY)
    {
        if (Direction == ErrorBarDirection.None || yCol == null)
        {
            return (minX, maxX, minY, maxY);
        }

        int count = yCol.RowCount;
        for (int i = 0; i < count; i++)
        {
            if (yCol.Mask.IsMasked(i)) continue;

            double x = (xCol is NativeColumn<double> xc && i < xc.RowCount) ? xc[i] : i;
            double y = (yCol is NativeColumn<double> yc) ? yc[i] : 0.0;

            if (Direction is ErrorBarDirection.Y or ErrorBarDirection.Both)
            {
                var (posErr, negErr) = GetYErrors(i, y);
                if (!double.IsNaN(posErr) && !double.IsInfinity(posErr))
                {
                    maxY = Math.Max(maxY, y + posErr);
                }
                if (!double.IsNaN(negErr) && !double.IsInfinity(negErr))
                {
                    minY = Math.Min(minY, y - negErr);
                }
            }

            if (Direction is ErrorBarDirection.X or ErrorBarDirection.Both)
            {
                var (posErr, negErr) = GetXErrors(i, x);
                if (!double.IsNaN(posErr) && !double.IsInfinity(posErr))
                {
                    maxX = Math.Max(maxX, x + posErr);
                }
                if (!double.IsNaN(negErr) && !double.IsInfinity(negErr))
                {
                    minX = Math.Min(minX, x - negErr);
                }
            }
        }

        return (minX, maxX, minY, maxY);
    }

    public (double PosError, double NegError) GetYErrors(int index, double yValue)
    {
        switch (Type)
        {
            case ErrorBarType.Percentage:
                double errPct = Math.Abs(yValue * (Value / 100.0));
                return (errPct, errPct);

            case ErrorBarType.FixedValue:
                return (Math.Abs(Value), Math.Abs(Value));

            case ErrorBarType.Column:
            default:
                double upper = 0.0;
                if (UpperYErrorColumn is NativeColumn<double> uc && index < uc.RowCount)
                {
                    upper = Math.Abs(uc[index]);
                }

                if (IsSymmetric)
                {
                    return (upper, upper);
                }

                double lower = 0.0;
                if (LowerYErrorColumn is NativeColumn<double> lc && index < lc.RowCount)
                {
                    lower = Math.Abs(lc[index]);
                }
                else
                {
                    lower = upper;
                }

                return (upper, lower);
        }
    }

    public (double PosError, double NegError) GetXErrors(int index, double xValue)
    {
        switch (Type)
        {
            case ErrorBarType.Percentage:
                double errPct = Math.Abs(xValue * (Value / 100.0));
                return (errPct, errPct);

            case ErrorBarType.FixedValue:
                return (Math.Abs(Value), Math.Abs(Value));

            case ErrorBarType.Column:
            default:
                double upper = 0.0;
                if (UpperXErrorColumn is NativeColumn<double> uc && index < uc.RowCount)
                {
                    upper = Math.Abs(uc[index]);
                }

                if (IsSymmetric)
                {
                    return (upper, upper);
                }

                double lower = 0.0;
                if (LowerXErrorColumn is NativeColumn<double> lc && index < lc.RowCount)
                {
                    lower = Math.Abs(lc[index]);
                }
                else
                {
                    lower = upper;
                }

                return (upper, lower);
        }
    }

    [SuppressMessage("Reliability", "CA2000:Dispose objects before losing scope", Justification = "PathNode takes ownership.")]
    public SceneNode GenerateSceneNodes(CoordinateTransform transform, IColumn? xCol, IColumn? yCol)
    {
        ArgumentNullException.ThrowIfNull(transform);
        if (Direction == ErrorBarDirection.None || yCol == null || yCol.RowCount == 0)
        {
            return new GroupNode();
        }

        int count = yCol.RowCount;
        var path = new SKPath();
        float halfCap = CapSize / 2f;

        for (int i = 0; i < count; i++)
        {
            if (yCol.Mask.IsMasked(i)) continue;

            double x = (xCol is NativeColumn<double> xc && i < xc.RowCount) ? xc[i] : i;
            double y = (yCol is NativeColumn<double> yc) ? yc[i] : 0.0;

            if (Direction is ErrorBarDirection.Y or ErrorBarDirection.Both)
            {
                var (posErr, negErr) = GetYErrors(i, y);

                SKPoint center = transform.ToScreen(x, y);
                SKPoint top = transform.ToScreen(x, y + posErr);
                SKPoint bottom = transform.ToScreen(x, y - negErr);

                // Vertical stem
                path.MoveTo(top);
                path.LineTo(bottom);

                if (ShowCaps && CapSize > 0)
                {
                    // Top horizontal cap
                    path.MoveTo(top.X - halfCap, top.Y);
                    path.LineTo(top.X + halfCap, top.Y);

                    // Bottom horizontal cap
                    path.MoveTo(bottom.X - halfCap, bottom.Y);
                    path.LineTo(bottom.X + halfCap, bottom.Y);
                }
            }

            if (Direction is ErrorBarDirection.X or ErrorBarDirection.Both)
            {
                var (posErr, negErr) = GetXErrors(i, x);

                SKPoint center = transform.ToScreen(x, y);
                SKPoint right = transform.ToScreen(x + posErr, y);
                SKPoint left = transform.ToScreen(x - negErr, y);

                // Horizontal stem
                path.MoveTo(left);
                path.LineTo(right);

                if (ShowCaps && CapSize > 0)
                {
                    // Left vertical cap
                    path.MoveTo(left.X, left.Y - halfCap);
                    path.LineTo(left.X, left.Y + halfCap);

                    // Right vertical cap
                    path.MoveTo(right.X, right.Y - halfCap);
                    path.LineTo(right.X, right.Y + halfCap);
                }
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
}
