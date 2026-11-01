using System;
using System.Collections.Generic;

namespace Pf.Render;

public readonly record struct DataPoint(double X, double Y);

/// <summary>
/// High-performance Min-Max-First-Last (M4) viewport-aware decimation algorithm.
/// Preserves exact extrema and pixel envelopes for millions of data points at 60+ FPS.
/// </summary>
public static class M4Decimator
{
    public static DataPoint[] Decimate(
        ReadOnlySpan<double> x,
        ReadOnlySpan<double> y,
        double xMin,
        double xMax,
        int pixelWidth)
    {
        if (x.Length != y.Length)
        {
            throw new ArgumentException("X and Y arrays must have identical length.");
        }

        if (x.IsEmpty || pixelWidth <= 0 || xMin >= xMax)
        {
            return [];
        }

        // Binary search or linear scan for start and end indices in visible window
        int startIdx = 0;
        int endIdx = x.Length - 1;

        // Assuming sorted X (standard for time-series / spectra / scans)
        if (x[0] <= x[^1])
        {
            while (startIdx < x.Length && x[startIdx] < xMin) startIdx++;
            if (startIdx > 0) startIdx--; // include one point before window

            while (endIdx >= 0 && x[endIdx] > xMax) endIdx--;
            if (endIdx < x.Length - 1) endIdx++; // include one point after window

            if (startIdx > endIdx) return [];
        }

        int visibleCount = endIdx - startIdx + 1;
        // If data density is low, no decimation needed
        if (visibleCount <= pixelWidth * 4)
        {
            var result = new DataPoint[visibleCount];
            for (int i = 0; i < visibleCount; i++)
            {
                result[i] = new DataPoint(x[startIdx + i], y[startIdx + i]);
            }
            return result;
        }

        double span = xMax - xMin;
        double binWidth = span / pixelWidth;
        var decimated = new List<DataPoint>(pixelWidth * 4);

        int currentBin = -1;
        double firstX = 0, firstY = 0;
        double lastX = 0, lastY = 0;
        double minY = double.MaxValue, minX = 0;
        double maxY = double.MinValue, maxX = 0;
        bool hasData = false;

        for (int i = startIdx; i <= endIdx; i++)
        {
            double xi = x[i];
            double yi = y[i];

            int bin = (int)((xi - xMin) / binWidth);
            if (bin < 0) bin = 0;
            if (bin >= pixelWidth) bin = pixelWidth - 1;

            if (bin != currentBin)
            {
                // Emit previous bin's points (in chronological order)
                if (hasData)
                {
                    EmitBin(decimated, firstX, firstY, minX, minY, maxX, maxY, lastX, lastY);
                }

                currentBin = bin;
                firstX = xi; firstY = yi;
                lastX = xi; lastY = yi;
                minX = xi; minY = yi;
                maxX = xi; maxY = yi;
                hasData = true;
            }
            else
            {
                lastX = xi;
                lastY = yi;
                if (yi < minY) { minY = yi; minX = xi; }
                if (yi > maxY) { maxY = yi; maxX = xi; }
            }
        }

        if (hasData)
        {
            EmitBin(decimated, firstX, firstY, minX, minY, maxX, maxY, lastX, lastY);
        }

        return decimated.ToArray();
    }

    private static void EmitBin(
        List<DataPoint> target,
        double firstX, double firstY,
        double minX, double minY,
        double maxX, double maxY,
        double lastX, double lastY)
    {
        target.Add(new DataPoint(firstX, firstY));

        // Order min and max chronologically to prevent line backtracking
        if (minX < maxX)
        {
            if (minX != firstX && minX != lastX) target.Add(new DataPoint(minX, minY));
            if (maxX != firstX && maxX != lastX) target.Add(new DataPoint(maxX, maxY));
        }
        else
        {
            if (maxX != firstX && maxX != lastX) target.Add(new DataPoint(maxX, maxY));
            if (minX != firstX && minX != lastX) target.Add(new DataPoint(minX, minY));
        }

        if (lastX != firstX)
        {
            target.Add(new DataPoint(lastX, lastY));
        }
    }
}
