using System;
using System.Collections.Generic;
using System.Globalization;
using Pf.Api;
using Pf.Core;
using Pf.Data;
using Xunit;

namespace Pf.UnitTests;

public sealed class WorksheetEditingTests
{
    [Fact]
    public void SetColumnDesignationCommand_SetsAndRestoresDesignation()
    {
        var col = new NativeColumn<double>("Signal", 5) { Designation = ColumnDesignation.Y };
        var cmd = new SetColumnDesignationCommand(col, ColumnDesignation.X);

        cmd.Do();
        Assert.Equal(ColumnDesignation.X, col.Designation);

        cmd.Undo();
        Assert.Equal(ColumnDesignation.Y, col.Designation);
    }

    [Fact]
    public void MaskRowsCommand_MasksAndRestoresSelectedRows()
    {
        var sheet = new Worksheet("MaskSheet");
        var col1 = new NativeColumn<double>("Col1", 5);
        var col2 = new NativeColumn<double>("Col2", 5);
        sheet.AddColumn(col1);
        sheet.AddColumn(col2);

        var cmd = new MaskRowsCommand(sheet, [1, 3], true);
        cmd.Do();

        Assert.True(col1.Mask.IsMasked(1));
        Assert.True(col1.Mask.IsMasked(3));
        Assert.False(col1.Mask.IsMasked(0));
        Assert.True(col2.Mask.IsMasked(1));
        Assert.True(col2.Mask.IsMasked(3));

        cmd.Undo();
        Assert.False(col1.Mask.IsMasked(1));
        Assert.False(col1.Mask.IsMasked(3));
        Assert.False(col2.Mask.IsMasked(1));
    }

    [Fact]
    public void FillSeriesCommand_FillsAndRestoresLinearProgression()
    {
        var col = new NativeColumn<double>("Series", 5);
        var cmd = new FillSeriesCommand(col, 0, 4, 10.0, 2.5);

        cmd.Do();
        Assert.Equal(10.0, col[0]);
        Assert.Equal(12.5, col[1]);
        Assert.Equal(15.0, col[2]);
        Assert.Equal(17.5, col[3]);
        Assert.Equal(20.0, col[4]);

        cmd.Undo();
        for (int i = 0; i < 5; i++)
        {
            Assert.Equal(0.0, col[i]);
        }
    }

    [Fact]
    public void SortWorksheetCommand_SortsMultiKeyAndRestoresOriginalOrder()
    {
        var sheet = new Worksheet("SortSheet");
        // Col A (Group): 2, 1, 2, 1
        // Col B (Value): 30, 20, 10, 40
        var colA = new NativeColumn<double>("Group", [2.0, 1.0, 2.0, 1.0]);
        var colB = new NativeColumn<double>("Value", [30.0, 20.0, 10.0, 40.0]);
        sheet.AddColumn(colA);
        sheet.AddColumn(colB);

        // Sort by Group ASC, then Value ASC
        var sortKeys = new List<(int ColumnIndex, bool Ascending)>
        {
            (0, true),
            (1, true)
        };

        var cmd = new SortWorksheetCommand(sheet, sortKeys);
        cmd.Do();

        // Expected sorted order:
        // Row 0: Group 1, Value 20
        // Row 1: Group 1, Value 40
        // Row 2: Group 2, Value 10
        // Row 3: Group 2, Value 30
        Assert.Equal(1.0, colA[0]);
        Assert.Equal(20.0, colB[0]);
        Assert.Equal(1.0, colA[1]);
        Assert.Equal(40.0, colB[1]);
        Assert.Equal(2.0, colA[2]);
        Assert.Equal(10.0, colB[2]);
        Assert.Equal(2.0, colA[3]);
        Assert.Equal(30.0, colB[3]);

        cmd.Undo();
        // Restored to original: [2, 1, 2, 1] and [30, 20, 10, 40]
        Assert.Equal(2.0, colA[0]);
        Assert.Equal(30.0, colB[0]);
        Assert.Equal(1.0, colA[1]);
        Assert.Equal(20.0, colB[1]);
    }

    [Fact]
    public void TransposeWorksheetCommand_FlipsRowsAndColumns()
    {
        var sheet = new Worksheet("TransSheet");
        // 2 cols, 3 rows:
        // C1: 1, 2, 3
        // C2: 10, 20, 30
        sheet.AddColumn(new NativeColumn<double>("C1", [1.0, 2.0, 3.0]));
        sheet.AddColumn(new NativeColumn<double>("C2", [10.0, 20.0, 30.0]));

        var cmd = new TransposeWorksheetCommand(sheet);
        cmd.Do();

        // After transpose: 3 cols, 2 rows:
        // T_1: 1, 10
        // T_2: 2, 20
        // T_3: 3, 30
        Assert.Equal(3, sheet.ColumnCount);
        Assert.Equal(2, sheet.RowCount);
        Assert.Equal("1", sheet.Columns[0].GetFormattedValue(0));
        Assert.Equal("10", sheet.Columns[0].GetFormattedValue(1));
        Assert.Equal("3", sheet.Columns[2].GetFormattedValue(0));
        Assert.Equal("30", sheet.Columns[2].GetFormattedValue(1));

        cmd.Undo();
        Assert.Equal(2, sheet.ColumnCount);
        Assert.Equal(3, sheet.RowCount);
        Assert.Equal("C1", sheet.Columns[0].Name);
        Assert.Equal("C2", sheet.Columns[1].Name);
    }

