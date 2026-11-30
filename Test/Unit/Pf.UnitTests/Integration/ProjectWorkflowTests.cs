using Pf.Analysis;
using Pf.Api;
using Pf.Data;
using Pf.IO;
using Pf.Plot;

namespace Pf.UnitTests.Integration;

public sealed class ProjectWorkflowTests
{
    [Theory]
    [InlineData(PlotKind.Line)]
    [InlineData(PlotKind.Scatter)]
    [InlineData(PlotKind.LineAndSymbol)]
    [InlineData(PlotKind.Column)]
    [InlineData(PlotKind.Bar)]
    [InlineData(PlotKind.Histogram)]
    [InlineData(PlotKind.Box)]
    [InlineData(PlotKind.Violin)]
    public void PlotAndAnalysis_RoundTrip_RetainsSourcesAndSupportsUndo(PlotKind kind)
    {
        var session = PlotforgeSession.Create("Workflow");
        var sheet = session.CreateWorksheet();
        var x = session.AddNativeColumn(sheet, "X", new[] { 1.0, 2, 3, 4, 5 });
        var y = session.AddNativeColumn(sheet, "Y", new[] { 2.0, 4, 6, 8, 10 });
        var graph = session.CreateWorksheetPlot(kind, y, x);
        session.Analyze(sheet, y, AnalysisOperation.Summary);
        string path = Path.Combine(Path.GetTempPath(), $"graphy-workflow-{Guid.NewGuid():N}.pfp");
        try
        {
            session.Save(path);
            var restored = PlotforgeSession.Open(path);
            var book = Assert.Single(restored.Project.RootFolder.Items.OfType<Workbook>());
            var restoredY = Assert.IsType<NativeColumn<double>>(book[0]["Y"]);
            var restoredGraph = Assert.Single(restored.Project.RootFolder.Items.OfType<GraphModel>());
            Assert.Equal(graph.Series[0].GetType(), restoredGraph.Series[0].GetType());
            Assert.Same(restoredY, restoredGraph.Series[0].YColumn);
            Assert.Single(restored.Analyses);
            restored.SetCellValue(restoredY, 0, 99);
            Assert.True(restored.Analyses[0].IsStale);
            restored.Undo();
            Assert.Equal(2, restoredY[0]);
            restored.Redo();
            Assert.Equal(99, restoredY[0]);
            Assert.True(restored.VerifyAuditLog().IsValid);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void RepeatedRecoverySnapshots_PreserveLatestData_AndLeaveNoStagingFiles()
    {
        string directory = Path.Combine(Path.GetTempPath(), $"graphy-recovery-{Guid.NewGuid():N}");
        var autosave = new AutosaveManager(directory);
        var session = PlotforgeSession.Create();
        var sheet = session.CreateWorksheet();
        var y = session.AddNativeColumn(sheet, "Y", new double[1]);
        session.SetCellValue(y, 0, 1);
        try
        {
            autosave.SaveSnapshot(session.Project);
            session.SetCellValue(y, 0, 42);
            autosave.SaveSnapshot(session.Project);
            var candidate = Assert.Single(autosave.FindPendingRecoveries());
            var restored = new PlotforgeSession(AutosaveManager.RecoverProject(candidate.SnapshotFilePath));
            var book = Assert.Single(restored.Project.RootFolder.Items.OfType<Workbook>());
            Assert.Equal(42, Assert.IsType<NativeColumn<double>>(book[0]["Y"])[0]);
            Assert.Single(Directory.GetFiles(directory));
            autosave.ClearSnapshot(session.Project.Id);
            Assert.Empty(autosave.FindPendingRecoveries());
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }
}
