using System;
using Pf.Api;
using Pf.Data;
using Xunit;

namespace Pf.UnitTests;

public sealed class WorksheetSelectionTests
{
    [Fact]
    public void CellRange_CalculatesBoundsAndIntersectionCorrectly()
    {
        var range1 = new CellRange(10, 5, 20, 15);
        Assert.Equal(10, range1.MinRow);
        Assert.Equal(20, range1.MaxRow);
        Assert.Equal(5, range1.MinColumn);
        Assert.Equal(15, range1.MaxColumn);
        Assert.Equal(11, range1.RowCount);
        Assert.Equal(11, range1.ColumnCount);
        Assert.True(range1.Contains(15, 10));
        Assert.False(range1.Contains(5, 10));
        Assert.False(range1.Contains(15, 20));

        var range2 = new CellRange(15, 12, 25, 18);
        Assert.True(range1.Intersects(range2));

        var range3 = new CellRange(25, 20, 30, 25);
        Assert.False(range1.Intersects(range3));
    }

    [Fact]
    public void WorksheetSelection_SupportsDisjointSelectionsAndActiveCell()
    {
        var selection = new WorksheetSelection();
        Assert.True(selection.IsEmpty);
        Assert.Null(selection.ActiveCell);

        bool eventFired = false;
        selection.SelectionChanged += (_, _) => eventFired = true;

        selection.SetRange(new CellRange(0, 0, 5, 2));
        Assert.False(selection.IsEmpty);
        Assert.True(eventFired);
        Assert.Equal((0, 0), selection.ActiveCell);
        Assert.True(selection.Contains(3, 1));
        Assert.False(selection.Contains(10, 1));

        // Add disjoint range
        eventFired = false;
        selection.AddRange(new CellRange(20, 10, 25, 12));
        Assert.Equal(2, selection.Ranges.Count);
        Assert.True(eventFired);
        Assert.True(selection.Contains(22, 11));
        Assert.True(selection.Contains(2, 1));

        selection.Clear();
        Assert.True(selection.IsEmpty);
        Assert.Null(selection.ActiveCell);
    }

    [Fact]
    public void VirtualGridViewport_HitTestingAccuratelyResolvesHeadersAndCells()
    {
        var viewport = new VirtualGridViewport
        {
            RowHeight = 20.0,
            ColumnWidth = 100.0,
            HeaderRowHeight = 25.0,
            RowHeaderWidth = 60.0
        };

        // Total header height for 5 standard rows = 5 * 25 = 125.0
        // Top-left corner hit: x < 60, y < 125
        var hitCorner = viewport.HitTest(30, 50, 0, 0, 1000, 10);
        Assert.Equal(ViewportHitArea.TopLeftCorner, hitCorner.HitArea);

        // Column header hit: x >= 60, y < 125
        // At y = 30 (header row 1: Designation), x = 160 (Col 1 since (160 - 60)/100 = 1)
        var hitColHeader = viewport.HitTest(160, 30, 0, 0, 1000, 10);
        Assert.Equal(ViewportHitArea.ColumnHeader, hitColHeader.HitArea);
        Assert.Equal(1, hitColHeader.Column);
        Assert.Equal(1, hitColHeader.HeaderRowIndex);

        // Row header hit: x < 60, y >= 125
        // At x = 20, y = 165 (data row (165 - 125)/20 = 2)
        var hitRowHeader = viewport.HitTest(20, 165, 0, 0, 1000, 10);
        Assert.Equal(ViewportHitArea.RowHeader, hitRowHeader.HitArea);
        Assert.Equal(2, hitRowHeader.Row);

        // Data cell hit: x = 160, y = 165 (Col 1, Row 2)
        var hitCell = viewport.HitTest(160, 165, 0, 0, 1000, 10);
        Assert.Equal(ViewportHitArea.DataCell, hitCell.HitArea);
        Assert.Equal(2, hitCell.Row);
        Assert.Equal(1, hitCell.Column);
    }

    [Fact]
    public void Worksheet_HeaderValues_ResolveCorrectly()
    {
        var sheet = new Worksheet("Sheet1");
        var col = new NativeColumn<double>("ColA", [1.0, 2.0, 3.0])
        {
            LongName = "Temperature",
            Units = "K",
            Comments = "Cryostat A",
            Designation = ColumnDesignation.X
        };
        col.UserParameters["Batch"] = "Batch-42";
        sheet.AddColumn(col);
        sheet.UserParameterRows.Add("Batch");

        Assert.Equal("ColA", sheet.GetHeaderValue(HeaderRowType.ShortName, 0));
        Assert.Equal("(X)", sheet.GetHeaderValue(HeaderRowType.Designation, 0));
        Assert.Equal("Temperature", sheet.GetHeaderValue(HeaderRowType.LongName, 0));
        Assert.Equal("K", sheet.GetHeaderValue(HeaderRowType.Units, 0));
        Assert.Equal("Cryostat A", sheet.GetHeaderValue(HeaderRowType.Comments, 0));
        Assert.Equal("Batch-42", sheet.GetHeaderValue(HeaderRowType.UserParameter, 0, "Batch"));
    }

    [Fact]
    public void PlotforgeSession_ApiSelectionParity_WorksCorrectly()
    {
        var session = PlotforgeSession.Create("SessionSelTest");
        var wb = session.AddWorkbook("Book1");
        var sheet = wb.Sheets[0];
        session.AddNativeColumn(sheet, "X", [10.0, 20.0, 30.0]);

        session.SelectRange(sheet, 0, 0, 2, 0);
        Assert.False(sheet.Selection.IsEmpty);
        Assert.True(sheet.Selection.Contains(1, 0));

        session.ClearSelection(sheet);
        Assert.True(sheet.Selection.IsEmpty);
    }
}
