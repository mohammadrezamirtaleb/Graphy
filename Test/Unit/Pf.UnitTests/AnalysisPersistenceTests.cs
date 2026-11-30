using Pf.Analysis;
using Pf.Api;
using Pf.Data;

namespace Pf.UnitTests;

public sealed class AnalysisPersistenceTests
{
    [Fact]
    public void ProjectRoundTrip_RestoresResultsRecipesLocksAndSmartTextLinks()
    {
        var session = PlotforgeSession.Create(); var sheet = session.CreateWorksheet();
        var y = session.AddNativeColumn(sheet, "Y", new[] { 1.0, 2, 3, 4 });
        var report = session.Analyze(sheet, y, AnalysisOperation.Normalize);
        session.SetAnalysisLocked(report, true);
        var source = new TextColumn("Source", ["a-1", "b-2"]); var target = new TextColumn("Target", ["", ""]);
        sheet.AddColumn(source); sheet.AddColumn(target);
        session.SetSmartFormula(sheet, source, target, "before(\"-\")");
        string path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".pfp");
        try
        {
            session.Save(path);
            var restored = PlotforgeSession.Open(path);
            var entry = Assert.Single(restored.Analyses);
            Assert.Equal(report.Id, entry.Id); Assert.True(entry.IsLocked); Assert.False(entry.IsStale);
            Assert.Equal(report.Snapshot.Provenance.InputHash, entry.Snapshot.Provenance.InputHash);
            Assert.Equal(report.Snapshot.Report.Output.ToArray(), entry.Snapshot.Report.Output.ToArray());
            var workbook = Assert.IsType<Workbook>(restored.Project.RootFolder.Items[0]);
            var restoredSource = Assert.IsType<TextColumn>(workbook[0]["Source"]);
            var restoredTarget = Assert.IsType<TextColumn>(workbook[0]["Target"]);
            restoredSource[0] = "changed-3";
            Assert.Equal("changed", restoredTarget[0]);
            restored.SetCellValue(Assert.IsType<NativeColumn<double>>(workbook[0]["Y"]), 0, 99.0);
            Assert.True(entry.IsStale);
        }
        finally { if (File.Exists(path)) File.Delete(path); }
    }

    [Fact]
    public void UndoAnalysis_RemovesPersistedRecipeFromProjectState()
    {
        var session = PlotforgeSession.Create(); var sheet = session.CreateWorksheet();
        var y = session.AddNativeColumn(sheet, "Y", new[] { 1.0, 2, 3 });
        var before = new Dictionary<string, string>(session.Project.Settings, StringComparer.Ordinal);
        session.Analyze(sheet, y, AnalysisOperation.Summary);
        session.Undo();
        Assert.Equal(before, session.Project.Settings);
        session.Redo(); Assert.Single(new PlotforgeSession(session.Project).Analyses);
    }
}
