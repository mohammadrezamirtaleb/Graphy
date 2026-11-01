using System;
using SkiaSharp;

namespace Pf.Plot;

public class CoordinateTransform
{
    public SKRect DataArea { get; set; }
    public IScale XScale { get; set; }
    public IScale YScale { get; set; }

    public CoordinateTransform(SKRect dataArea, IScale xScale, IScale yScale)
    {
        DataArea = dataArea;
        XScale = xScale ?? throw new ArgumentNullException(nameof(xScale));
        YScale = yScale ?? throw new ArgumentNullException(nameof(yScale));
    }

    public float ToScreenX(double dataX)
    {
        double normX = XScale.Transform(dataX);
        return DataArea.Left + (float)(normX * DataArea.Width);
    }

    public float ToScreenY(double dataY)
    {
        double normY = YScale.Transform(dataY);
        // Cartesian coordinates: Y increases upwards, screen Y increases downwards
        return DataArea.Bottom - (float)(normY * DataArea.Height);
    }

    public SKPoint ToScreen(double dataX, double dataY)
    {
        return new SKPoint(ToScreenX(dataX), ToScreenY(dataY));
    }

    public double ToDataX(float screenX)
    {
        if (DataArea.Width <= 0f) return XScale.Min;
        double normX = (screenX - DataArea.Left) / DataArea.Width;
        return XScale.InverseTransform(normX);
    }

    public double ToDataY(float screenY)
    {
        if (DataArea.Height <= 0f) return YScale.Min;
        double normY = (DataArea.Bottom - screenY) / DataArea.Height;
        return YScale.InverseTransform(normY);
    }

    public (double DataX, double DataY) ToData(SKPoint screenPoint)
    {
        return (ToDataX(screenPoint.X), ToDataY(screenPoint.Y));
    }
}
