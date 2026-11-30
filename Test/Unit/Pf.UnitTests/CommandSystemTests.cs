using System;
using System.Collections.Generic;
using FsCheck;
using FsCheck.Xunit;
using Pf.Core;
using Pf.Data;
using Xunit;

namespace Pf.UnitTests;

public class CommandSystemTests
{
    private static Worksheet CreateSampleWorksheet()
    {
        var sheet = new Worksheet("Data1");
        var colA = new NativeColumn<double>("Time", 10);
        var colB = new NativeColumn<double>("Current", 10);

        for (int i = 0; i < 10; i++)
        {
            colA[i] = i * 0.5;
            colB[i] = i * 1.25;
        }

        sheet.AddColumn(colA);
        sheet.AddColumn(colB);
        return sheet;
    }

    [Fact]
    public void Command_DoUndo_RestoresExactStateHash()
    {
        var sheet = CreateSampleWorksheet();
        var cmdManager = new CommandManager();

        string initialHash = StateHasher.ComputeWorksheetHash(sheet);

        var colB = (NativeColumn<double>)sheet["Current"];
        var editCmd = new SetCellValueCommand<double>(colB, row: 3, newValue: 999.99);

        // Execute
        cmdManager.Execute(editCmd);
        string modifiedHash = StateHasher.ComputeWorksheetHash(sheet);
        Assert.NotEqual(initialHash, modifiedHash);
        Assert.Equal(999.99, colB[3]);

        // Undo
        cmdManager.Undo();
        string restoredHash = StateHasher.ComputeWorksheetHash(sheet);
        Assert.Equal(initialHash, restoredHash);
        Assert.Equal(3 * 1.25, colB[3]);

        // Redo
        cmdManager.Redo();
        Assert.Equal(modifiedHash, StateHasher.ComputeWorksheetHash(sheet));
        Assert.Equal(999.99, colB[3]);
    }

    [Fact]
    public void Command_CellEditing_MergesSequentialEditsToSameCell()
    {
        var sheet = CreateSampleWorksheet();
        var cmdManager = new CommandManager();
        var colB = (NativeColumn<double>)sheet["Current"];

        cmdManager.Execute(new SetCellValueCommand<double>(colB, 2, 10.0));
        cmdManager.Execute(new SetCellValueCommand<double>(colB, 2, 11.0));
        cmdManager.Execute(new SetCellValueCommand<double>(colB, 2, 12.0));

        // Because edits were to the same cell, they should merge into 1 command on the undo stack
        Assert.Single(cmdManager.UndoHistory);
        Assert.Equal(12.0, colB[2]);

        cmdManager.Undo();
        Assert.Equal(2 * 1.25, colB[2]);
    }

    [Fact]
    public void Command_MacroGrouping_ExecutesAndUndoesAsSingleAtomicUnit()
    {
        var sheet = CreateSampleWorksheet();
        var cmdManager = new CommandManager();
        var colB = (NativeColumn<double>)sheet["Current"];

        string initialHash = StateHasher.ComputeWorksheetHash(sheet);

        cmdManager.BeginMacro("Normalize and Mask Outlier");
        cmdManager.Execute(new SetCellValueCommand<double>(colB, 0, 0.0));
        cmdManager.Execute(new SetCellValueCommand<double>(colB, 1, 0.1));
        cmdManager.Execute(new SetColumnMaskCommand(colB, 9, true));
        cmdManager.EndMacro();

        Assert.Single(cmdManager.UndoHistory);
        Assert.True(colB.Mask.IsMasked(9));

        cmdManager.Undo();
        Assert.Equal(initialHash, StateHasher.ComputeWorksheetHash(sheet));
        Assert.False(colB.Mask.IsMasked(9));
    }

    [Fact]
    public void Command_ToScript_GeneratesScriptStatements()
    {
        var sheet = CreateSampleWorksheet();
        var colB = (NativeColumn<double>)sheet["Current"];

        var cmd = new SetCellValueCommand<double>(colB, 4, 45.67);
        string script = cmd.ToScript();

        Assert.Equal("col(\"Current\")[4] = 45.67;", script.Trim());
    }

    [Property(MaxTest = 40)]
    public bool FsCheck_RandomCommands_DoAndUndo_PreservesExactInitialStateHash(PositiveInt rowSeed, NormalFloat valueSeed)
    {
        var sheet = CreateSampleWorksheet();
        var colA = (NativeColumn<double>)sheet["Time"];
        var cmdManager = new CommandManager();

        string initialHash = StateHasher.ComputeWorksheetHash(sheet);

        int row = rowSeed.Item % colA.RowCount;
        double newVal = double.IsNaN(valueSeed.Item) || double.IsInfinity(valueSeed.Item) ? 0.0 : valueSeed.Item;

        // Apply edits
        cmdManager.Execute(new SetCellValueCommand<double>(colA, row, newVal));
        cmdManager.Execute(new SetColumnMaskCommand(colA, row, true));

        // Revert all
        cmdManager.Undo();
        cmdManager.Undo();

        string finalHash = StateHasher.ComputeWorksheetHash(sheet);
        return string.Equals(initialHash, finalHash, StringComparison.Ordinal);
    }
}
