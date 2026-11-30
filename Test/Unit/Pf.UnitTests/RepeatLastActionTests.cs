using System;
using System.Collections.Generic;
using Pf.Api;
using Pf.Core;
using Pf.Data;
using Pf.Plot;
using Xunit;

namespace Pf.UnitTests;

public class RepeatLastActionTests
{
    [Fact]
    public void Repeat_SetColumnDesignation_RepeatsOnNewTarget()
    {
        var cmdManager = new CommandManager();
        var colA = new NativeColumn<double>("A", 10) { Designation = ColumnDesignation.Y };
        var colB = new NativeColumn<double>("B", 10) { Designation = ColumnDesignation.Y };

        var cmd = new SetColumnDesignationCommand(colA, ColumnDesignation.X);
        cmdManager.Execute(cmd);
        Assert.Equal(ColumnDesignation.X, colA.Designation);

        // Repeat last action targeting colB
        var repeated = cmdManager.RepeatLastAction(colB);
        Assert.NotNull(repeated);
        Assert.Equal(ColumnDesignation.X, colB.Designation);
    }

    [Fact]
    public void Repeat_SetColumnDesignation_RepeatsOnMultipleTargets()
    {
        var cmdManager = new CommandManager();
        var colA = new NativeColumn<double>("A", 10) { Designation = ColumnDesignation.Y };
        var colB = new NativeColumn<double>("B", 10) { Designation = ColumnDesignation.Y };
        var colC = new NativeColumn<double>("C", 10) { Designation = ColumnDesignation.Y };

        cmdManager.Execute(new SetColumnDesignationCommand(colA, ColumnDesignation.Z));
        Assert.Equal(ColumnDesignation.Z, colA.Designation);

        var repeated = cmdManager.RepeatLastAction(new List<ColumnBase> { colB, colC });
        Assert.NotNull(repeated);
        Assert.Equal(ColumnDesignation.Z, colB.Designation);
        Assert.Equal(ColumnDesignation.Z, colC.Designation);
    }

    [Fact]
    public void Repeat_FillSeries_RepeatsOnAnotherColumn()
    {
        var cmdManager = new CommandManager();
        var colA = new NativeColumn<double>("A", 5);
        var colB = new NativeColumn<double>("B", 5);

        cmdManager.Execute(new FillSeriesCommand(colA, 0, 4, startVal: 10.0, step: 2.5));
        Assert.Equal(10.0, colA[0]);
        Assert.Equal(12.5, colA[1]);
        Assert.Equal(20.0, colA[4]);

        var repeated = cmdManager.RepeatLastAction(colB);
        Assert.NotNull(repeated);
        Assert.Equal(10.0, colB[0]);
        Assert.Equal(12.5, colB[1]);
        Assert.Equal(20.0, colB[4]);
    }

    [Fact]
    public void Repeat_MaskRows_RepeatsOnAnotherWorksheet()
    {
        var cmdManager = new CommandManager();
        var ws1 = new Worksheet("Sheet1");
        var c1 = new NativeColumn<double>("C1", 10);
        ws1.AddColumn(c1);

        var ws2 = new Worksheet("Sheet2");
        var c2 = new NativeColumn<double>("C2", 10);
        ws2.AddColumn(c2);

        cmdManager.Execute(new MaskRowsCommand(ws1, [1, 3], mask: true));
        Assert.True(c1.Mask.IsMasked(1));
        Assert.True(c1.Mask.IsMasked(3));

        var repeated = cmdManager.RepeatLastAction(ws2);
        Assert.NotNull(repeated);
        Assert.True(c2.Mask.IsMasked(1));
        Assert.True(c2.Mask.IsMasked(3));
    }

    [Fact]
    public void Repeat_SortWorksheet_RepeatsOnAnotherWorksheet()
    {
        var cmdManager = new CommandManager();
        var ws1 = new Worksheet("Sheet1");
        var col1 = new NativeColumn<double>("X", [5.0, 1.0, 3.0]);
        ws1.AddColumn(col1);

        var ws2 = new Worksheet("Sheet2");
        var col2 = new NativeColumn<double>("X", [100.0, 20.0, 50.0]);
        ws2.AddColumn(col2);

        cmdManager.Execute(new SortWorksheetCommand(ws1, [(0, true)]));
        Assert.Equal(1.0, col1[0]);
        Assert.Equal(3.0, col1[1]);
        Assert.Equal(5.0, col1[2]);

        var repeated = cmdManager.RepeatLastAction(ws2);
        Assert.NotNull(repeated);
        Assert.Equal(20.0, col2[0]);
        Assert.Equal(50.0, col2[1]);
        Assert.Equal(100.0, col2[2]);
    }

