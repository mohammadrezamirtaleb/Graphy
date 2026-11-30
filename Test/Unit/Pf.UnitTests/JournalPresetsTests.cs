using System;
using System.Linq;
using Pf.Api;
using Pf.Plot;
using Xunit;

namespace Pf.UnitTests;

public class JournalPresetsTests
{
    [Fact]
    public void PhysicalConversions_MillimetersToPointsAndPixels()
    {
        // 25.4 mm = 1.0 inch = 72.0 pt = 300 px @ 300 DPI
        var dim = new JournalDimension("TestInch", 25.4, 25.4);
        Assert.Equal(72.0, dim.WidthPt, 0.01);
        Assert.Equal(72.0, dim.HeightPt, 0.01);

        var (w300, h300) = dim.ToPixels(300f);
        Assert.Equal(300f, w300, 0.5f);
        Assert.Equal(300f, h300, 0.5f);

        var (w600, h600) = dim.ToPixels(600f);
        Assert.Equal(600f, w600, 0.5f);
        Assert.Equal(600f, h600, 0.5f);
    }

    [Fact]
    public void PresetDimensions_MatchMajorJournalPublisherSpecs()
    {
        var nat1 = JournalDimension.Get(JournalPreset.Nature, JournalColumnWidth.OneColumn);
        Assert.Equal(89.0, nat1.WidthMm);

        var nat2 = JournalDimension.Get(JournalPreset.Nature, JournalColumnWidth.TwoColumn);
        Assert.Equal(180.0, nat2.WidthMm);

        var sci1 = JournalDimension.Get(JournalPreset.Science, JournalColumnWidth.OneColumn);
        Assert.Equal(55.0, sci1.WidthMm);

        var ieee1 = JournalDimension.Get(JournalPreset.IEEE, JournalColumnWidth.OneColumn);
        Assert.Equal(88.9, ieee1.WidthMm);

        var cell1 = JournalDimension.Get(JournalPreset.Cell, JournalColumnWidth.OneColumn);
        Assert.Equal(85.0, cell1.WidthMm);

        var acs1 = JournalDimension.Get(JournalPreset.ACS, JournalColumnWidth.OneColumn);
        Assert.Equal(84.0, acs1.WidthMm);

        var aps1 = JournalDimension.Get(JournalPreset.APS, JournalColumnWidth.OneColumn);
        Assert.Equal(86.0, aps1.WidthMm);
    }

    [Fact]
    public void FontSizeLinter_FlagsTextBelowJournalMinimum()
    {
        var graph = new GraphModel("LintGraph");
        graph.BottomAxis.TitleFontSize = 4.5f; // Below Nature minimum 5.0 pt
        graph.BottomAxis.TickLabelFontSize = 4.0f; // Below minimum
        graph.LeftAxis.TitleFontSize = 8.0f; // OK
        graph.LeftAxis.TickLabelFontSize = 7.0f; // OK

        var natureDim = JournalDimension.Get(JournalPreset.Nature, JournalColumnWidth.OneColumn);
        var warnings = FontSizeLinter.Lint(graph, natureDim);

        Assert.Equal(2, warnings.Count);
        Assert.Contains(warnings, w => w.ElementName.Contains("Bottom Axis Title", StringComparison.Ordinal));
        Assert.Contains(warnings, w => w.ElementName.Contains("Bottom Axis Tick", StringComparison.Ordinal));
    }

    [Fact]
    public void FontSizeLinter_PassesCompliantFigure()
    {
        var graph = new GraphModel("CompliantGraph");
        var natureTheme = GraphTheme.Nature;
        natureTheme.Apply(graph);

        var natureDim = JournalDimension.Get(JournalPreset.Nature, JournalColumnWidth.OneColumn);
        var warnings = FontSizeLinter.Lint(graph, natureDim);

        Assert.Empty(warnings);
    }

    [Fact]
    public void JournalPresets_UndoRedoAndRepeat()
    {
        var session = new PlotforgeSession();
        var graph = new GraphModel("SizeGraph");
        session.Project.RootFolder.AddItem(graph);

        session.SetJournalSize(graph, JournalPreset.Nature, JournalColumnWidth.TwoColumn);
        Assert.Equal(180.0, graph.PhysicalWidthMm);

        session.Undo();
        Assert.Equal(89.0, graph.PhysicalWidthMm);

        session.Redo();
        Assert.Equal(180.0, graph.PhysicalWidthMm);

        // Repeat on another graph
        var graph2 = new GraphModel("SizeGraph2");
        session.Project.RootFolder.AddItem(graph2);
        var repeated = session.RepeatLastAction(graph2);
        Assert.NotNull(repeated);
        Assert.Equal(180.0, graph2.PhysicalWidthMm);

        var audit = session.VerifyAuditLog();
        Assert.True(audit.IsValid);
        Assert.True(session.Audit.Entries.Count >= 2);
    }
}
