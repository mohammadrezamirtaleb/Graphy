using System;
using System.Globalization;
using Pf.App.ViewModels;
using Pf.Data;

namespace Pf.UiTests;

public sealed class ConsoleExecutionTests
{
    [Fact]
    public void Expressions_ReturnComputedValuesWithoutChangingHistory()
    {
        var vm = new MainViewModel();
        Run(vm, "2 + 3 * 4");
        Assert.Equal("14", vm.Console.OutputLines[^1]);
        Assert.False(vm.Commands.CanUndo);
    }

    [Theory]
    [InlineData("session.DeleteEverything()")]
    [InlineData("set Y 0 42")]
    [InlineData("set Y 1000 42")]
    [InlineData("set Missing 1 42")]
    [InlineData("set Y 1 sqrt(-1)")]
    [InlineData("set Y 1 7; set Y 2 9")]
    public void InvalidCommands_ReportErrorsWithoutMutatingData(string command)
    {
        var vm = new MainViewModel();
        var column = Assert.IsType<NativeColumn<double>>(vm.ActiveWorksheet!["Y"]);
        double before = column[0];
        Run(vm, command);
        Assert.StartsWith("Error:", vm.Console.OutputLines[^1], StringComparison.Ordinal);
        Assert.Equal(before, column[0]);
        Assert.False(vm.Commands.CanUndo);
    }

    [Fact]
    public void CellEdits_UseSharedHistoryAuditAndCurrentProject()
    {
        var vm = new MainViewModel();
        var original = Assert.IsType<NativeColumn<double>>(vm.ActiveWorksheet!["Y"]);
        double before = original[0];
        Run(vm, "set Y 1 7.5");
        Assert.Equal(7.5, original[0]);
        Assert.Single(vm.Commands.UndoHistory);
        Assert.True(vm.Audit.Verify().IsValid);
        Assert.Contains(" *", vm.WindowTitle, StringComparison.Ordinal);
        vm.Undo();
        Assert.Equal(before, original[0]);
        Run(vm, "redo");
        Assert.Equal(7.5, original[0]);
        Run(vm, "undo");
        Assert.Equal(before, original[0]);
        vm.NewProject();
        Run(vm, "set Y 1 18");
        Assert.Equal(18, Assert.IsType<NativeColumn<double>>(vm.ActiveWorksheet!["Y"])[0]);
        Assert.Equal(before, original[0]);
    }

    [Fact]
    public void QuotedColumnAndInvariantNumbers_WorkUnderFrenchCulture()
    {
        var previous = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
            var vm = new MainViewModel();
            var column = Assert.IsType<NativeColumn<double>>(vm.ActiveWorksheet!["Y"]);
            column.Name = "Signal Y";
            Run(vm, "set \"Signal Y\" 1 1.25 + 2.5");
            Assert.Equal(3.75, column[0]);
            Run(vm, "3.75");
            Assert.Equal("3.75", vm.Console.OutputLines[^1]);
        }
        finally { CultureInfo.CurrentCulture = previous; }
    }

    [Fact]
    public void Clear_RemovesConsoleOutputWithoutChangingProjectHistory()
    {
        var vm = new MainViewModel();
        Run(vm, "set Y 1 5");
        Run(vm, "clear");
        Assert.Empty(vm.Console.OutputLines);
        Assert.Single(vm.Commands.UndoHistory);
    }

    private static void Run(MainViewModel vm, string input)
    {
        vm.Console.InputCommand = input;
        vm.Console.ExecuteCommand.Execute(null);
        Assert.Empty(vm.Console.InputCommand);
    }
}
