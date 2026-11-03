using System;
using System.IO;
using System.IO.Compression;
using System.Text;
using Pf.Core;
using Pf.Data;
using Pf.IO;
using Pf.Plot;
using Xunit;

namespace Pf.UnitTests;

public class ProjectStorageTests
{
    private static Project CreateTestProject()
    {
        var project = new Project("Spectroscopy_Run1");
        var folder = project.RootFolder.AddFolder("UV_Vis");
        var wb = new Workbook("ScanA");
        var sheet = wb["Sheet1"];
        sheet.Name = "RawValues";

        var colX = new NativeColumn<double>("Wavelength", 50) { Units = "nm", LongName = "Excitation Wavelength" };
        var colY = new NativeColumn<double>("Absorbance", 50) { Units = "OD", LongName = "Optical Density" };

        sheet.AddColumn(colX);
        sheet.AddColumn(colY);
        folder.AddItem(wb);
        return project;
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void UnsupportedGraphSave_IsRejectedBeforeExistingOutputIsChanged(bool folderMode)
    {
        var project = CreateTestProject();
        string path = Path.Combine(Path.GetTempPath(), $"graph_guard_{Guid.NewGuid():N}.pfp");
        try
        {
            ProjectStorage.Save(project, path, folderMode);
            string beforeName = project.Name;
            project.Name = "Changed";
            project.RootFolder.AddItem(new GraphModel("Important figure"));
            var error = Assert.Throws<NotSupportedException>(() => ProjectStorage.Save(project, path, folderMode));
            Assert.Contains("Important figure", error.Message, StringComparison.Ordinal);
            Assert.Equal(beforeName, ProjectStorage.Load(path).Name);
        }
        finally
        {
            if (folderMode && Directory.Exists(path)) Directory.Delete(path, true);
            else if (File.Exists(path)) File.Delete(path);
        }
    }

    [Fact]
    public void ProjectStorage_SaveAndLoad_RoundTripsSuccessfully()
    {
        var original = CreateTestProject();
        string tempFile = Path.Combine(Path.GetTempPath(), $"prj_test_{Guid.NewGuid():N}.pfp");

        try
        {
            ProjectStorage.Save(original, tempFile);
            Assert.True(File.Exists(tempFile));

            var loaded = ProjectStorage.Load(tempFile);
            Assert.Equal("Spectroscopy_Run1", loaded.Name);

            var folder = loaded.RootFolder.Subfolders[0];
            Assert.Equal("UV_Vis", folder.Name);
            var wb = (Workbook)folder.Items[0];
            Assert.Equal("ScanA", wb.Name);
            var sheet = wb["RawValues"];
            Assert.Equal(2, sheet.ColumnCount);
            Assert.Equal("Wavelength", sheet[0].Name);
            Assert.Equal("nm", sheet[0].Units);
            Assert.Equal(50, sheet[0].RowCount);
        }
        finally
        {
            if (File.Exists(tempFile)) File.Delete(tempFile);
        }
    }

    [Fact]
    public void ProjectStorage_FolderMode_RoundTripsSuccessfully()
    {
        var original = CreateTestProject();
        string tempDir = Path.Combine(Path.GetTempPath(), $"prj_folder_{Guid.NewGuid():N}.pfp.d");

        try
        {
            ProjectStorage.Save(original, tempDir, folderMode: true);
            Assert.True(Directory.Exists(tempDir));
            Assert.True(File.Exists(Path.Combine(tempDir, "manifest.json")));
            Assert.True(File.Exists(Path.Combine(tempDir, "project.json")));

            var loaded = ProjectStorage.Load(tempDir);
            Assert.Equal("Spectroscopy_Run1", loaded.Name);
        }
        finally
        {
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
        }
    }

    [Fact]
    public void ProjectStorage_ZipSlipAttack_ThrowsInvalidDataException()
    {
        string maliciousZip = Path.Combine(Path.GetTempPath(), $"zipslip_{Guid.NewGuid():N}.pfp");
        try
        {
            using (var fs = new FileStream(maliciousZip, FileMode.Create))
            using (var archive = new ZipArchive(fs, ZipArchiveMode.Create))
            {
                // Add valid manifest
                var m = archive.CreateEntry("manifest.json");
                using (var s = m.Open())
                {
                    s.Write(Encoding.UTF8.GetBytes("{\"schemaVersion\":1,\"title\":\"T\"}"));
                }

                // Add malicious entry with path traversal
                var slip = archive.CreateEntry("../../Windows/System32/malicious.dll");
                using (var s = slip.Open())
                {
                    s.Write(Encoding.UTF8.GetBytes("ATTACK"));
                }
            }

            var ex = Assert.Throws<InvalidDataException>(() => ProjectStorage.Load(maliciousZip));
            Assert.Contains("ZipSlip path traversal attempt detected", ex.Message, StringComparison.Ordinal);
        }
        finally
        {
            if (File.Exists(maliciousZip)) File.Delete(maliciousZip);
        }
    }

    [Fact]
    public void ProjectStorage_CorruptArchive_FailsGracefullyWithoutCrashing()
    {
        string corruptZip = Path.Combine(Path.GetTempPath(), $"corrupt_{Guid.NewGuid():N}.pfp");
        try
        {
            // Write invalid garbage bytes that do not form a valid zip
            File.WriteAllBytes(corruptZip, [0x01, 0x02, 0x03, 0x04, 0x05, 0xFF, 0xFE]);

            var ex = Assert.Throws<InvalidDataException>(() => ProjectStorage.Load(corruptZip));
            Assert.Contains("Corrupt or unreadable", ex.Message, StringComparison.Ordinal);
        }
        finally
        {
            if (File.Exists(corruptZip)) File.Delete(corruptZip);
        }
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(2, 1)]
    [InlineData(-1, 0)]
    public void MigrationRegistry_RejectsNonAdvancingOrNegativeRegistrations(int from, int to)
    {
        var registry = new MigrationRegistry();
        Assert.Throws<ArgumentException>(() => registry.Register(new TestMigration(from, to)));
    }

    [Fact]
    public void MigrationRegistry_RejectsDowngradeAndOvershoot()
    {
        var registry = new MigrationRegistry();
        Assert.Throws<ArgumentOutOfRangeException>(() => registry.MigrateToLatest("{}", 2, 1));
        registry.Register(new TestMigration(0, 2));
        Assert.Throws<InvalidOperationException>(() => registry.MigrateToLatest("{}", 0, 1));
        Assert.Equal("{}", registry.MigrateToLatest("{}", 0, 2));
    }

    private sealed class TestMigration(int from, int to) : IMigration
    {
        public int FromVersion => from;
        public int ToVersion => to;
        public string Migrate(string projectJson) => projectJson;
    }

    private sealed class SampleMigrationV0ToV1 : IMigration
    {
        public int FromVersion => 0;
        public int ToVersion => 1;
        public string Migrate(string projectJson)
        {
            // Upgrades old key "OldProjectName" to "Name"
            return projectJson.Replace("OldProjectName", "Name", StringComparison.Ordinal);
        }
    }

    [Fact]
    public void MigrationRegistry_UpgradesProjectJsonCleanly()
    {
        var registry = new MigrationRegistry();
        registry.Register(new SampleMigrationV0ToV1());

        string oldJson = "{\"OldProjectName\":\"LegacyProject\",\"Workbooks\":[]}";
        string upgraded = registry.MigrateToLatest(oldJson, fromVersion: 0, targetVersion: 1);

        Assert.Contains("\"Name\":\"LegacyProject\"", upgraded, StringComparison.Ordinal);
    }
}
