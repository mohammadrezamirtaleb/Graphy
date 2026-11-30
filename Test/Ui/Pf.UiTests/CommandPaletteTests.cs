using System;
using Pf.App.ViewModels;
using Pf.Core;
using Xunit;

namespace Pf.UiTests;

public class CommandPaletteTests
{
    [Fact]
    public void UnsavedProject_CancelAndFailedSaveKeepEditsBeforeSuccessfulSave()
    {
        var vm = new MainViewModel();
        var original = vm.CurrentProject;
        var sheet = Assert.IsType<Pf.Data.Worksheet>(vm.ActiveWorksheet);
        var data = Assert.IsType<Pf.Data.NativeColumn<double>>(sheet.Columns[0]);
        vm.EditWorksheetCell(data, 0, 42);
        Assert.Contains(" *", vm.WindowTitle, StringComparison.Ordinal);

        vm.AskAboutUnsavedProject = () => UnsavedProjectDecision.Cancel;
        vm.NewProject();
        Assert.Same(original, vm.CurrentProject);

        vm.AskAboutUnsavedProject = () => UnsavedProjectDecision.Save;
        vm.PickSavePath = () => null;
        vm.NewProject();
        Assert.Same(original, vm.CurrentProject);

        string path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"graphy-{Guid.NewGuid():N}.pfp");
        try
        {
            vm.PickSavePath = () => System.IO.Path.Combine(path, "missing.pfp");
            System.IO.File.WriteAllText(path, "Existing file");
            vm.NewProject();
            Assert.Same(original, vm.CurrentProject);
            Assert.DoesNotContain(path, vm.WindowTitle, StringComparison.Ordinal);
            Assert.Contains(" *", vm.WindowTitle, StringComparison.Ordinal);

            vm.PickSavePath = () => path;
            vm.NewProject();
            Assert.NotSame(original, vm.CurrentProject);
            var saved = Pf.IO.ProjectStorage.Load(path);
            var book = Assert.IsType<Pf.Data.Workbook>(Assert.Single(saved.RootFolder.Subfolders[0].Items));
            Assert.Equal(42, Assert.IsType<Pf.Data.NativeColumn<double>>(book.Sheets[0].Columns[0])[0]);
            Assert.DoesNotContain(" *", vm.WindowTitle, StringComparison.Ordinal);
        }
        finally { System.IO.File.Delete(path); }
    }

    [Fact]
    public void WorkspaceAndAnalysisCommands_RespectAvailableContext()
    {
        var vm = new MainViewModel();
        string? requested = null;
        vm.RequestWorkspace += (_, request) => requested = request.Workspace;
        Assert.True(vm.NavigateWorkspaceCommand.CanExecute("Data"));
        vm.NavigateWorkspaceCommand.Execute("Formula");
        Assert.Equal("Formula", requested);
        Assert.False(vm.NavigateWorkspaceCommand.CanExecute("Figure"));
        vm.NavigateWorkspaceCommand.Execute("unknown");
        Assert.Equal("Formula", requested);
        Assert.False(vm.ApplyFormulaCommand.CanExecute(null));
        vm.CurrentFormulaText = "A * 2";
        Assert.True(vm.ApplyFormulaCommand.CanExecute(null));
        Assert.True(vm.OpenAnalysisOperationCommand.CanExecute(Pf.Analysis.AnalysisOperation.OneSampleT));
        Assert.False(vm.OpenAnalysisOperationCommand.CanExecute("OneSampleT"));
        vm.ActiveWorksheet = null;
        Assert.False(vm.NavigateWorkspaceCommand.CanExecute("Data"));
        Assert.False(vm.NavigateWorkspaceCommand.CanExecute("Formula"));
        Assert.False(vm.OpenAnalysisOperationCommand.CanExecute(Pf.Analysis.AnalysisOperation.Summary));
        Assert.False(vm.OpenAnalysisCommand.CanExecute(null));
        Assert.False(vm.OpenSmartFormulaCommand.CanExecute(null));
        Assert.False(vm.ApplyFormulaCommand.CanExecute(null));
        vm.NavigateWorkspaceCommand.Execute("Start");
        Assert.Equal("Start", requested);
        Assert.False(vm.OpenElementPropertiesCommand.CanExecute(null));
        Assert.False(vm.OpenMultiPanelLayoutCommand.CanExecute(null));
        vm.OpenPaletteCommand.Execute(null);
        Assert.True(vm.Palette.IsOpen);
    }

    [Fact]
    public void FormulaBar_AppliesThroughSharedApiAndUndoRestoresValues()
    {
        var vm = new MainViewModel();
        var sheet = Assert.IsType<Pf.Data.Worksheet>(vm.ActiveWorksheet);
        string before = Pf.Data.StateHasher.ComputeWorksheetHash(sheet);
        Assert.Contains("sin", vm.FormulaSuggestions);
        vm.CurrentFormulaText = "A * 2 + 1";
        Assert.StartsWith("Preview:", vm.FormulaStatusText, StringComparison.Ordinal);
        vm.ApplyFormulaCommand.Execute(null);
        Assert.Equal("Applied successfully", vm.FormulaStatusText);
        Assert.Contains(vm.Audit.Entries, entry => entry.ActionDescription == "SetColumnFormula");
        vm.UndoCommand.Execute(null);
        Assert.Equal(before, Pf.Data.StateHasher.ComputeWorksheetHash(sheet));
    }

    [Fact]
    public void NewProject_DetachesPreviousWorksheetAndUndoHistory()
    {
        var vm = new MainViewModel();
        var previous = vm.ActiveWorksheet;
        vm.CurrentFormulaText = "A * 2"; vm.ApplyFormulaCommand.Execute(null);
        vm.NewProject();
        Assert.NotSame(previous, vm.ActiveWorksheet);
        Assert.False(vm.Commands.CanUndo);
        Assert.Empty(vm.CurrentFormulaText);
    }
    [Fact]
    public void ExecuteSelected_WhenActionBecomesUnavailable_KeepsPaletteOpen()
    {
        var registry = new ActionRegistry();
        bool available = true;
        bool ran = false;
        registry.Register(new PaletteAction("save", "Save", "File", () => ran = true,
            canExecuteFunc: () => available));
        var palette = new CommandPaletteViewModel(registry);
        palette.OpenCommand.Execute(null);

        available = false;
        palette.ExecuteSelected();

        Assert.False(ran);
        Assert.True(palette.IsOpen);
    }

    [Fact]
    public void SearchWithoutMatches_ClearsSelectionAndRecovers()
    {
        var registry = new ActionRegistry();
        registry.Register(new PaletteAction("save", "Save Project", "File", () => { }));
        var palette = new CommandPaletteViewModel(registry);
        palette.OpenCommand.Execute(null);

        palette.SearchText = "no-such-command";
        palette.MoveNext();
        palette.MovePrevious();
        palette.ExecuteSelected();

        Assert.Empty(palette.FilteredActions);
        Assert.Null(palette.SelectedAction);
        Assert.True(palette.IsOpen);

        palette.SearchText = "save";
        Assert.Equal("save", palette.SelectedAction?.Id);
    }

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