    [Fact]
    public void PasteClipboardCommand_ParsesTsvAndExpandsColumns()
    {
        var sheet = new Worksheet("PasteSheet");
        sheet.AddColumn(new NativeColumn<double>("InitCol", 2));

        string tsv = "1.5\t2.5\r\n3.5\t4.5\r\n5.5\t6.5";
        var cmd = new PasteClipboardCommand(sheet, 0, 0, tsv);
        cmd.Do();

        Assert.Equal(2, sheet.ColumnCount);
        Assert.Equal(1.5, ((NativeColumn<double>)sheet.Columns[0])[0]);
        Assert.Equal(2.5, ((NativeColumn<double>)sheet.Columns[1])[0]);
        Assert.Equal(5.5, ((NativeColumn<double>)sheet.Columns[0])[2]);
        Assert.Equal(6.5, ((NativeColumn<double>)sheet.Columns[1])[2]);

        cmd.Undo();
        // Restored
        Assert.Equal(1, sheet.ColumnCount);
        Assert.Equal(0.0, ((NativeColumn<double>)sheet.Columns[0])[0]);
    }

    [Fact]
    public void PasteClipboard_RejectsInvalidNumbersAndTypedTargetsBeforeEditing()
    {
        var sheet = new Worksheet("PasteSheet");
        var data = new NativeColumn<double>("Values", [42.0]);
        sheet.AddColumn(data);
        Assert.Throws<ArgumentException>(() => new PasteClipboardCommand(sheet, 0, 0, "5\t1,5").Do());
        Assert.Equal(42, data[0]);
        Assert.Single(sheet.Columns);

        sheet.AddColumn(new NativeColumn<long>("Integer ID", [99L]));
        Assert.Throws<InvalidOperationException>(() => new PasteClipboardCommand(sheet, 0, 0, "5\t6\n7\t8").Do());
        Assert.Equal(42, data[0]);
        Assert.Equal(1, data.RowCount);
    }

    [Fact]
    public void PasteClipboard_PreservesEmptyRowsAndCanBeRedone()
    {
        var sheet = new Worksheet("PasteSheet");
        var data = new NativeColumn<double>("Col_2", [42.0]);
        sheet.AddColumn(data);
        var command = new PasteClipboardCommand(sheet, 0, 0, "1\t2\n\n3\t4\n");
        command.Do();
        Assert.Equal(3, sheet.RowCount);
        Assert.True(double.IsNaN(data[1]));
        Assert.Equal(3, data[2]);
        Assert.Equal("Col_3", sheet[1].Name);
        command.Undo();
        Assert.Equal(1, data.RowCount);
        Assert.Equal(42, data[0]);
        command.Do();
        Assert.Equal(4, Assert.IsType<NativeColumn<double>>(sheet[1])[2]);
        command.Undo();
        Assert.Single(sheet.Columns);
    }

    [Fact]
    public void WorksheetStatistics_ComputesAccurateSummaryStats()
    {
        var sheet = new Worksheet("StatsSheet");
        // Values: 10, 20, 30, 40, 50
        sheet.AddColumn(new NativeColumn<double>("Data", [10.0, 20.0, 30.0, 40.0, 50.0]));

        // Select rows 0..4
        sheet.Selection.SetRange(new CellRange(0, 0, 4, 0));

        var stats = WorksheetStatistics.ComputeStats(sheet, sheet.Selection);
        Assert.Equal(5, stats.Count);
        Assert.Equal(150.0, stats.Sum);
        Assert.Equal(30.0, stats.Mean);
        Assert.Equal(10.0, stats.Min);
        Assert.Equal(50.0, stats.Max);
        // StdDev of [10, 20, 30, 40, 50] with N-1 = Math.Sqrt(250) ~ 15.811388
        Assert.Equal(15.811388, stats.StdDev, 4);

        string statusStr = stats.ToStatusString();
        Assert.Contains("Count: 5", statusStr, StringComparison.Ordinal);
        Assert.Contains("Sum: 150", statusStr, StringComparison.Ordinal);
        Assert.Contains("Mean: 30", statusStr, StringComparison.Ordinal);
    }

    [Fact]
    public void PlotforgeSession_ApiEditingParity_WorksCorrectly()
    {
        var session = PlotforgeSession.Create("ApiEditTest");
        var wb = session.AddWorkbook("Book1");
        var sheet = wb.Sheets[0];
        var col = session.AddNativeColumn(sheet, "X", [1.0, 2.0, 3.0]);

        session.SetColumnDesignation(col, ColumnDesignation.X);
        Assert.Equal(ColumnDesignation.X, col.Designation);

        session.FillSeries(col, 0, 2, 100.0, 10.0);
        Assert.Equal(100.0, col[0]);
        Assert.Equal(110.0, col[1]);
        Assert.Equal(120.0, col[2]);

        session.Undo();
        Assert.Equal(1.0, col[0]);

        session.Redo();
        Assert.Equal(100.0, col[0]);

        var verification = session.VerifyAuditLog();
        Assert.True(verification.IsValid);
    }
}
