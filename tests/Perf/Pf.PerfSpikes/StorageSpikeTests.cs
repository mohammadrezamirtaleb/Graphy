using System;
using System.Diagnostics;
using System.IO;
using Pf.Data;
using Xunit;

namespace Pf.PerfSpikes;

public class StorageSpikeTests
{
    [Fact]
    public void MirrorColumn_ZeroAllocation_AndInstantPropagation()
    {
        const int count = 1_000_000;
        var sourceBuffer = new double[count];
        sourceBuffer[42] = 3.14159;

        var sourceCol = new NativeColumn<double>("Source", sourceBuffer);

        long memBefore = GC.GetAllocatedBytesForCurrentThread();

        // Create 10 mirror columns pointing to the same source
        var mirrors = new MirrorColumn<double>[10];
        for (int i = 0; i < 10; i++)
        {
            mirrors[i] = new MirrorColumn<double>($"Mirror_{i}", sourceCol);
        }

        long memAfter = GC.GetAllocatedBytesForCurrentThread();
        long allocatedBytes = memAfter - memBefore;

        // Allocating 10 views should take negligible memory (< 10 KB), NOT 10 x 8 MB = 80 MB!
        Assert.True(allocatedBytes < 100 * 1024, $"Mirror column creation allocated {allocatedBytes} bytes, expected < 100KB.");

        // Verify instant propagation without copy
        sourceCol[42] = 2.71828;
        for (int i = 0; i < 10; i++)
        {
            Assert.Equal(2.71828, mirrors[i][42]);
        }
    }

    [Fact]
    public void MemoryMappedColumn_OneGigabyteFile_OpensLazilyUnderFiveSeconds()
    {
        string tempFile = Path.Combine(Path.GetTempPath(), $"pf_test_1gb_{Guid.NewGuid():N}.bin");
        const long oneGb = 1024L * 1024L * 1024L;
        const int rowCount = (int)(oneGb / sizeof(double));

        try
        {
            // Rapidly create a 1 GB sparse file on disk
            using (var fs = new FileStream(tempFile, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                fs.SetLength(oneGb);
                // Write marker at start and end
                fs.Seek(0, SeekOrigin.Begin);
                fs.Write(BitConverter.GetBytes(123.456));
                fs.Seek(oneGb - sizeof(double), SeekOrigin.Begin);
                fs.Write(BitConverter.GetBytes(789.012));
                fs.Flush();
            }

            var sw = Stopwatch.StartNew();
            using (var mmCol = new MemoryMappedColumn<double>("BigCol", tempFile, rowCount))
            {
                sw.Stop();

                // Open must take < 5 seconds (typically < 10 ms due to lazy paging)
                Assert.True(sw.ElapsedMilliseconds < 5000, $"1 GB file open took {sw.ElapsedMilliseconds} ms, exceeding 5s budget.");

                // Verify lazy read of markers
                Assert.Equal(123.456, mmCol[0]);
                Assert.Equal(789.012, mmCol[rowCount - 1]);
            }
        }
        finally
        {
            if (File.Exists(tempFile))
            {
                try { File.Delete(tempFile); } catch (IOException) { }
            }
        }
    }
}
