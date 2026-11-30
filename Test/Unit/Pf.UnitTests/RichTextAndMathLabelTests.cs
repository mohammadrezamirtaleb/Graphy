using System;
using System.Linq;
using Pf.Api;
using Pf.Core;
using Pf.Data;
using Pf.Plot;
using Pf.Render;
using SkiaSharp;
using Xunit;

namespace Pf.UnitTests;

public class RichTextAndMathLabelTests
{
    [Fact]
    public void RichTextParser_SubscriptsAndSuperscripts_ParsesRunsCorrectly()
    {
        var lines = RichTextParser.Parse("H_2O and T_{avg} and x^2 and 10^{-3}");
        Assert.Single(lines);
        var runs = lines[0].Runs;

        Assert.True(runs.Count >= 8);

        var sub2 = runs.FirstOrDefault(r => r.Text == "2" && r.Script == ScriptMode.Subscript);
        Assert.NotNull(sub2);
        Assert.True(sub2.SizeScale < 1f);
        Assert.True(sub2.BaselineOffsetScale > 0f);

        var supNeg3 = runs.FirstOrDefault(r => r.Text == "-3" && r.Script == ScriptMode.Superscript);
        Assert.NotNull(supNeg3);
        Assert.True(supNeg3.SizeScale < 1f);
        Assert.True(supNeg3.BaselineOffsetScale < 0f);
    }

    [Fact]
    public void RichTextParser_HtmlSubSupTags_ParsesCorrectly()
    {
        var lines = RichTextParser.Parse("CO<sub>2</sub> and R<sup>2</sup>");
        Assert.Single(lines);
        var runs = lines[0].Runs;

        var subRun = runs.FirstOrDefault(r => r.Text == "2" && r.Script == ScriptMode.Subscript);
        Assert.NotNull(subRun);

        var supRun = runs.FirstOrDefault(r => r.Text == "2" && r.Script == ScriptMode.Superscript);
        Assert.NotNull(supRun);
    }

    [Fact]
    public void RichTextParser_GreekAndMathLatexSymbols_ReplacesWithUnicode()
    {
        string raw = @"\alpha + \beta = \gamma, \Delta T \approx 25 \circ C, \pm 0.5, \hbar \omega";
        var lines = RichTextParser.Parse(raw);
        Assert.Single(lines);

        string joined = string.Join("", lines[0].Runs.Select(r => r.Text));
        Assert.Contains("\u03B1", joined, StringComparison.Ordinal); // alpha
        Assert.Contains("\u03B2", joined, StringComparison.Ordinal); // beta
        Assert.Contains("\u03B3", joined, StringComparison.Ordinal); // gamma
        Assert.Contains("\u0394", joined, StringComparison.Ordinal); // Delta
        Assert.Contains("\u2248", joined, StringComparison.Ordinal); // approx
        Assert.Contains("\u00B0", joined, StringComparison.Ordinal); // degree / circ
        Assert.Contains("\u00B1", joined, StringComparison.Ordinal); // pm
        Assert.Contains("\u210F", joined, StringComparison.Ordinal); // hbar
        Assert.Contains("\u03C9", joined, StringComparison.Ordinal); // omega
    }

    [Fact]
    public void LiveFields_ColumnMetadata_ResolvesUnitsAndNames()
    {
        var col = new NativeColumn<double>("V_meas", [1.0, 2.0])
        {
            Units = "mV",
            LongName = "Measured Voltage"
        };

        var ctx = new LiveFieldContext { Column = col };

        string template = "Signal: {col.longname} [{col.name}] ({col.units})";
        string resolved = LiveFieldResolver.Resolve(template, ctx);

        Assert.Equal("Signal: Measured Voltage [V_meas] (mV)", resolved);
    }

    [Fact]
    public void LiveFields_FitResults_ResolvesR2AndEquation()
    {
        var ctx = new LiveFieldContext
        {
            FitR2 = 0.99824,
            FitChi2 = 0.0012,
            FitEquation = "y = A0 + A1*x"
        };

        string template = "Model: {fit.equation}, R^2 = {fit.r2}, chi^2 = {fit.chi2}";
        string resolved = LiveFieldResolver.Resolve(template, ctx);

        Assert.Equal("Model: y = A0 + A1*x, R^2 = 0.9982, chi^2 = 0.0012", resolved);
    }

    [Fact]
    public void AxisTitle_WithLiveFieldsAndRichText_EndToEndUpdates()
    {
        var sheet = new Worksheet("Experiment");
        var xCol = new NativeColumn<double>("Time", [0.0, 1.0, 2.0]) { Units = "s", LongName = "Elapsed Time" };
        var yCol = new NativeColumn<double>("Signal", [10.0, 20.0, 30.0]) { Units = "mV", LongName = "Sensor Output" };
        sheet.AddColumn(xCol);
        sheet.AddColumn(yCol);

        var graph = new GraphModel("LiveTitleGraph");
        graph.AddSeries(new LineSeries { Name = "Data", XColumn = xCol, YColumn = yCol });

        graph.BottomAxis.Title = @"Elapsed Time t_{exp} ({col.units})";
        graph.LeftAxis.Title = @"Signal S_{out} ({col.units})";

        var scene = graph.BuildScene(800f, 600f);
        Assert.NotNull(scene);

        // Verify bottom title node resolved "s"
        var bottomTitle = scene.Root.Children
            .OfType<GroupNode>()
            .SelectMany(g => g.Children)
            .OfType<TextNode>()
            .FirstOrDefault(t => t.Text.Contains("Elapsed Time", StringComparison.Ordinal));

        Assert.NotNull(bottomTitle);
        Assert.Contains("({col.units})", graph.BottomAxis.Title, StringComparison.Ordinal); // Raw template intact
        Assert.Contains("(s)", bottomTitle.Text, StringComparison.Ordinal); // Rendered node resolved

        // Now dynamically change units from "s" to "ms"
        xCol.Units = "ms";
        graph.BottomAxis.Context = null; // Re-evaluate on next build
        var scene2 = graph.BuildScene(800f, 600f);

        var updatedTitle = scene2.Root.Children
            .OfType<GroupNode>()
            .SelectMany(g => g.Children)
            .OfType<TextNode>()
            .FirstOrDefault(t => t.Text.Contains("Elapsed Time", StringComparison.Ordinal));

        Assert.NotNull(updatedTitle);
        Assert.Contains("(ms)", updatedTitle.Text, StringComparison.Ordinal);
    }

    [Fact]
    public void LatexMathMode_EnclosedDollars_StripsAndRenders()
    {
        string mathText = @"$x_1^2 + y_1^2 = r^2$";
        var lines = RichTextParser.Parse(mathText);
        Assert.Single(lines);

        var runs = lines[0].Runs;
        Assert.DoesNotContain(runs, r => r.Text.Contains('$', StringComparison.Ordinal));
        Assert.Contains(runs, r => r.Text == "1" && r.Script == ScriptMode.Subscript);
        Assert.Contains(runs, r => r.Text == "2" && r.Script == ScriptMode.Superscript);
    }
}
