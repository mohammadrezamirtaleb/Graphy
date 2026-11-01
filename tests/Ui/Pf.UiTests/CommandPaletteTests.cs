using System;
using Pf.App.ViewModels;
using Pf.Core;
using Xunit;

namespace Pf.UiTests;

public class CommandPaletteTests
{
    [Fact]
    public void CommandPaletteViewModel_OpenAndClose_ControlsVisibility()
    {
        var registry = new ActionRegistry();
        var palette = new CommandPaletteViewModel(registry);

        Assert.False(palette.IsOpen);

        palette.OpenCommand.Execute(null);
        Assert.True(palette.IsOpen);
        Assert.Empty(palette.SearchText);

        palette.CloseCommand.Execute(null);
        Assert.False(palette.IsOpen);
    }

    [Fact]
    public void CommandPaletteViewModel_SearchAndSelection_FiltersAndNavigates()
    {
        var registry = new ActionRegistry();
        registry.Register(new PaletteAction("a1", "Alpha One", "A", () => { }));
        registry.Register(new PaletteAction("a2", "Alpha Two", "A", () => { }));
        registry.Register(new PaletteAction("b1", "Beta One", "B", () => { }));

        var palette = new CommandPaletteViewModel(registry);
        palette.IsOpen = true;

        palette.SearchText = "Alpha";
        Assert.Equal(2, palette.FilteredActions.Count);
        Assert.Equal("a1", palette.SelectedAction?.Id);

        palette.MoveNext();
        Assert.Equal("a2", palette.SelectedAction?.Id);

        palette.MoveNext();
        Assert.Equal("a1", palette.SelectedAction?.Id); // Wraps around

        palette.MovePrevious();
        Assert.Equal("a2", palette.SelectedAction?.Id);
    }

    [Fact]
    public void CommandPaletteViewModel_ExecuteSelected_RunsActionAndClosesPalette()
    {
        var registry = new ActionRegistry();
        bool actionRan = false;
        registry.Register(new PaletteAction("act.run", "Run Important Task", "Tasks", () => actionRan = true));

        var palette = new CommandPaletteViewModel(registry);
        palette.IsOpen = true;
        palette.SearchText = "Important";

        Assert.NotNull(palette.SelectedAction);
        palette.ExecuteSelectedCommand.Execute(null);

        Assert.True(actionRan);
        Assert.False(palette.IsOpen);
    }

    [Fact]
    public void MainViewModel_RegistersCorePaletteActions()
    {
        var vm = new MainViewModel();

        Assert.NotNull(vm.Registry.Find("file.new"));
        Assert.NotNull(vm.Registry.Find("file.open"));
        Assert.NotNull(vm.Registry.Find("file.save"));
        Assert.NotNull(vm.Registry.Find("plot.line"));
        Assert.NotNull(vm.Registry.Find("analysis.linear_fit"));
        Assert.NotNull(vm.Registry.Find("tools.verify_audit"));

        // Palette search for "fit" finds analysis fitting actions
        var fitResults = vm.Registry.Search("fit");
        Assert.Contains(fitResults, a => a.Id == "analysis.linear_fit");
        Assert.Contains(fitResults, a => a.Id == "analysis.nonlinear_fit");
    }
}
