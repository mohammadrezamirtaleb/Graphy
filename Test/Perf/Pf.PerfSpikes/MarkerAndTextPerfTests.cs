using System;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using Pf.Render;
using SkiaSharp;
using Xunit;
using Xunit.Abstractions;

namespace Pf.PerfSpikes;

public class MarkerAndTextPerfTests(ITestOutputHelper output)
{
    [Theory]
    [InlineData(1)]
    [InlineData(20_001)]
    public void MarkerAtlas_ClipsOversizedStampOnPaddedBitmap(int pointCount)
    {
        var points = new SKPoint[pointCount];
        using var bitmap = new SKBitmap(new SKImageInfo(2, 2, SKColorType.Bgra8888, SKAlphaType.Premul), 16);
        MarkerAtlas.RenderScatterToBitmap(bitmap, points, MarkerShape.Square, 5, SKColors.SteelBlue);
        Assert.Equal(SKColors.SteelBlue, bitmap.GetPixel(0, 0));
        Assert.Equal(SKColors.SteelBlue, bitmap.GetPixel(1, 1));
    }

    [Theory]
    [InlineData(MarkerShape.Circle)]
    [InlineData(MarkerShape.Square)]
    [InlineData(MarkerShape.Triangle)]
    [InlineData(MarkerShape.Diamond)]
    [InlineData(MarkerShape.Cross)]
    [InlineData(MarkerShape.Star)]
    public void Benchmark_MarkerAtlas_OneMillionPoints_MeetsPerformanceBudget(MarkerShape shape)
    {
        const int count = 1_000_000;
        var points = new SKPoint[count];
        var rand = new Random(42);
        for (int i = 0; i < count; i++)
        {
            points[i] = new SKPoint((float)rand.NextDouble() * 1000f, (float)rand.NextDouble() * 1000f);
        }

        using var bitmap = new SKBitmap(1000, 1000, SKColorType.Bgra8888, SKAlphaType.Premul);

        // Warm up the parallel path that the timed run uses.
        MarkerAtlas.RenderScatterToBitmap(bitmap, points, shape, 5f, SKColors.SteelBlue);

        // Timed run
        var sw = Stopwatch.StartNew();
        MarkerAtlas.RenderScatterToBitmap(bitmap, points, shape, 5f, SKColors.SteelBlue);
        sw.Stop();

#if DEBUG
        const long maxBudgetMs = 120;
#else
        const long maxBudgetMs = 16;
#endif
        Assert.True(sw.ElapsedMilliseconds <= maxBudgetMs, $"{shape} render took {sw.ElapsedMilliseconds} ms, exceeding {maxBudgetMs} ms budget");
    }

    [Fact]
    [SuppressMessage("Reliability", "CA2000:Dispose objects before losing scope", Justification = "Test benchmark scene cleanup")]
    public void Benchmark_SceneGraph_TenThousandTextLabels_UnderFifteenMilliseconds()
    {
        const int count = 10_000;
        var scene = new Scene { Width = 1000, Height = 1000 };

        for (int i = 0; i < count; i++)
        {
            var textNode = new TextNode
            {
                Text = $"Label {i}",
                Position = new SKPoint(i % 100 * 10f, i / 100 * 10f),
                TextSize = 10f
            };
            scene.Root.AddChild(textNode);
        }

        using var bitmap = new SKBitmap(1000, 1000, SKColorType.Rgba8888, SKAlphaType.Premul);
        using var canvas = new SKCanvas(bitmap);

        // Warmup (pre-cache layouts)
        scene.Render(canvas);

#if DEBUG
        const long maxBudgetMs = 120;
#else
        const long maxBudgetMs = 15;
#endif
        double slowestMs = 0;
        var sw = new Stopwatch();
        for (int frame = 0; frame < 5; frame++)
        {
            long before = GC.GetAllocatedBytesForCurrentThread();
            sw.Restart();
            scene.Render(canvas);
            canvas.Flush();
            sw.Stop();
            long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
            slowestMs = Math.Max(slowestMs, sw.Elapsed.TotalMilliseconds);
            output.WriteLine($"Frame {frame + 1}: {sw.Elapsed.TotalMilliseconds:F3} ms; {allocated} managed bytes");
            Assert.True(allocated < 256, $"Warm text rendering allocated {allocated} bytes.");
        }
        Assert.True(slowestMs <= maxBudgetMs, $"Slowest of five frames: {slowestMs:F3} ms, exceeding {maxBudgetMs} ms budget");
    }
}
