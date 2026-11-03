using System.Globalization;
using Pf.Analysis;
using Pf.Api;
using Pf.Core;
using Pf.Data;

namespace Pf.UnitTests;

public sealed class AnalysisSessionTests
{
    [Fact]
    public void CellEditing_RejectsColumnsFromAnotherProjectWithoutMutations()
    {
        var session = PlotforgeSession.Create();
        var other = PlotforgeSession.Create();
        var sheet = other.CreateWorksheet();
        var column = other.AddNativeColumn<double>(sheet, "Y", [1.0]);
        Assert.Throws<ArgumentException>(() => session.SetCellValue(column, 0, 2.0));
        Assert.Equal(1, column[0]);
        Assert.False(session.Commands.CanUndo);
    }

    [Fact]
    public void ApplyingForeignProjectData_IsRejected()
    {
        var session = PlotforgeSession.Create(); var foreign = PlotforgeSession.Create();
        var sheet = foreign.CreateWorksheet(); var y = foreign.AddNativeColumn(sheet, "Y", new[] { 1.0, 2, 3 });
        var prepared = PlotforgeSession.PrepareAnalysis(sheet, y, AnalysisOperation.Summary);
        Assert.Throws<ArgumentException>(() => session.AddAnalysis(prepared));
        Assert.Throws<ArgumentException>(() => session.SetColumnFormula(sheet, y, "0"));
        Assert.Empty(session.Analyses);
    }
    [Fact]
    public void AnalysisLifecycle_UsesSharedCommandsAuditAndProvenance()
    {
        var commands = new CommandManager(); var audit = new AuditLog();
        var session = new PlotforgeSession(new Project("Analysis"), commands, audit);
        var sheet = session.CreateWorksheet();
        var y = session.AddNativeColumn(sheet, "Y", new[] { 1.0, 2, 3 });
        var entry = session.Analyze(sheet, y, AnalysisOperation.Summary);
        Assert.Same(commands, session.Commands);
        Assert.Single(session.Analyses);
        Assert.False(entry.IsStale);
        Assert.Equal(2, entry.Snapshot.Report.Metrics.Single(metric => metric.Name == "Mean").Value);
        session.Undo(); Assert.Empty(session.Analyses);
        session.Redo(); Assert.Single(session.Analyses);
        session.SetCellValue(y, 0, 10.0);
        Assert.True(entry.IsStale);
        session.SetAnalysisLocked(entry, true);
        session.RecalculateAll(); Assert.True(entry.IsStale);
        session.SetAnalysisLocked(entry, false);
        session.RecalculateAll(); Assert.False(entry.IsStale);
        Assert.Equal(5, entry.Snapshot.Report.Metrics.Single(metric => metric.Name == "Mean").Value);
        session.Undo(); Assert.True(entry.IsStale);
        Assert.True(audit.Verify().IsValid);
    }

    [Fact]
    public void Preview_IsSideEffectFreeAndOutdatedApplicationIsRejected()
    {
        var session = PlotforgeSession.Create();
        var sheet = session.CreateWorksheet();
        var y = session.AddNativeColumn(sheet, "Y", new[] { 1.0, 2, 3 });
        var prepared = PlotforgeSession.PrepareAnalysis(sheet, y, AnalysisOperation.Summary);
        Assert.Empty(session.Analyses);
        session.SetCellValue(y, 0, 4.0);
        Assert.Throws<InvalidOperationException>(() => session.AddAnalysis(prepared));
    }

    [Fact]
    public void MaskedObservations_AreExcludedFromSummaryAndFit()
    {
        var session = PlotforgeSession.Create(); var sheet = session.CreateWorksheet();
        var x = session.AddNativeColumn(sheet, "X", new[] { 0.0, 1, 2, 3, 4 });
        var y = session.AddNativeColumn(sheet, "Y", new[] { 1.0, 3, 999, 7, 9 });
        session.SetRowMask(y, 2, true);
        var result = session.Analyze(sheet, y, AnalysisOperation.LinearFit, x);
        Assert.Equal(4, result.Snapshot.Report.Output.Length);
        Assert.Equal(2, result.Snapshot.Report.Metrics.Single(metric => metric.Name == "Parameter 2").Value, 12);
    }

    [Theory]
    [InlineData("de-DE")]
    [InlineData("fr-FR")]
    [InlineData("tr-TR")]
    [InlineData("ja-JP")]
    [InlineData("fa-IR")]
    [InlineData("ar-SA")]
    public void Reports_AreInvariantAndEscapeUserContent(string cultureName)
    {
        var previous = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(cultureName);
            var report = new AnalysisReport("<script>alert(1)</script>", [new("a|b", 1.25)], ["<img src=x>"]);
            string html = ReportFormatter.ToHtml(report), markdown = ReportFormatter.ToMarkdown(report);
            Assert.Contains("1.25", html, StringComparison.Ordinal);
            Assert.DoesNotContain("<script>", html, StringComparison.Ordinal);
            Assert.Contains("a&#124;b", markdown, StringComparison.Ordinal);
            Assert.DoesNotContain("<img", markdown, StringComparison.Ordinal);
        }
        finally { CultureInfo.CurrentCulture = previous; }
    }
}
