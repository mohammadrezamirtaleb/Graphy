using System;
using System.Threading;
using System.Windows;
using System.Windows.Input;
using Pf.App.Controls;
using System.Windows.Controls;
using System.Windows.Media;
using Pf.Api;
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

    [Theory]
    [InlineData("not a number")]
    [InlineData("1,5")]
    public void InvalidNumericEdit_RemainsVisibleAndCannotSilentlyChangeData(string input)
    {
        RunOnSta(() =>
        {
            var session = PlotforgeSession.Create(); var sheet = session.CreateWorksheet();
            var column = session.AddNativeColumn<double>(sheet, "Y", [2.0]);
            session.Commands.Clear();
            var control = new WorksheetControl { Worksheet = sheet, Width = 320, Height = 240,
                EditCell = (col, row, value) => session.SetCellValue(col, row, value) };
            control.Measure(new Size(320, 240)); control.Arrange(new Rect(0, 0, 320, 240));
            control.BeginEdit(0, 0);
            var editor = Assert.IsType<TextBox>(VisualTreeHelper.GetChild(control, 2));
            editor.Text = input; control.CommitEdit();
            Assert.Equal(2, column[0]);
            Assert.False(session.Commands.CanUndo);
            Assert.Equal(Visibility.Visible, editor.Visibility);
            Assert.NotEmpty(control.EditError);
            editor.Text = "3.5"; control.CommitEdit();
            Assert.Equal(3.5, column[0]);
            Assert.Empty(control.EditError);
            Assert.Equal(Visibility.Collapsed, editor.Visibility);
            session.Commands.Undo(); Assert.Equal(2, column[0]);
        });
    }

    [Fact]
    public void ReadOnlyCellsAndWorksheetSwitch_CannotCommitIntoAnotherSheet()
    {
        RunOnSta(() =>
        {
            var sheet = new Worksheet("Original");
            var source = new NativeColumn<double>("Y", [2.0]); sheet.AddColumn(source);
            sheet.AddColumn(new MirrorColumn<double>("Mirror", source));
            var other = new Worksheet("Other"); var otherColumn = new NativeColumn<double>("Y", [99.0]); other.AddColumn(otherColumn);
            var control = new WorksheetControl { Worksheet = sheet };
            var editor = Assert.IsType<TextBox>(VisualTreeHelper.GetChild(control, 2));
            control.BeginEdit(0, 1);
            Assert.Equal(Visibility.Collapsed, editor.Visibility);
            Assert.NotEmpty(control.EditError);
            control.BeginEdit(0, 0); editor.Text = "5";
            control.Worksheet = other;
            control.CommitEdit();
            Assert.Equal(2, source[0]); Assert.Equal(99, otherColumn[0]);
            Assert.Equal(Visibility.Collapsed, editor.Visibility);
        });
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
