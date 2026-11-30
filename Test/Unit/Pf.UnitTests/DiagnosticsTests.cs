using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using Pf.Core;
using Pf.Core.Diagnostics;
using Pf.Data;
using Pf.IO;
using Xunit;

namespace Pf.UnitTests;

public class DiagnosticsTests
{
    [Fact]
    public void StructuredLogger_WritesJsonFormattedLogs()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"logger_test_{Guid.NewGuid():N}");
        try
        {
            using (var logger = new StructuredLogger(tempDir))
            {
                logger.Info("DataEngine", "Loaded 5,000,000 rows");
                logger.Warning("RenderEngine", "Decimation invoked for 10M points");
                logger.Error("IO", "File access error simulated", new InvalidOperationException("Simulated IO fault"));
            }

            string[] logFiles = Directory.GetFiles(tempDir, "*.log");
            Assert.Single(logFiles);

            string[] lines = File.ReadAllLines(logFiles[0]);
            Assert.Equal(3, lines.Length);

            using var doc1 = JsonDocument.Parse(lines[0]);
            Assert.Equal("Info", doc1.RootElement.GetProperty("Level").GetString());
            Assert.Equal("DataEngine", doc1.RootElement.GetProperty("Component").GetString());
            Assert.Equal("Loaded 5,000,000 rows", doc1.RootElement.GetProperty("Message").GetString());

            using var doc3 = JsonDocument.Parse(lines[2]);
            Assert.Equal("Error", doc3.RootElement.GetProperty("Level").GetString());
            Assert.Contains("Simulated IO fault", doc3.RootElement.GetProperty("ExceptionDetails").GetString()!, StringComparison.Ordinal);
        }
        finally
        {
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void AutosaveManager_SavesSnapshot_DetectsPendingRecovery_AndRestoresCleanly()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"autosave_test_{Guid.NewGuid():N}");
        try
        {
            var autosave = new AutosaveManager(tempDir);

            var project = new Project("CrashProneExperiment");
            var folder = project.RootFolder.AddFolder("Measurements");
            var wb = new Workbook("Spectrum");
            var sheet = wb["Sheet1"];
            var col = new NativeColumn<double>("Wavelength", [200.0, 300.0, 400.0, 500.0]);
            sheet.AddColumn(col);
            folder.AddItem(wb);

            // Step 1: Simulate autosave snapshot
            string snapshotPath = autosave.SaveSnapshot(project);
            Assert.True(File.Exists(snapshotPath));

            // Step 2: Simulate next session startup detecting recovery
            var recoveries = autosave.FindPendingRecoveries();
            Assert.Single(recoveries);
            Assert.Equal(snapshotPath, recoveries[0].SnapshotFilePath);

            // Step 3: Recover project and verify contents
            var recovered = AutosaveManager.RecoverProject(recoveries[0].SnapshotFilePath);
            Assert.Equal("CrashProneExperiment", recovered.Name);

            var recoveredFolder = recovered.RootFolder.Subfolders[0];
            var recoveredWb = Assert.IsType<Workbook>(recoveredFolder.Items[0]);
            var recoveredSheet = recoveredWb["Sheet1"];
            var recoveredCol = Assert.IsType<NativeColumn<double>>(recoveredSheet.Columns[0]);
            Assert.Equal(4, recoveredCol.RowCount);
            Assert.Equal(200.0, recoveredCol[0]);
            Assert.Equal(500.0, recoveredCol[3]);

            // Step 4: Normal save or clean close removes snapshot
            autosave.ClearSnapshot(project.Id);
            Assert.Empty(autosave.FindPendingRecoveries());
            Assert.False(File.Exists(snapshotPath));
        }
        finally
        {
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true);
        }
    }
}
