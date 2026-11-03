using System;
using System.Diagnostics;
using System.Globalization;
using System.Threading;
using System.Windows;
using System.Windows.Input;
using Pf.App.Controls;
using Pf.App.Views;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Pf.Data;
using Xunit;

namespace Pf.UiTests;

public sealed class WorksheetControlTests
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
    public void RoutedEditCommands_SelectWorksheetCellsAndRespectEditingState()
    {
        RunOnSta(() =>
        {
            var sheet = new Worksheet("Data");
            sheet.AddColumn(new NativeColumn<double>("Y", [1, 2, 3]));
            var control = new WorksheetControl { Worksheet = sheet };
            Assert.False(ApplicationCommands.Copy.CanExecute(null, control));
            Assert.True(ApplicationCommands.SelectAll.CanExecute(null, control));
            ApplicationCommands.SelectAll.Execute(null, control);
            Assert.True(sheet.Selection.Contains(2, 0));
            Assert.True(ApplicationCommands.Copy.CanExecute(null, control));
            control.BeginEdit(0, 0);
            Assert.False(ApplicationCommands.Copy.CanExecute(null, control));
            control.CancelEdit();
            Assert.True(ApplicationCommands.Copy.CanExecute(null, control));
        });
    }

    [Fact]
    public void WorksheetDisplay_ShortensFloatingPointNoiseWithoutChangingEditOrCopyPrecision()
    {
        RunOnSta(() =>
        {
            var column = new NativeColumn<double>("Signal", [0.1 + 0.2]);
            string fullPrecision = column.GetFormattedValue(0);
            Assert.Equal("0.3", WorksheetControl.FormatDisplayValue(column, 0));
            Assert.NotEqual("0.3", fullPrecision);
            Assert.Equal(fullPrecision, column.GetFormattedValue(0));
            Assert.Equal(string.Empty, WorksheetControl.FormatDisplayValue(column, 1));
            var sheet = new Worksheet("Data"); sheet.AddColumn(column);
            var control = new WorksheetControl { Worksheet = sheet, Width = 320, Height = 240 };
            control.Measure(new Size(320, 240)); control.Arrange(new Rect(0, 0, 320, 240));
            control.BeginEdit(0, 0);
            var editor = Assert.IsType<System.Windows.Controls.TextBox>(VisualTreeHelper.GetChild(control, 2));
            Assert.Equal(fullPrecision, editor.Text);
        });
    }

    [Fact]
    public void WorksheetSurface_FollowsPaletteChangesWithoutRecreatingTheControl()
    {
        RunOnSta(() =>
        {
            var control = new WorksheetControl { Width = 320, Height = 240 };
            control.Resources.MergedDictionaries.Add(new ResourceDictionary
            { Source = new Uri("/Pf.App;component/Views/StudioStyles.xaml", UriKind.Relative) });
            ReadOnlySpan<bool> modes = [false, true, false];
            foreach (bool dark in modes)
            {
                StudioTheme.Apply(control.Resources, dark);
                control.Measure(new Size(320, 240));
                control.Arrange(new Rect(0, 0, 320, 240));
                control.UpdateLayout();
                var image = new RenderTargetBitmap(320, 240, 96, 96, PixelFormats.Pbgra32);
                image.Render(control);
                byte[] pixel = new byte[4];
                image.CopyPixels(new Int32Rect(100, 100, 1, 1), pixel, 4, 0);
                var expected = ((SolidColorBrush)control.FindResource("StudioPanel")).Color;
                Assert.Equal(expected.R, pixel[2]);
                Assert.Equal(expected.G, pixel[1]);
                Assert.Equal(expected.B, pixel[0]);
            }
        });
    }

    [Fact]
    public void WorksheetControl_InitializesAndBindsWorksheet_OnStaThread()
    {
        RunOnSta(() =>
        {
            var sheet = new Worksheet("TestSheet");
            sheet.AddColumn(new NativeColumn<double>("Col1", [1.0, 2.0, 3.0])
            {
                LongName = "Signal",
                Units = "mV",
                Designation = ColumnDesignation.Y
            });

            var control = new WorksheetControl
            {
                Worksheet = sheet,
                Width = 800,
                Height = 600
            };

            control.Measure(new Size(800, 600));
            control.Arrange(new Rect(0, 0, 800, 600));

            Assert.NotNull(control.Worksheet);
            Assert.Equal(sheet, control.Worksheet);
            Assert.Equal(1, control.Worksheet.ColumnCount);
            Assert.Equal(3, control.Worksheet.RowCount);
        });
    }

    [Fact]
    public void WorksheetControl_SelectionState_CanSelectColumnsRowsAndRanges()
    {
        var sheet = new Worksheet("SheetSel");
        sheet.AddColumn(new NativeColumn<double>("A", [1.0, 2.0, 3.0, 4.0]));
        sheet.AddColumn(new NativeColumn<double>("B", [10.0, 20.0, 30.0, 40.0]));
        sheet.AddColumn(new NativeColumn<double>("C", [100.0, 200.0, 300.0, 400.0]));

        // Single cell selection
        sheet.Selection.SetRange(CellRange.FromSingleCell(1, 1));
        Assert.Single(sheet.Selection.Ranges);
        Assert.True(sheet.Selection.Contains(1, 1));
        Assert.False(sheet.Selection.Contains(0, 0));

        // Full Column selection
        var colRange = CellRange.FromColumns(0, 0, sheet.RowCount);
        sheet.Selection.SetRange(colRange);
        Assert.True(sheet.Selection.Contains(0, 0));
        Assert.True(sheet.Selection.Contains(3, 0));
        Assert.False(sheet.Selection.Contains(0, 1));

        // Disjoint Column selection (Col 0 and Col 2)
        sheet.Selection.AddRange(CellRange.FromColumns(2, 2, sheet.RowCount));
        Assert.Equal(2, sheet.Selection.Ranges.Count);
        Assert.True(sheet.Selection.Contains(2, 0));
        Assert.True(sheet.Selection.Contains(2, 2));
        Assert.False(sheet.Selection.Contains(2, 1));

        // Full Row selection
        sheet.Selection.SetRange(CellRange.FromRows(2, 2, sheet.ColumnCount));
        Assert.True(sheet.Selection.Contains(2, 0));
        Assert.True(sheet.Selection.Contains(2, 1));
        Assert.True(sheet.Selection.Contains(2, 2));
        Assert.False(sheet.Selection.Contains(1, 0));
    }

    [Fact]
    public void Worksheet_FiveMillionRows_SmoothScrolling_MeetsSectionNineBudget()
    {
        // 5 Million rows x 10 columns
        const int rowCount = 5_000_000;
        const int colCount = 10;

        var sheet = new Worksheet("BigSheet");
        for (int c = 0; c < colCount; c++)
        {
            var data = new double[rowCount];
            data[0] = c;
            data[^1] = c + 100;
            sheet.AddColumn(new NativeColumn<double>($"Col_{c}", data)
            {
                LongName = $"Measurement {c}",
                Units = "a.u."
            });
        }

        var viewport = new VirtualGridViewport
        {
            RowHeight = 24.0,
            ColumnWidth = 80.0
        };

        const double viewportWidth = 1920.0;
        const double viewportHeight = 1080.0;
        const int frames = 500;

        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();

        int gen2Before = GC.CollectionCount(2);
        var sw = Stopwatch.StartNew();

        int cellVisits = 0;
        for (int f = 0; f < frames; f++)
        {
            double scrollY = f * 200.0 * viewport.RowHeight;
            viewport.QueryViewportCells(0, scrollY, viewportWidth, viewportHeight, rowCount, colCount, (r, c) =>
            {
                string val = sheet.Columns[c].GetFormattedValue(r);
                if (!string.IsNullOrEmpty(val)) cellVisits++;
            });
        }

        sw.Stop();
        int gen2After = GC.CollectionCount(2);

        double totalMs = sw.Elapsed.TotalMilliseconds;
        double msPerFrame = totalMs / frames;
        double fps = 1000.0 / msPerFrame;

        // Section 9 budget: scroll 5M-row worksheet >= 60 fps with 0 Gen-2 GCs
        Assert.True(fps >= 60.0, $"Scroll performance was {fps:F1} FPS ({msPerFrame:F3} ms/frame), below 60 FPS budget.");
        Assert.Equal(0, gen2After - gen2Before);
        Assert.True(cellVisits > 0);
    }
}