    [Fact]
    public void Repeat_Transpose_RepeatsOnAnotherWorksheet()
    {
        var cmdManager = new CommandManager();
        var ws1 = new Worksheet("Sheet1");
        ws1.AddColumn(new NativeColumn<double>("A", [1, 2]));
        ws1.AddColumn(new NativeColumn<double>("B", [3, 4]));

        var ws2 = new Worksheet("Sheet2");
        ws2.AddColumn(new NativeColumn<double>("A", [10, 20]));
        ws2.AddColumn(new NativeColumn<double>("B", [30, 40]));

        cmdManager.Execute(new TransposeWorksheetCommand(ws1));
        Assert.Equal(2, ws1.ColumnCount);
        Assert.Equal(2, ws1.RowCount);

        var repeated = cmdManager.RepeatLastAction(ws2);
        Assert.NotNull(repeated);
        Assert.Equal(2, ws2.ColumnCount);
        Assert.Equal(2, ws2.RowCount);
        Assert.Equal(10, ((NativeColumn<double>)ws2.Columns[0])[0]);
        Assert.Equal(30, ((NativeColumn<double>)ws2.Columns[0])[1]);
    }

    [Fact]
    public void Repeat_SetCellValue_RepeatsOnAnotherCell()
    {
        var cmdManager = new CommandManager();
        var colA = new NativeColumn<double>("A", 5);
        var colB = new NativeColumn<double>("B", 5);

        cmdManager.Execute(new SetCellValueCommand<double>(colA, 1, 99.5));
        Assert.Equal(99.5, colA[1]);

        var repeated = cmdManager.RepeatLastAction((colB, 3));
        Assert.NotNull(repeated);
        Assert.Equal(99.5, colB[3]);
    }

    [Fact]
    public void Repeat_ZoomAxesRange_RepeatsOnAnotherGraph()
    {
        var cmdManager = new CommandManager();
        var g1 = new GraphModel("G1");
        var g2 = new GraphModel("G2");

        var zoomCmd = new ZoomAxesRangeCommand(g1, 0, 10, 0, 10, 2, 8, 3, 7);
        cmdManager.Execute(zoomCmd);
        Assert.Equal(2.0, g1.BottomAxis.Scale.Min);
        Assert.Equal(8.0, g1.BottomAxis.Scale.Max);

        var repeated = cmdManager.RepeatLastAction(g2);
        Assert.NotNull(repeated);
        Assert.Equal(2.0, g2.BottomAxis.Scale.Min);
        Assert.Equal(8.0, g2.BottomAxis.Scale.Max);
        Assert.Equal(3.0, g2.LeftAxis.Scale.Min);
        Assert.Equal(7.0, g2.LeftAxis.Scale.Max);
    }

    [Fact]
    public void Repeat_MacroCommand_RepeatsAllChildCommands()
    {
        var cmdManager = new CommandManager();
        var colA = new NativeColumn<double>("A", 5) { Designation = ColumnDesignation.Y };
        var colB = new NativeColumn<double>("B", 5) { Designation = ColumnDesignation.Y };

        cmdManager.BeginMacro("Batch operation");
        cmdManager.Execute(new SetColumnDesignationCommand(colA, ColumnDesignation.X));
        cmdManager.Execute(new FillSeriesCommand(colA, 0, 4, 1.0, 1.0));
        cmdManager.EndMacro();

        Assert.Equal(ColumnDesignation.X, colA.Designation);
        Assert.Equal(1.0, colA[0]);
        Assert.Equal(5.0, colA[4]);

        var repeated = cmdManager.RepeatLastAction(colB);
        Assert.NotNull(repeated);
        Assert.Equal(ColumnDesignation.X, colB.Designation);
        Assert.Equal(1.0, colB[0]);
        Assert.Equal(5.0, colB[4]);
    }

    [Fact]
    public void Repeat_ApiParity_PlotforgeSession_RecordsAuditLog()
    {
        var session = new PlotforgeSession();
        var ws = new Worksheet("Data");
        var col1 = new NativeColumn<double>("C1", 10) { Designation = ColumnDesignation.Y };
        var col2 = new NativeColumn<double>("C2", 10) { Designation = ColumnDesignation.Y };
        ws.AddColumn(col1);
        ws.AddColumn(col2);

        session.Commands.Execute(new SetColumnDesignationCommand(col1, ColumnDesignation.YError));
        Assert.Equal(ColumnDesignation.YError, col1.Designation);

        var repeated = session.RepeatLastAction(col2);
        Assert.NotNull(repeated);
        Assert.Equal(ColumnDesignation.YError, col2.Designation);

        var verification = session.VerifyAuditLog();
        Assert.True(verification.IsValid);
        Assert.Contains(session.Audit.Entries, e => e.ActionDescription == "RepeatLastAction");
    }
}
