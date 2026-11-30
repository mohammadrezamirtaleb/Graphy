using System.Collections.Generic;
using System.Linq;
using Pf.Api;
using Pf.Core;
using Pf.Data;
using Pf.Plot;
using Xunit;

namespace Pf.UnitTests;

public class SmartPlotTests
{
    [Fact]
    public void SingleNumericColumn_SuggestsLineTrendAndBars()
    {
        var col = new NativeColumn<double>("Signal", [1.0, 5.0, 2.0, 8.0, 4.0]);
        var suggestions = SmartPlotEngine.Suggest([col]);

        Assert.NotEmpty(suggestions);
        var top = suggestions[0];
        Assert.Equal(SuggestedPlotType.Line, top.PlotType);
        Assert.True(top.Confidence > 0.8);
        Assert.Contains("Single continuous column", top.Reason, System.StringComparison.Ordinal);
    }

    [Fact]
    public void MonotonicXAndContinuousY_SuggestsLinePlotWithHighestConfidence()
    {
        var xCol = new NativeColumn<double>("Time", [0.0, 1.0, 2.0, 3.0, 4.0]) { Designation = ColumnDesignation.X };
        var yCol = new NativeColumn<double>("Temp", [20.0, 25.0, 32.0, 38.0, 45.0]) { Designation = ColumnDesignation.Y };

        var suggestions = SmartPlotEngine.Suggest([xCol, yCol]);

        Assert.NotEmpty(suggestions);
        var top = suggestions[0];
        Assert.Equal(SuggestedPlotType.Line, top.PlotType);
        Assert.True(top.Confidence >= 0.95);
        Assert.Contains("strictly ordered/monotonic", top.Reason, System.StringComparison.Ordinal);
    }

    [Fact]
    public void NonMonotonicXAndY_SuggestsScatterWithHighestConfidence()
    {
        var xCol = new NativeColumn<double>("Concentration", [5.0, 1.0, 4.0, 2.0, 3.0]) { Designation = ColumnDesignation.X };
        var yCol = new NativeColumn<double>("Absorbance", [0.8, 0.1, 0.6, 0.3, 0.5]) { Designation = ColumnDesignation.Y };

        var suggestions = SmartPlotEngine.Suggest([xCol, yCol]);

        Assert.NotEmpty(suggestions);
        var top = suggestions[0];
        Assert.Equal(SuggestedPlotType.Scatter, top.PlotType);
        Assert.True(top.Confidence >= 0.95);
        Assert.Contains("not ordered/monotonic", top.Reason, System.StringComparison.Ordinal);
    }

    [Fact]
    public void OneXAndMultipleY_SuggestsMultiLineAndGroupedBar()
    {
        var xCol = new NativeColumn<double>("Time", [0.0, 1.0, 2.0]) { Designation = ColumnDesignation.X };
        var y1 = new NativeColumn<double>("Sensor1", [10.0, 20.0, 30.0]) { Designation = ColumnDesignation.Y };
        var y2 = new NativeColumn<double>("Sensor2", [12.0, 18.0, 28.0]) { Designation = ColumnDesignation.Y };
        var y3 = new NativeColumn<double>("Sensor3", [8.0, 22.0, 35.0]) { Designation = ColumnDesignation.Y };

        var suggestions = SmartPlotEngine.Suggest([xCol, y1, y2, y3]);

        Assert.True(suggestions.Count >= 3);
        var top = suggestions[0];
        Assert.Equal(SuggestedPlotType.Line, top.PlotType);
        Assert.Equal(3, top.YColumns.Count);

        var barSugg = suggestions.FirstOrDefault(s => s.PlotType == SuggestedPlotType.BarGrouped);
        Assert.NotNull(barSugg);
    }

    [Fact]
    public void CategoricalXAndNumericY_SuggestsBarChart()
    {
        var xCol = new TextColumn("Category", ["Alpha", "Beta", "Gamma"]) { Designation = ColumnDesignation.X };
        var yCol = new NativeColumn<double>("Yield", [85.0, 92.0, 78.0]) { Designation = ColumnDesignation.Y };

        var suggestions = SmartPlotEngine.Suggest([xCol, yCol]);

        Assert.NotEmpty(suggestions);
        var top = suggestions[0];
        Assert.Equal(SuggestedPlotType.BarGrouped, top.PlotType);
        Assert.True(top.Confidence >= 0.90);
        Assert.Contains("discrete categories", top.Reason, System.StringComparison.Ordinal);
    }

    [Fact]
    public void PlotSuggestion_CreateGraph_GeneratesProperSeriesHierarchy()
    {
        var xCol = new NativeColumn<double>("X", [1.0, 2.0, 3.0]);
        var yCol = new NativeColumn<double>("Y", [10.0, 20.0, 30.0]);

        var suggestion = new PlotSuggestion
        {
            PlotType = SuggestedPlotType.LineAndSymbol,
            Name = "MyTestGraph",
            XColumn = xCol
        };
        suggestion.YColumns.Add(yCol);

        var graph = suggestion.CreateGraph();

        Assert.NotNull(graph);
        Assert.Equal("MyTestGraph", graph.Name);
        Assert.Single(graph.Series);
        Assert.IsType<LineAndSymbolSeries>(graph.Series[0]);
    }

    [Fact]
    public void ApiParity_SuggestPlotsAndApplySuggestionAudited()
    {
        var session = PlotforgeSession.Create("SmartPlotTestProject");
        var sheet = session.AddWorkbook("DataBook").Sheets[0];
        var x = session.AddNativeColumn(sheet, "Time", [0.0, 1.0, 2.0]);
        var y = session.AddNativeColumn(sheet, "Voltage", [1.5, 3.2, 4.8]);
        session.SetColumnDesignation(x, ColumnDesignation.X);
        session.SetColumnDesignation(y, ColumnDesignation.Y);

        var suggestions = PlotforgeSession.SuggestPlots([x, y]);
        Assert.NotEmpty(suggestions);

        var graph = session.ApplyPlotSuggestion(suggestions[0], null, "SmartGraph1");
        Assert.NotNull(graph);
        Assert.Equal("SmartGraph1", graph.Name);
        Assert.Single(graph.Series);

        // Verify adding another column
        var y2 = session.AddNativeColumn(sheet, "Current", [0.1, 0.2, 0.3]);
        session.AddColumnToPlot(graph, y2);
        Assert.Equal(2, graph.Series.Count);

        var verify = session.VerifyAuditLog();
        Assert.True(verify.IsValid);
    }
}
