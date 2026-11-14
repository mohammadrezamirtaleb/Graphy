using System;
using System.IO;
using System.Linq;
using Pf.App.Models;
using Pf.App.ViewModels;
using Pf.Core;
using Pf.Data;
using Pf.IO;
using Xunit;

namespace Pf.UiTests;

public class ShellViewModelTests
{
    [Fact]
    public void EditUndoLabel_TracksUndoAndRedoAvailability()
    {
        var vm = new MainViewModel();
        Assert.Equal("Cannot undo", vm.UndoMenuHeader);
        var column = Assert.IsType<NativeColumn<double>>(vm.ActiveWorksheet![0]);
        vm.EditWorksheetCell(column, 0, 5);
        Assert.Equal("_Undo", vm.UndoMenuHeader);
        Assert.True(vm.UndoCommand.CanExecute(null));
        vm.UndoCommand.Execute(null);
        Assert.Equal("Cannot undo", vm.UndoMenuHeader);
        Assert.True(vm.RedoCommand.CanExecute(null));
        vm.RedoCommand.Execute(null);
        Assert.Equal("_Undo", vm.UndoMenuHeader);
    }

    [Fact]
    public void Inspector_RefreshesAcceptedValuesAfterUndoAndRedo()
    {
        var vm = new MainViewModel();
        var column = Assert.IsType<NativeColumn<double>>(vm.ActiveWorksheet![0]);
        vm.Properties.InspectObject(column);
        var units = Assert.Single(vm.Properties.Properties, item => item.Name == "Units");
        string original = column.Units;
        units.Value = "ms";
        vm.Undo();
        Assert.Equal(original, Assert.Single(vm.Properties.Properties, item => item.Name == "Units").Value);
        vm.Redo();
        Assert.Equal("ms", Assert.Single(vm.Properties.Properties, item => item.Name == "Units").Value);
    }

    [Fact]
    public void InspectorRejectedEdits_KeepAcceptedValuesAndExplainTheFailure()
    {
        var props = new PropertiesViewModel();
        var commands = new CommandManager();
        props.SetContext(commands, new Pf.Plot.FormatPainter());
        var column = new NativeColumn<double>("Y", [1.0, 2]);
        props.InspectObject(column);
        var designation = Assert.Single(props.Properties, item => item.Name == "Designation");
        designation.Value = "not-a-designation";
        Assert.Equal("Y", designation.Value);
        Assert.Equal(ColumnDesignation.Y, column.Designation);
        Assert.NotEmpty(props.ValidationMessage);
        Assert.False(commands.CanUndo);
        var rowCount = Assert.Single(props.Properties, item => item.Name == "Row Count");
        rowCount.Value = "999";
        Assert.Equal("2", rowCount.Value);
        designation.Value = "X";
        Assert.Equal(ColumnDesignation.X, column.Designation);
        Assert.Empty(props.ValidationMessage);
        commands.Undo();
        Assert.Equal(ColumnDesignation.Y, column.Designation);
    }

    [Fact]
    public void WorksheetSelection_UpdatesOnlyForTheActiveSheetAndSubscribesOnce()
    {
        var vm = new MainViewModel();
        var original = Assert.IsType<Worksheet>(vm.ActiveWorksheet);
        vm.OpenDocument(original); vm.OpenDocument(original);
        int updates = 0;
        vm.PropertyChanged += (_, change) => { if (change.PropertyName == nameof(vm.StatusText)) updates++; };
        original.Selection.SetRange(CellRange.FromSingleCell(0, 0));
        Assert.Equal(1, updates);
        var other = new Worksheet("Other"); other.AddColumn(new NativeColumn<double>("Y", [42.0]));
        vm.OpenDocument(other);
        updates = 0;
        vm.StatusText = "Current sheet"; updates = 0;
        original.Selection.SetRange(CellRange.FromSingleCell(1, 0));
        Assert.Equal(0, updates);
        Assert.Equal("Current sheet", vm.StatusText);
        other.Selection.SetRange(CellRange.FromSingleCell(0, 0));
        Assert.Equal(1, updates);
    }

    [Fact]
    public void AppSettings_RecentFiles_MaintainsOrderAndDeduplicates()
    {
        var settings = new AppSettings();
        settings.AddRecentFile(@"C:\data\file1.pfp");
        settings.AddRecentFile(@"C:\data\file2.pfp");
        settings.AddRecentFile(@"C:\data\file1.pfp");

        Assert.Equal(2, settings.RecentFiles.Count);
        Assert.Equal(@"C:\data\file1.pfp", settings.RecentFiles[0]);
        Assert.Equal(@"C:\data\file2.pfp", settings.RecentFiles[1]);
    }

    [Fact]
    public void MainViewModel_InitializesWithDefaultProjectAndPanels()
    {
        var vm = new MainViewModel();

        Assert.NotNull(vm.CurrentProject);
        Assert.Equal("UntitledProject", vm.CurrentProject.Name);
        Assert.Contains("UntitledProject", vm.WindowTitle, StringComparison.Ordinal);
        Assert.NotEmpty(vm.Explorer.RootNodes);
        Assert.NotEmpty(vm.Log.Entries);
        Assert.NotEmpty(vm.Console.OutputLines);
    }

    [Fact]
    public void MainViewModel_NewProject_ResetsStateCleanly()
    {
        var vm = new MainViewModel();
        vm.CurrentProject.Name = "ModifiedProject";

        vm.NewProjectCommand.Execute(null);

        Assert.Equal("UntitledProject", vm.CurrentProject.Name);
        Assert.Empty(vm.Documents);
        Assert.Equal("Created new project.", vm.StatusText);
    }

