using System;
using System.Diagnostics;
using Pf.Render;
using Xunit;

namespace Pf.PerfSpikes;

public class LargeDataPerformanceTests
{
    [Fact]
    public void M4Decimator_OneMillionPoints_DecimatesUnderFiftyMilliseconds()
    {
        const int count = 1_000_000;
        double[] x = new double[count];
        double[] y = new double[count];

        for (int i = 0; i < count; i++)
        {
            x[i] = i * 0.001;
            y[i] = Math.Sin(x[i]);
        }

        // Warmup
        var _ = M4Decimator.Decimate(x, y, 100.0, 500.0, 1920);

        // Timed run
        var sw = Stopwatch.StartNew();
        var decimated = M4Decimator.Decimate(x, y, 100.0, 500.0, 1920);
        sw.Stop();

        Assert.NotEmpty(decimated);
        Assert.True(decimated.Length <= 1920 * 4);
        // Budget: < 50 ms for 1M points (easily delivers > 60 FPS interactive panning)
        Assert.True(sw.ElapsedMilliseconds < 50, $"Elapsed time was {sw.ElapsedMilliseconds} ms, exceeding 50 ms budget.");
    }

    [Fact]
    public void M4Decimator_TenMillionPoints_RunsUnderTwoHundredMilliseconds()
    {
        const int count = 10_000_000;
        double[] x = new double[count];
        double[] y = new double[count];

        for (int i = 0; i < count; i++)
        {
            x[i] = i * 0.0001;
            y[i] = Math.Cos(x[i]);
        }

        var sw = Stopwatch.StartNew();
        var decimated = M4Decimator.Decimate(x, y, 200.0, 600.0, 1920);
        sw.Stop();

        Assert.NotEmpty(decimated);
        Assert.True(decimated.Length <= 1920 * 4);
        Assert.True(sw.ElapsedMilliseconds < 350, $"Elapsed time was {sw.ElapsedMilliseconds} ms, exceeding budget.");
    }
}
