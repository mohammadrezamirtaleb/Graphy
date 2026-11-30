using System;
using System.Linq;
using Pf.Core;
using Xunit;

namespace Pf.UnitTests;

public class ActionRegistryTests
{
    [Fact]
    public void ActionRegistry_RegisterAndFind_ReturnsAction()
    {
        var registry = new ActionRegistry();
        bool executed = false;
        var action = new PaletteAction("test.action", "Test Action", "Testing", () => executed = true);

        registry.Register(action);
        var found = registry.Find("test.action");

        Assert.NotNull(found);
        Assert.Equal("Test Action", found.Title);
        Assert.Equal("Testing", found.Category);

        found.Execute();
        Assert.True(executed);
    }

    [Fact]
    public void ActionRegistry_Search_RanksMatchesAccurately()
    {
        var registry = new ActionRegistry();

        registry.Register(new PaletteAction("plot.line", "New 2D Line Plot", "Plot", () => { }, "", ["graph", "series"]));
        registry.Register(new PaletteAction("plot.scatter", "Scatter Plot 2D", "Plot", () => { }, "", ["points", "xy"]));
        registry.Register(new PaletteAction("analysis.fit", "Nonlinear Curve Fit", "Analysis", () => { }, "", ["regression", "line"]));

        // Searching "Scatter" should rank "Scatter Plot 2D" first (Title starts with query)
        var scatterResults = registry.Search("Scatter");
        Assert.NotEmpty(scatterResults);
        Assert.Equal("plot.scatter", scatterResults[0].Id);

        // Searching "line" should rank "New 2D Line Plot" higher than "Nonlinear Curve Fit" (substring in Title vs keyword)
        var lineResults = registry.Search("line");
        Assert.NotEmpty(lineResults);
        Assert.Equal("plot.line", lineResults[0].Id);
    }

    [Fact]
    public void ActionRegistry_Search_FiltersOutDisabledActions()
    {
        var registry = new ActionRegistry();
        bool isEnabled = false;

        registry.Register(new PaletteAction("cmd.dynamic", "Dynamic Command", "General", () => { }, "", null, () => isEnabled));

        var resultsBefore = registry.Search("Dynamic");
        Assert.Empty(resultsBefore);

        isEnabled = true;
        var resultsAfter = registry.Search("Dynamic");
        Assert.Single(resultsAfter);
        Assert.Equal("cmd.dynamic", resultsAfter[0].Id);
    }

    [Fact]
    public void ActionRegistry_Unregister_RemovesAction()
    {
        var registry = new ActionRegistry();
        registry.Register(new PaletteAction("cmd.temp", "Temporary", "Temp", () => { }));

        Assert.NotNull(registry.Find("cmd.temp"));
        bool removed = registry.Unregister("cmd.temp");

        Assert.True(removed);
        Assert.Null(registry.Find("cmd.temp"));
    }
}
