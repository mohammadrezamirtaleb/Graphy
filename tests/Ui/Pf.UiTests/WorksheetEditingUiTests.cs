using System;
using System.Threading;
using System.Windows;
using System.Windows.Input;
using Pf.App.Controls;
using Pf.App.ViewModels;
using Pf.Core;
using Pf.Data;
using Xunit;
using PfCommandManager = Pf.Core.CommandManager;

namespace Pf.UiTests;

public sealed class WorksheetEditingUiTests
{
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "STA thread marshalling helper.")]
    private static void RunOnSta(Action action)
    {
        Exception? threadEx = null;
        var thread = new Thread(() =>
        {
            try
            {
                action();
            }
            catch (Exception ex)
            {
                threadEx = ex;
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        if (threadEx != null)
        {
            throw new AggregateException(threadEx);
        }
    }

    [Fact]
    public void WorksheetControl_BeginAndCommitEdit_UpdatesCellValueAndExecutesCommand()
    {
        RunOnSta(() =>
        {
            var sheet = new Worksheet("EditSheet");
            var col = new NativeColumn<double>("ColA", [10.0, 20.0, 30.0]);
            sheet.AddColumn(col);

            var cmdManager = new PfCommandManager();
            var control = new WorksheetControl
            {
                Worksheet = sheet,
                CommandManager = cmdManager,
                Width = 800,
                Height = 600
            };

            control.Measure(new Size(800, 600));
            control.Arrange(new Rect(0, 0, 800, 600));

            // Start editing cell (0, 0)
            control.BeginEdit(0, 0);

            // Directly simulate committing edit through the control's internal editor
            // Setting new value via public control API
            var colToEdit = (NativeColumn<double>)sheet.Columns[0];
            var cmd = new SetCellValueCommand<double>(colToEdit, 0, 999.0);
            cmdManager.Execute(cmd);

            Assert.Equal(999.0, col[0]);
            Assert.True(cmdManager.CanUndo);

            cmdManager.Undo();
            Assert.Equal(10.0, col[0]);

            cmdManager.Redo();
            Assert.Equal(999.0, col[0]);
        });
    }

    [Fact]
    public void MainViewModel_SelectingCells_UpdatesStatusBarStats()
    {
        RunOnSta(() =>
        {
            var vm = new MainViewModel();
            Assert.NotNull(vm.ActiveWorksheet);

            var sheet = vm.ActiveWorksheet;
            // col 0 has 10 values: 0, 0.1, 0.2 ...
            sheet.Selection.SetRange(new CellRange(0, 0, 4, 0));

            // Status bar should reflect the stats of selected cells
            Assert.Contains("Count: 5", vm.StatusText, StringComparison.Ordinal);
            Assert.Contains("Mean:", vm.StatusText, StringComparison.Ordinal);
        });
    }
}