    [Fact]
    public void MainViewModel_OpenProjectFile_LoadsProjectSuccessfully()
    {
        string tempFile = Path.Combine(Path.GetTempPath(), $"shell_test_{Guid.NewGuid():N}.pfp");
        try
        {
            var project = new Project("Experiment_42");
            var folder = project.RootFolder.AddFolder("Spectra");
            var wb = new Workbook("Scan1");
            var sheet = wb["Sheet1"];
            sheet.AddColumn(new NativeColumn<double>("Wavelength", [400.0, 500.0, 600.0]));
            folder.AddItem(wb);
            ProjectStorage.Save(project, tempFile);

            var vm = new MainViewModel();
            vm.OpenProjectFile(tempFile);

            Assert.Equal("Experiment_42", vm.CurrentProject.Name);
            Assert.Contains("Experiment_42", vm.WindowTitle, StringComparison.Ordinal);
            Assert.Contains(tempFile, vm.RecentFiles);
        }
        finally
        {
            if (File.Exists(tempFile)) File.Delete(tempFile);
        }
    }

    [Fact]
    public void MainViewModel_ReopeningCurrentFileWithSave_LoadsTheNewlySavedVersion()
    {
        string path = Path.Combine(Path.GetTempPath(), $"graphy-reopen-{Guid.NewGuid():N}.pfp");
        try
        {
            var vm = new MainViewModel();
            Assert.True(vm.SaveProjectFile(path));
            var sheet = Assert.IsType<Worksheet>(vm.ActiveWorksheet);
            var column = Assert.IsType<NativeColumn<double>>(sheet.Columns[0]);
            vm.EditWorksheetCell(column, 0, 123);
            vm.AskAboutUnsavedProject = () => UnsavedProjectDecision.Save;

            vm.OpenProjectFile(path);

            var reopened = Assert.IsType<Worksheet>(vm.ActiveWorksheet);
            Assert.NotSame(sheet, reopened);
            Assert.Equal(123, Assert.IsType<NativeColumn<double>>(reopened.Columns[0])[0]);
            Assert.DoesNotContain(" *", vm.WindowTitle, StringComparison.Ordinal);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void MainViewModel_DroppingColumns_CreatesAndAppendsUndoablePlots()
    {
        var vm = new MainViewModel();
        var sheet = Assert.IsType<Worksheet>(vm.ActiveWorksheet);
        var column = Assert.IsType<NativeColumn<double>>(sheet.Columns[0]);
        vm.EditWorksheetCell(column, 0, 123);
        vm.HandleColumnDropped(column);
        var graph = Assert.IsType<Pf.Plot.GraphModel>(vm.ActiveGraph);
        Assert.Single(graph.Series);

        vm.HandleColumnDropped(column);
        Assert.Equal(2, graph.Series.Count);
        vm.Undo();
        Assert.Single(graph.Series);
        vm.Undo();
        Assert.Null(vm.ActiveGraph);
        Assert.Null(graph.Parent);

        vm.Redo();
        vm.Redo();
        Assert.NotNull(graph.Parent);
        Assert.Equal(2, graph.Series.Count);
    }

    [Fact]
    public void MainViewModel_ToggleTheme_TogglesAndPersistsTheme()
    {
        var vm = new MainViewModel();
        string initialTheme = vm.Settings.Theme;

        vm.ToggleThemeCommand.Execute(null);
        Assert.NotEqual(initialTheme, vm.Settings.Theme);

        vm.ToggleThemeCommand.Execute(null);
        Assert.Equal(initialTheme, vm.Settings.Theme);
    }

    [Fact]
    public void MainViewModel_ResetLayout_FiresEvent()
    {
        var vm = new MainViewModel();
        bool eventFired = false;
        vm.RequestResetLayout += (s, e) => eventFired = true;

        vm.ResetLayoutCommand.Execute(null);

        Assert.True(eventFired);
        Assert.Equal("Window layout reset to default.", vm.StatusText);
    }

    [Fact]
    public void PropertiesViewModel_InspectsColumnAndWorksheetCorrectly()
    {
        var props = new PropertiesViewModel();

        var col = new NativeColumn<double>("Signal", 100)
        {
            Units = "mV",
            LongName = "Filtered Signal"
        };

        props.InspectObject(col);

        Assert.Equal("NativeColumn`1: Signal", props.TargetObjectName);
        Assert.Contains(props.Properties, p => p.Name == "Units" && p.Value == "mV");
        Assert.Contains(props.Properties, p => p.Name == "Long Name" && p.Value == "Filtered Signal");
        Assert.Contains(props.Properties, p => p.Name == "Row Count" && p.Value == "100");
    }

    [Fact]
    public void ConsoleViewModel_ExecutesHelpAndExpressions()
    {
        var console = new ConsoleViewModel();

        console.InputCommand = "help";
        console.ExecuteCommand.Execute(null);

        Assert.Contains(console.OutputLines, l => l.Contains("Available commands", StringComparison.Ordinal));

        console.InputCommand = "2 + 2";
        console.ExecuteCommand.Execute(null);

        Assert.Contains(console.OutputLines, l => l.Contains("Evaluated: '2 + 2'", StringComparison.Ordinal));
        Assert.Empty(console.InputCommand);
    }
}
