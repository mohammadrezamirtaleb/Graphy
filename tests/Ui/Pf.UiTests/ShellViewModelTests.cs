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
