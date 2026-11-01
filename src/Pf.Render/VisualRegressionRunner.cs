using System;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using SkiaSharp;

namespace Pf.Render;

public record VisualComparisonResult(
    bool IsMatch,
    double RootMeanSquareError,
    int DifferingPixelCount,
    double MaxPixelDelta);

/// <summary>
/// Visual regression comparator comparing rendered scene bitmaps against baseline golden images.
/// </summary>
public static class VisualRegressionRunner
{
    /// <summary>
    /// Compares two Skia bitmaps pixel-by-pixel and calculates Root Mean Square Error (RMSE).
    /// </summary>
    [SuppressMessage("Reliability", "CA2000:Dispose objects before losing scope", Justification = "Mask bitmap ownership transferred if requested.")]
    public static VisualComparisonResult CompareBitmaps(SKBitmap actual, SKBitmap expected, double toleranceRmse = 2.0)
    {
        ArgumentNullException.ThrowIfNull(actual);
        ArgumentNullException.ThrowIfNull(expected);

        if (actual.Width != expected.Width || actual.Height != expected.Height)
        {
            return new VisualComparisonResult(
                IsMatch: false,
                RootMeanSquareError: double.MaxValue,
                DifferingPixelCount: Math.Max(actual.Width * actual.Height, expected.Width * expected.Height),
                MaxPixelDelta: 255.0);
        }

        int width = actual.Width;
        int height = actual.Height;
        long totalPixels = (long)width * height;
        double sumSqError = 0;
        int diffCount = 0;
        double maxDelta = 0;

        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                var c1 = actual.GetPixel(x, y);
                var c2 = expected.GetPixel(x, y);

                double dr = c1.Red - c2.Red;
                double dg = c1.Green - c2.Green;
                double db = c1.Blue - c2.Blue;
                double da = c1.Alpha - c2.Alpha;

                double pixelSq = (dr * dr + dg * dg + db * db + da * da) / 4.0;
                sumSqError += pixelSq;

                double delta = Math.Sqrt(pixelSq);
                maxDelta = Math.Max(maxDelta, delta);

                if (delta > 1.0)
                {
                    diffCount++;
                }
            }
        }

        double rmse = Math.Sqrt(sumSqError / totalPixels);
        bool isMatch = rmse <= toleranceRmse;

        return new VisualComparisonResult(isMatch, rmse, diffCount, maxDelta);
    }
}
