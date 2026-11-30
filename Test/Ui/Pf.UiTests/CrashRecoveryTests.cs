using System;
using System.IO;
using System.Text.Json;
using Pf.App;
using Pf.App.ViewModels;
using Pf.IO;
using Xunit;

namespace Pf.UiTests;

public class CrashRecoveryTests
{
    [Fact]
    public void CrashReporter_WriteCrashDump_GeneratesValidJsonReport()
    {
        var simulatedException = new InvalidOperationException("Fatal UI engine failure simulated");
        string dumpPath = CrashReporter.WriteCrashDump(simulatedException);

        try
        {
            Assert.True(File.Exists(dumpPath));
            string json = File.ReadAllText(dumpPath);

            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;

            Assert.Equal("System.InvalidOperationException", root.GetProperty("ExceptionType").GetString());
            Assert.Equal("Fatal UI engine failure simulated", root.GetProperty("Message").GetString());
            Assert.True(root.GetProperty("MemoryBytesAllocated").GetInt64() > 0);
            Assert.NotEmpty(root.GetProperty("OsVersion").GetString()!);
            Assert.NotEmpty(root.GetProperty("DotNetVersion").GetString()!);
        }
        finally
        {
            if (File.Exists(dumpPath)) File.Delete(dumpPath);
        }
    }

    [Fact]
    public void MainViewModel_TriggerAutosaveAndRecover_CoordinatesCleanly()
    {
        var vm = new MainViewModel();
        var sheet = Assert.IsType<Pf.Data.Worksheet>(vm.ActiveWorksheet);
        var column = Assert.IsType<Pf.Data.NativeColumn<double>>(sheet.Columns[0]);
        vm.EditWorksheetCell(column, 0, 123);
        string projectName = vm.CurrentProject.Name;
        string destination = Path.Combine(Path.GetTempPath(), $"graphy-restored-{Guid.NewGuid():N}.pfp");
        string expectedPath = vm.Autosave.GetSnapshotPath(vm.CurrentProject.Id);

        try
        {
            vm.TriggerAutosave();

            var pending = vm.Autosave.FindPendingRecoveries();
            var candidate = Assert.Single(pending, p => string.Equals(p.SnapshotFilePath, expectedPath, StringComparison.OrdinalIgnoreCase));

            vm.RecoverFromCandidate(candidate);
            Assert.Equal(projectName, vm.CurrentProject.Name);
            Assert.True(File.Exists(expectedPath));
            Assert.Contains(" *", vm.WindowTitle, StringComparison.Ordinal);
            Assert.True(vm.SaveProjectFile(destination));
            Assert.False(File.Exists(expectedPath));
        }
        finally
        {
            vm.Autosave.ClearSnapshot(vm.CurrentProject.Id);
            File.Delete(destination);
        }
    }
}
