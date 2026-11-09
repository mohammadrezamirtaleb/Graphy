using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using SkiaSharp;

namespace Pf.Render;

public enum MarkerShape
{
    Circle,
    Square,
    Triangle,
    Diamond,
    Cross,
    Plus,
    Star
}

public sealed class MarkerStamp
{
    public int Size { get; }
    public int HalfSize { get; }
    internal (int dx, int dy)[] Deltas { get; }

    public MarkerStamp(int size, MarkerShape shape)
    {
        Size = Math.Max(1, size);
        if (Size % 2 == 0) Size++; // Ensure odd size so center is exact
        HalfSize = Size / 2;
        Deltas = GenerateDeltas(shape);
    }

    private (int dx, int dy)[] GenerateDeltas(MarkerShape shape)
    {
        float r = HalfSize;
        float rSq = r * r;
        var list = new List<(int dx, int dy)>();

        for (int dy = -HalfSize; dy <= HalfSize; dy++)
        {
            for (int dx = -HalfSize; dx <= HalfSize; dx++)
            {
                bool inside = shape switch
                {
                    MarkerShape.Circle => (dx * dx + dy * dy) <= (r + 0.35f) * (r + 0.35f),
                    MarkerShape.Square => Math.Abs(dx) <= r && Math.Abs(dy) <= r,
                    MarkerShape.Diamond => (Math.Abs(dx) + Math.Abs(dy)) <= (r + 0.45f),
                    MarkerShape.Triangle => dy >= -r && (Math.Abs(dx) <= (dy + r) * 0.85f),
                    MarkerShape.Cross => Math.Abs(Math.Abs(dx) - Math.Abs(dy)) <= 1.2f,
                    MarkerShape.Plus => Math.Abs(dx) <= 1f || Math.Abs(dy) <= 1f,
                    MarkerShape.Star => (dx * dx + dy * dy <= (r * 0.45f) * (r * 0.45f)) ||
                                        (Math.Abs(dx) <= 1f && Math.Abs(dy) <= r) ||
                                        (Math.Abs(dy) <= 1f && Math.Abs(dx) <= r) ||
                                        (Math.Abs(Math.Abs(dx) - Math.Abs(dy)) <= 1.2f && (dx * dx + dy * dy <= rSq)),
                    _ => (dx * dx + dy * dy) <= rSq
                };

                if (inside)
                {
                    list.Add((dx, dy));
                }
            }
        }

        return [.. list];
    }
}

public static class MarkerAtlas
{
    private static readonly ConcurrentDictionary<(MarkerShape, int), MarkerStamp> StampCache = new();

    public static MarkerStamp GetStamp(MarkerShape shape, int size)
    {
        int clampedSize = Math.Clamp(size, 1, 65);
        if (clampedSize % 2 == 0) clampedSize++;
        return StampCache.GetOrAdd((shape, clampedSize), key => new MarkerStamp(key.Item2, key.Item1));
    }

