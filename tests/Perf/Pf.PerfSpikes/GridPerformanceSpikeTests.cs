using System;
using System.Diagnostics;
using Pf.Data;
using Xunit;

namespace Pf.PerfSpikes;

public class GridPerformanceSpikeTests
{
    [Fact]
    public void VirtualizedGrid_FiveMillionByTwentyDoubles_MemoryUnderOnePointFiveGB_AndScrollsOverSixtyFps()
    {
        const int rowCount = 5_000_000;
        const int colCount = 20;

        // Force GC before starting measurement
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();

        long memoryBefore = GC.GetTotalMemory(true);

        // Allocate 20 columns of 5M doubles
        var columns = new NativeColumn<double>[colCount];
        for (int c = 0; c < colCount; c++)
        {
            var data = new double[rowCount];
            // Assign some sample values
            data[0] = c;
            data[^1] = c + 1;
            columns[c] = new NativeColumn<double>($"Col_{c}", data);
        }

        long memoryAfter = GC.GetTotalMemory(false);
        long allocatedBytes = memoryAfter - memoryBefore;
        double allocatedGigabytes = allocatedBytes / (1024.0 * 1024.0 * 1024.0);

        // Raw 100M doubles = 800 MB. Budget is < 1.5 GB.
        Assert.True(allocatedGigabytes < 1.5, $"Memory allocated was {allocatedGigabytes:F2} GB, exceeding 1.5 GB budget.");

        // Simulate scrolling 500 frames across the 5M rows
        var viewport = new VirtualGridViewport
        {
            RowHeight = 24.0,
            ColumnWidth = 80.0
        };

        const double viewportWidth = 1920.0;
        const double viewportHeight = 1080.0;
        const int frames = 500;

        int gen2Before = GC.CollectionCount(2);
        var sw = Stopwatch.StartNew();

        int cellVisitCount = 0;
        for (int f = 0; f < frames; f++)
        {
            // Scroll down 100 rows each frame
            double scrollY = f * 100 * viewport.RowHeight;
            viewport.QueryViewportCells(0, scrollY, viewportWidth, viewportHeight, rowCount, colCount, (r, c) =>
            {
                // Access cell data directly from typed column buffer
                double val = columns[c][r];
                cellVisitCount++;
            });
        }

        sw.Stop();
        int gen2After = GC.CollectionCount(2);

        double totalMs = sw.Elapsed.TotalMilliseconds;
        double msPerFrame = totalMs / frames;
        double fps = 1000.0 / msPerFrame;

        // Assert sustained scroll >= 60 FPS (i.e. < 16.6 ms per frame)
        Assert.True(fps >= 60.0, $"Scroll performance was {fps:F1} FPS ({msPerFrame:F3} ms/frame), below 60 FPS.");
        
        // Assert no Gen-2 garbage collections occurred during active scrolling
        Assert.Equal(0, gen2After - gen2Before);
    }
}
