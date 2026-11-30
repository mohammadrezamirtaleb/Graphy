using System;
using System.Collections.Generic;
using System.Linq;
using Pf.Api;
using Pf.Plot;
using SkiaSharp;
using Xunit;

namespace Pf.UnitTests;

public class FigureCheckerTests
{
    [Fact]
    public void ContrastCalculation_BlackOnWhite_ProducesMaxRatio()
    {
        double ratio = FigureChecker.CalculateContrastRatio(SKColors.Black, SKColors.White);
        Assert.Equal(21.0, ratio, 0.5);

        double same = FigureChecker.CalculateContrastRatio(SKColors.White, SKColors.White);
        Assert.Equal(1.0, same, 0.05);
    }

    [Fact]
    public void FigureChecker_FlagsSmallFonts_AndAutoFixes()
    {
        var graph = new GraphModel("SmallFontGraph");
        graph.Title = "Publication Title";
        graph.TitleFontSize = 4.0f; // Below minimum
        graph.BottomAxis.Title = "Time (s)";
        graph.BottomAxis.TitleFontSize = 4.0f; // Below minimum
        graph.BottomAxis.TickLabelFontSize = 3.5f; // Below minimum

        var report = FigureChecker.Check(graph);
        Assert.True(report.HasErrors || report.HasWarnings);
        Assert.Contains(report.Issues, i => i.Category == FigureIssueCategory.FontSize);

        // Auto-fix
        int fixedCount = report.AutoFixAll();
        Assert.True(fixedCount >= 3);

        Assert.True(graph.TitleFontSize >= 5.0f);
        Assert.True(graph.BottomAxis.TitleFontSize >= 5.0f);
        Assert.True(graph.BottomAxis.TickLabelFontSize >= 5.0f);
    }

    [Fact]
    public void FigureChecker_FlagsLowContrast_AndAutoFixes()
    {
        var graph = new GraphModel("LowContrastGraph");
        graph.BackgroundColor = SKColors.White;
        graph.Title = "Faint Title";
        graph.TitleColor = new SKColor(240, 240, 240); // Almost white on white (contrast ~1.1:1)

        var report = FigureChecker.Check(graph, minContrastRatio: 3.0f);
        Assert.Contains(report.Issues, i => i.Category == FigureIssueCategory.LowContrast);

        report.AutoFixAll();
        Assert.Equal(SKColors.Black, graph.TitleColor);

        var cleanReport = FigureChecker.Check(graph, minContrastRatio: 3.0f);
        Assert.DoesNotContain(cleanReport.Issues, i => i.Category == FigureIssueCategory.LowContrast);
    }

    [Fact]
    public void FigureChecker_FlagsMixedDecimals_AndAutoFixes()
    {
        var graph = new GraphModel("DecimalsGraph");
        graph.BottomAxis.CustomTickLabels = new Dictionary<double, string>
        {
            [0.0] = "0",
            [0.5] = "0.5",
            [1.0] = "1"
        };

        var report = FigureChecker.Check(graph);
        Assert.Contains(report.Issues, i => i.Category == FigureIssueCategory.DecimalConsistency);

        report.AutoFixAll();

        Assert.Equal("0.0", graph.BottomAxis.CustomTickLabels[0.0]);
        Assert.Equal("0.5", graph.BottomAxis.CustomTickLabels[0.5]);
        Assert.Equal("1.0", graph.BottomAxis.CustomTickLabels[1.0]);
    }

    [Fact]
    public void FigureChecker_FlagsTextOverlaps_AndAutoFixes()
    {
        var graph = new GraphModel("OverlapGraph");
        var ann1 = new TextAnnotation { Text = "Peak 1", X = 50.0, Y = 50.0 };
        var ann2 = new TextAnnotation { Text = "Peak 2", X = 50.0, Y = 50.0 }; // Exact collision

        graph.Annotations.Add(ann1);
        graph.Annotations.Add(ann2);

        var report = FigureChecker.Check(graph);
        Assert.Contains(report.Issues, i => i.Category == FigureIssueCategory.TextOverlap);

        report.AutoFixAll();
        Assert.NotEqual(ann1.Y, ann2.Y);

        var reportAfter = FigureChecker.Check(graph);
        Assert.DoesNotContain(reportAfter.Issues, i => i.Category == FigureIssueCategory.TextOverlap);
    }

    [Fact]
    public void FigureChecker_CleanGraph_PassesWithNoIssues()
    {
        var graph = new GraphModel("CleanGraph");
        graph.Title = "Clean Publication Graph";
        graph.TitleFontSize = 8.0f;
        graph.TitleColor = SKColors.Black;
        graph.BackgroundColor = SKColors.White;
        graph.BottomAxis.Title = "Wavelength (nm)";
        graph.BottomAxis.TitleFontSize = 7.0f;
        graph.BottomAxis.TitleColor = SKColors.Black;
        graph.BottomAxis.TickLabelFontSize = 6.0f;
        graph.BottomAxis.TickLabelColor = SKColors.Black;
        graph.LeftAxis.Title = "Absorbance (a.u.)";
        graph.LeftAxis.TitleFontSize = 7.0f;
        graph.LeftAxis.TitleColor = SKColors.Black;
        graph.LeftAxis.TickLabelFontSize = 6.0f;
        graph.LeftAxis.TickLabelColor = SKColors.Black;

        var report = FigureChecker.Check(graph);
        Assert.False(report.HasErrors);
        Assert.False(report.HasWarnings);
        Assert.True(report.IsPassing);
    }

    [Fact]
    public void Api_CheckFigure_And_AutoFixFigure_Audited()
    {
        var session = new PlotforgeSession();
        var graph = session.CreateGraph("ApiAuditGraph");
        graph.Title = "Unchecked Title";
        graph.TitleFontSize = 3.5f;

        var report = session.CheckFigure(graph);
        Assert.True(report.Issues.Count > 0);

        int fixesApplied = session.AutoFixFigure(graph);
        Assert.True(fixesApplied > 0);
        Assert.True(graph.TitleFontSize >= 5.0f);

        var verify = session.VerifyAuditLog();
        Assert.True(verify.IsValid);
        Assert.Contains(session.Audit.Entries, e => e.ActionDescription == "CheckFigure");
        Assert.Contains(session.Audit.Entries, e => e.ActionDescription == "AutoFixFigure");
    }
}