    /// <summary>
    /// Renders a large batch of scatter points into a target SKBitmap buffer using pre-rendered marker stamps.
    /// Accepts 32-bit BGRA or RGBA bitmaps.
    /// </summary>
    public static unsafe void RenderScatterToBitmap(
        SKBitmap targetBitmap,
        ReadOnlySpan<SKPoint> points,
        MarkerShape shape,
        float size,
        SKColor color)
    {
        ArgumentNullException.ThrowIfNull(targetBitmap);
        if (points.IsEmpty) return;
        if (targetBitmap.ColorType is not (SKColorType.Bgra8888 or SKColorType.Rgba8888))
            throw new ArgumentException("Scatter rendering requires a 32-bit BGRA or RGBA bitmap.", nameof(targetBitmap));

        int stampSize = (int)MathF.Round(size);
        var stamp = GetStamp(shape, stampSize);
        var deltas = stamp.Deltas;
        int deltaCount = deltas.Length;
        int half = stamp.HalfSize;

        int bmpWidth = targetBitmap.Width;
        int bmpHeight = targetBitmap.Height;
        int stride = targetBitmap.RowBytes / sizeof(uint);
        uint interiorWidth = (uint)Math.Max(0, bmpWidth - stamp.Size + 1);
        uint interiorHeight = (uint)Math.Max(0, bmpHeight - stamp.Size + 1);

        int alpha = targetBitmap.AlphaType == SKAlphaType.Opaque ? 255 : color.Alpha;
        int red = color.Red, green = color.Green, blue = color.Blue;
        if (targetBitmap.AlphaType == SKAlphaType.Premul && alpha != 255)
        {
            red = (red * alpha + 127) / 255;
            green = (green * alpha + 127) / 255;
            blue = (blue * alpha + 127) / 255;
        }
        if (targetBitmap.ColorType == SKColorType.Rgba8888) (red, blue) = (blue, red);
        uint pixelVal = (uint)((alpha << 24) | (red << 16) | (green << 8) | blue);
        uint* pBuffer = (uint*)targetBitmap.GetPixels().ToPointer();

        if (pBuffer == null) return;

        // Precompute 1D row-based offsets for inner bounds
        int[] strideOffsets = new int[deltaCount];
        for (int k = 0; k < deltaCount; k++)
        {
            strideOffsets[k] = deltas[k].dy * stride + deltas[k].dx;
        }

        fixed (SKPoint* pPoints = points)
        fixed (int* pOffsets = strideOffsets)
        fixed ((int dx, int dy)* pDeltas = deltas)
        {
            int totalPoints = points.Length;
            if (totalPoints > 20_000)
            {
                nint pPointsInt = (nint)pPoints;
                nint pOffsetsInt = (nint)pOffsets;
                nint pDeltasInt = (nint)pDeltas;
                nint pBufferInt = (nint)pBuffer;

                int degreeOfParallelism = Environment.ProcessorCount;
                int chunkSize = (totalPoints + degreeOfParallelism - 1) / degreeOfParallelism;

                Parallel.For(0, degreeOfParallelism, part =>
                {
                    SKPoint* threadPoints = (SKPoint*)pPointsInt;
                    int* threadOffsets = (int*)pOffsetsInt;
                    (int dx, int dy)* threadDeltas = ((int dx, int dy)*)pDeltasInt;
                    uint* threadBuffer = (uint*)pBufferInt;

                    int start = part * chunkSize;
                    int end = Math.Min(start + chunkSize, totalPoints);

                    for (int i = start; i < end; i++)
                    {
                        int cx = (int)threadPoints[i].X;
                        int cy = (int)threadPoints[i].Y;

                        // Fast path: fully within bitmap margins
                        if ((uint)(cx - half) < interiorWidth &&
                            (uint)(cy - half) < interiorHeight)
                        {
                            int baseIdx = cy * stride + cx;
                            for (int k = 0; k < deltaCount; k++)
                            {
                                threadBuffer[baseIdx + threadOffsets[k]] = pixelVal;
                            }
                        }
                        else
                        {
                            // Boundary clipping
                            for (int k = 0; k < deltaCount; k++)
                            {
                                int px = cx + threadDeltas[k].dx;
                                int py = cy + threadDeltas[k].dy;
                                if ((uint)px < (uint)bmpWidth && (uint)py < (uint)bmpHeight)
                                {
                                    threadBuffer[py * stride + px] = pixelVal;
                                }
                            }
                        }
                    }
                });
            }
            else
            {
                for (int i = 0; i < totalPoints; i++)
                {
                    int cx = (int)pPoints[i].X;
                    int cy = (int)pPoints[i].Y;

                    if ((uint)(cx - half) < interiorWidth &&
                        (uint)(cy - half) < interiorHeight)
                    {
                        int baseIdx = cy * stride + cx;
                        for (int k = 0; k < deltaCount; k++)
                        {
                            pBuffer[baseIdx + pOffsets[k]] = pixelVal;
                        }
                    }
                    else
                    {
                        for (int k = 0; k < deltaCount; k++)
                        {
                            int px = cx + pDeltas[k].dx;
                            int py = cy + pDeltas[k].dy;
                            if ((uint)px < (uint)bmpWidth && (uint)py < (uint)bmpHeight)
                            {
                                pBuffer[py * stride + px] = pixelVal;
                            }
                        }
                    }
                }
            }
        }
    }
}
