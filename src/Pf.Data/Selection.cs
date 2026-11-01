using System;
using System.Collections.Generic;

namespace Pf.Data;

/// <summary>
/// Represents an inclusive rectangular cell range in a worksheet.
/// </summary>
public readonly record struct CellRange(int StartRow, int StartColumn, int EndRow, int EndColumn)
{
    public int MinRow => Math.Min(StartRow, EndRow);
    public int MaxRow => Math.Max(StartRow, EndRow);
    public int MinColumn => Math.Min(StartColumn, EndColumn);
    public int MaxColumn => Math.Max(StartColumn, EndColumn);

    public int RowCount => MaxRow - MinRow + 1;
    public int ColumnCount => MaxColumn - MinColumn + 1;

    public bool Contains(int row, int col) =>
        row >= MinRow && row <= MaxRow && col >= MinColumn && col <= MaxColumn;

    public bool Intersects(CellRange other) =>
        MinRow <= other.MaxRow && MaxRow >= other.MinRow &&
        MinColumn <= other.MaxColumn && MaxColumn >= other.MinColumn;

    public static CellRange FromSingleCell(int row, int col) => new(row, col, row, col);

    public static CellRange FromColumns(int startCol, int endCol, int rowCount) =>
        new(0, startCol, Math.Max(0, rowCount - 1), endCol);

    public static CellRange FromRows(int startRow, int endRow, int colCount) =>
        new(startRow, 0, endRow, Math.Max(0, colCount - 1));
}

/// <summary>
/// Manages multi-range disjoint cell selections and active cell tracking for worksheets.
/// </summary>
public sealed class WorksheetSelection
{
    private readonly List<CellRange> _ranges = [];

    public IReadOnlyList<CellRange> Ranges => _ranges;

    public (int Row, int Column)? ActiveCell { get; set; }

    public bool IsEmpty => _ranges.Count == 0;

    public event EventHandler? SelectionChanged;

    public void Clear()
    {
        if (_ranges.Count > 0 || ActiveCell.HasValue)
        {
            _ranges.Clear();
            ActiveCell = null;
            SelectionChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public void SetRange(CellRange range)
    {
        _ranges.Clear();
        _ranges.Add(range);
        ActiveCell = (range.StartRow, range.StartColumn);
        SelectionChanged?.Invoke(this, EventArgs.Empty);
    }

    public void AddRange(CellRange range)
    {
        _ranges.Add(range);
        ActiveCell ??= (range.StartRow, range.StartColumn);
        SelectionChanged?.Invoke(this, EventArgs.Empty);
    }

    public bool Contains(int row, int column)
    {
        for (int i = 0; i < _ranges.Count; i++)
        {
            if (_ranges[i].Contains(row, column))
            {
                return true;
            }
        }
        return false;
    }

    public IEnumerable<int> GetSelectedColumns()
    {
        var cols = new HashSet<int>();
        foreach (var range in _ranges)
        {
            for (int c = range.MinColumn; c <= range.MaxColumn; c++)
            {
                cols.Add(c);
            }
        }
        return cols;
    }

    public IEnumerable<int> GetSelectedRows()
    {
        var rows = new HashSet<int>();
        foreach (var range in _ranges)
        {
            for (int r = range.MinRow; r <= range.MaxRow; r++)
            {
                rows.Add(r);
            }
        }
        return rows;
    }
}
