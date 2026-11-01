using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Pf.Core;

namespace Pf.Data;

/// <summary>
/// Undoable command to change a column's designation (X, Y, Z, Error, Label, Disregard).
/// </summary>
public sealed class SetColumnDesignationCommand(ColumnBase column, ColumnDesignation newDesignation) : IRepeatableCommand
{
    private readonly ColumnBase _column = column ?? throw new ArgumentNullException(nameof(column));
    private readonly ColumnDesignation _oldDesignation = column?.Designation ?? ColumnDesignation.Y;
    private readonly ColumnDesignation _newDesignation = newDesignation;

    public string Description => $"Set {_column.Name} designation to {_newDesignation}";

    public void Do()
    {
        _column.Designation = _newDesignation;
        _column.Touch();
    }

    public void Undo()
    {
        _column.Designation = _oldDesignation;
        _column.Touch();
    }

    public bool TryMerge(ICommand nextCommand) => false;

    public ICommand? CreateRepeatCommand(object? currentTarget)
    {
        if (currentTarget is ColumnBase col)
        {
            return new SetColumnDesignationCommand(col, _newDesignation);
        }
        if (currentTarget is IEnumerable<ColumnBase> cols)
        {
            var macro = new MacroCommand($"Set designations to {_newDesignation}");
            foreach (var c in cols)
            {
                macro.Add(new SetColumnDesignationCommand(c, _newDesignation));
            }
            return macro.Count > 0 ? macro : null;
        }
        if (currentTarget == null)
        {
            return new SetColumnDesignationCommand(_column, _newDesignation);
        }
        return null;
    }

    public string ToScript() => $"col(\"{_column.Name}\").Designation = ColumnDesignation.{_newDesignation};";
}

/// <summary>
/// Undoable command to mask or unmask multiple rows across a worksheet.
/// </summary>
public sealed class MaskRowsCommand : IRepeatableCommand
{
    private readonly Worksheet _sheet;
    private readonly List<int> _rows;
    private readonly bool _mask;
    private readonly Dictionary<(int Col, int Row), bool> _previousState = [];

    public string Description => $"{(_mask ? "Mask" : "Unmask")} {_rows.Count} rows in {_sheet.Name}";

    public MaskRowsCommand(Worksheet sheet, IEnumerable<int> rows, bool mask)
    {
        _sheet = sheet ?? throw new ArgumentNullException(nameof(sheet));
        _rows = rows?.Distinct().ToList() ?? throw new ArgumentNullException(nameof(rows));
        _mask = mask;

        for (int c = 0; c < _sheet.ColumnCount; c++)
        {
            var col = _sheet.Columns[c];
            foreach (int r in _rows)
            {
                _previousState[(c, r)] = col.Mask.IsMasked(r);
            }
        }
    }

    public void Do()
    {
        for (int c = 0; c < _sheet.ColumnCount; c++)
        {
            var col = _sheet.Columns[c];
            foreach (int r in _rows)
            {
                col.Mask.SetMasked(r, _mask);
            }
            col.Touch();
        }
    }

    public void Undo()
    {
        for (int c = 0; c < _sheet.ColumnCount; c++)
        {
            var col = _sheet.Columns[c];
            foreach (int r in _rows)
            {
                if (_previousState.TryGetValue((c, r), out bool wasMasked))
                {
                    col.Mask.SetMasked(r, wasMasked);
                }
            }
            col.Touch();
        }
    }

    public bool TryMerge(ICommand nextCommand) => false;

    public ICommand? CreateRepeatCommand(object? currentTarget)
    {
        if (currentTarget is Worksheet ws)
        {
            return new MaskRowsCommand(ws, _rows, _mask);
        }
        if (currentTarget is ValueTuple<Worksheet, IEnumerable<int>> targetTuple)
        {
            return new MaskRowsCommand(targetTuple.Item1, targetTuple.Item2, _mask);
        }
        if (currentTarget is IEnumerable<int> newRows)
        {
            return new MaskRowsCommand(_sheet, newRows, _mask);
        }
        if (currentTarget == null)
        {
            return new MaskRowsCommand(_sheet, _rows, _mask);
        }
        return null;
    }

    public string ToScript() => $"sheet(\"{_sheet.Name}\").MaskRows(new[] {{ {string.Join(", ", _rows)} }}, {(_mask ? "true" : "false")});";
}

/// <summary>
/// Undoable command to fill a numeric series (linear interpolation/extrapolation).
/// </summary>
public sealed class FillSeriesCommand : IRepeatableCommand
{
    private readonly NativeColumn<double> _column;
    private readonly int _startRow;
    private readonly int _endRow;
    private readonly double _startVal;
    private readonly double _step;
    private readonly double[] _previousValues;

    public string Description => $"Fill series {_column.Name}[{_startRow}..{_endRow}] from {_startVal} step {_step}";

    public FillSeriesCommand(NativeColumn<double> column, int startRow, int endRow, double startVal, double step)
    {
        _column = column ?? throw new ArgumentNullException(nameof(column));
        _startRow = Math.Min(startRow, endRow);
        _endRow = Math.Max(startRow, endRow);
        _startVal = startVal;
        _step = step;

        int count = _endRow - _startRow + 1;
        _previousValues = new double[count];
        for (int i = 0; i < count; i++)
        {
            int r = _startRow + i;
            _previousValues[i] = r < _column.RowCount ? _column[r] : 0.0;
        }
    }

    public void Do()
    {
        for (int r = _startRow; r <= _endRow; r++)
        {
            double val = _startVal + ((r - _startRow) * _step);
            if (r < _column.RowCount)
            {
                _column[r] = val;
            }
        }
        _column.Touch();
    }

    public void Undo()
    {
        for (int i = 0; i < _previousValues.Length; i++)
        {
            int r = _startRow + i;
            if (r < _column.RowCount)
            {
                _column[r] = _previousValues[i];
            }
        }
        _column.Touch();
    }

    public bool TryMerge(ICommand nextCommand) => false;

    public ICommand? CreateRepeatCommand(object? currentTarget)
    {
        if (currentTarget is NativeColumn<double> col)
        {
            return new FillSeriesCommand(col, _startRow, _endRow, _startVal, _step);
        }
        if (currentTarget is ValueTuple<NativeColumn<double>, int, int> targetTuple)
        {
            return new FillSeriesCommand(targetTuple.Item1, targetTuple.Item2, targetTuple.Item3, _startVal, _step);
        }
        if (currentTarget == null)
        {
            return new FillSeriesCommand(_column, _startRow, _endRow, _startVal, _step);
        }
        return null;
    }

    public string ToScript() =>
        $"col(\"{_column.Name}\").FillSeries({_startRow}, {_endRow}, {_startVal.ToString(CultureInfo.InvariantCulture)}, {_step.ToString(CultureInfo.InvariantCulture)});";
}

/// <summary>
/// Undoable multi-key sort preserving row integrity across worksheet columns.
/// </summary>
public sealed class SortWorksheetCommand : IRepeatableCommand
{
    private readonly Worksheet _sheet;
    private readonly List<(int ColumnIndex, bool Ascending)> _sortKeys;
    private readonly int[] _originalRowOrder;
    private int[] _sortedRowOrder;

    public string Description => $"Sort {_sheet.Name} by {_sortKeys.Count} column(s)";

    public SortWorksheetCommand(Worksheet sheet, IReadOnlyList<(int ColumnIndex, bool Ascending)> sortKeys)
    {
        _sheet = sheet ?? throw new ArgumentNullException(nameof(sheet));
        ArgumentNullException.ThrowIfNull(sortKeys);
        _sortKeys = [.. sortKeys];

        int rowCount = _sheet.RowCount;
        _originalRowOrder = new int[rowCount];
        for (int i = 0; i < rowCount; i++) _originalRowOrder[i] = i;

        // Compute sorted row indices
        var indices = new List<int>(_originalRowOrder);
        indices.Sort((r1, r2) =>
        {
            foreach (var (colIdx, asc) in _sortKeys)
            {
                if (colIdx < 0 || colIdx >= _sheet.ColumnCount) continue;
                var col = _sheet.Columns[colIdx];
                int cmp = CompareCells(col, r1, r2);
                if (cmp != 0) return asc ? cmp : -cmp;
            }
            return r1.CompareTo(r2);
        });

        _sortedRowOrder = indices.ToArray();
    }

    private static int CompareCells(ColumnBase col, int r1, int r2)
    {
        if (col is NativeColumn<double> nd)
        {
            return nd[r1].CompareTo(nd[r2]);
        }
        if (col is NativeColumn<long> ni)
        {
            return ni[r1].CompareTo(ni[r2]);
        }
        return string.Compare(col.GetFormattedValue(r1), col.GetFormattedValue(r2), StringComparison.OrdinalIgnoreCase);
    }

    public void Do()
    {
        ApplyPermutation(_sortedRowOrder);
    }

    public void Undo()
    {
        // Inverse permutation
        var inverse = new int[_sortedRowOrder.Length];
        for (int i = 0; i < _sortedRowOrder.Length; i++)
        {
            inverse[_sortedRowOrder[i]] = i;
        }
        ApplyPermutation(inverse);
    }

    private void ApplyPermutation(int[] order)
    {
        foreach (var col in _sheet.Columns)
        {
            if (col is NativeColumn<double> nd)
            {
                var copy = nd.AsReadOnlySpan().ToArray();
                for (int i = 0; i < order.Length && i < nd.RowCount; i++)
                {
                    nd[i] = copy[order[i]];
                }
            }
            else if (col is NativeColumn<long> ni)
            {
                var copy = ni.AsReadOnlySpan().ToArray();
                for (int i = 0; i < order.Length && i < ni.RowCount; i++)
                {
                    ni[i] = copy[order[i]];
                }
            }
        }
        _sheet.Touch();
    }

    public bool TryMerge(ICommand nextCommand) => false;

    public ICommand? CreateRepeatCommand(object? currentTarget)
    {
        if (currentTarget is Worksheet ws)
        {
            return new SortWorksheetCommand(ws, _sortKeys);
        }
        if (currentTarget is ValueTuple<Worksheet, IReadOnlyList<(int ColumnIndex, bool Ascending)>> targetTuple)
        {
            return new SortWorksheetCommand(targetTuple.Item1, targetTuple.Item2);
        }
        if (currentTarget == null)
        {
            return new SortWorksheetCommand(_sheet, _sortKeys);
        }
        return null;
    }

    public string ToScript() => $"sheet(\"{_sheet.Name}\").Sort();";
}

/// <summary>
/// Undoable command to transpose a worksheet (matrix transposition of numeric cells).
/// </summary>
public sealed class TransposeWorksheetCommand : IRepeatableCommand
{
    private readonly Worksheet _sheet;
    private readonly List<ColumnBase> _originalColumns = [];
    private List<ColumnBase> _transposedColumns = [];

    public string Description => $"Transpose {_sheet.Name}";

    public TransposeWorksheetCommand(Worksheet sheet)
    {
        _sheet = sheet ?? throw new ArgumentNullException(nameof(sheet));
        foreach (var col in sheet.Columns)
        {
            _originalColumns.Add(col);
        }
    }

    public void Do()
    {
        if (_transposedColumns.Count == 0)
        {
            int origRows = _sheet.RowCount;
            int origCols = _sheet.ColumnCount;

            var newColumns = new List<ColumnBase>();
            for (int r = 0; r < origRows; r++)
            {
                var newColData = new double[origCols];
                for (int c = 0; c < origCols; c++)
                {
                    if (_sheet.Columns[c] is NativeColumn<double> nd && r < nd.RowCount)
                    {
                        newColData[c] = nd[r];
                    }
                    else if (double.TryParse(_sheet.Columns[c].GetFormattedValue(r), CultureInfo.InvariantCulture, out double parsed))
                    {
                        newColData[c] = parsed;
                    }
                }
                newColumns.Add(new NativeColumn<double>($"T_{r + 1}", newColData));
            }
            _transposedColumns = newColumns;
        }

        // Replace columns in sheet
        while (_sheet.ColumnCount > 0)
        {
            _sheet.RemoveColumn(_sheet.Columns[0]);
        }
        foreach (var col in _transposedColumns)
        {
            _sheet.AddColumn(col);
        }
    }

    public void Undo()
    {
        while (_sheet.ColumnCount > 0)
        {
            _sheet.RemoveColumn(_sheet.Columns[0]);
        }
        foreach (var col in _originalColumns)
        {
            _sheet.AddColumn(col);
        }
    }

    public bool TryMerge(ICommand nextCommand) => false;

    public ICommand? CreateRepeatCommand(object? currentTarget)
    {
        var targetSheet = currentTarget as Worksheet ?? _sheet;
        return new TransposeWorksheetCommand(targetSheet);
    }

    public string ToScript() => $"sheet(\"{_sheet.Name}\").Transpose();";
}

/// <summary>
/// Undoable command to paste TSV/clipboard text with automatic type inference.
/// </summary>
public sealed class PasteClipboardCommand : IRepeatableCommand
{
    private readonly Worksheet _sheet;
    private readonly int _startRow;
    private readonly int _startCol;
    private readonly string _tsvText;
    private readonly List<ColumnBase> _addedColumns = [];
    private readonly Dictionary<(int Col, int Row), double> _previousValues = [];
    private readonly Dictionary<int, int> _previousRowCounts = [];

    public string Description => $"Paste into {_sheet.Name} at R{_startRow}C{_startCol}";

    public PasteClipboardCommand(Worksheet sheet, int startRow, int startCol, string tsvText)
    {
        _sheet = sheet ?? throw new ArgumentNullException(nameof(sheet));
        _startRow = Math.Max(0, startRow);
        _startCol = Math.Max(0, startCol);
        _tsvText = tsvText ?? string.Empty;
    }

    public void Do()
    {
        string[] lines = _tsvText.Split(["\r\n", "\r", "\n"], StringSplitOptions.RemoveEmptyEntries);
        if (lines.Length == 0) return;

        // Parse matrix of strings
        var matrix = new List<string[]>();
        int maxCols = 0;
        foreach (var line in lines)
        {
            var parts = line.Split('\t');
            matrix.Add(parts);
            if (parts.Length > maxCols) maxCols = parts.Length;
        }

        int targetRowCount = _startRow + matrix.Count;
        int targetColCount = _startCol + maxCols;

        // Record initial row counts of existing columns and resize if necessary
        for (int c = _startCol; c < targetColCount && c < _sheet.ColumnCount; c++)
        {
            if (_sheet.Columns[c] is NativeColumn<double> nd)
            {
                if (!_previousRowCounts.ContainsKey(c))
                {
                    _previousRowCounts[c] = nd.RowCount;
                }
                if (nd.RowCount < targetRowCount)
                {
                    nd.Resize(targetRowCount);
                }
            }
        }

        // Expand columns if needed
        while (_sheet.ColumnCount < targetColCount)
        {
            string colName = $"Col_{_sheet.ColumnCount + 1}";
            var newCol = new NativeColumn<double>(colName, targetRowCount);
            _sheet.AddColumn(newCol);
            _addedColumns.Add(newCol);
        }

        // Apply values
        for (int r = 0; r < matrix.Count; r++)
        {
            int targetR = _startRow + r;
            var rowVals = matrix[r];
            for (int c = 0; c < rowVals.Length; c++)
            {
                int targetC = _startCol + c;
                var col = _sheet.Columns[targetC];
                if (col is NativeColumn<double> nd)
                {
                    if (targetR < nd.RowCount)
                    {
                        if (!_previousValues.ContainsKey((targetC, targetR)))
                        {
                            _previousValues[(targetC, targetR)] = nd[targetR];
                        }
                        if (double.TryParse(rowVals[c].Trim(), CultureInfo.InvariantCulture, out double parsedVal))
                        {
                            nd[targetR] = parsedVal;
                        }
                    }
                }
            }
        }
        _sheet.Touch();
    }

    public void Undo()
    {
        // Restore previous values
        foreach (var kvp in _previousValues)
        {
            var (c, r) = kvp.Key;
            if (c < _sheet.ColumnCount && _sheet.Columns[c] is NativeColumn<double> nd && r < nd.RowCount)
            {
                nd[r] = kvp.Value;
            }
        }

        // Restore previous row counts
        foreach (var kvp in _previousRowCounts)
        {
            if (kvp.Key < _sheet.ColumnCount && _sheet.Columns[kvp.Key] is NativeColumn<double> nd)
            {
                nd.Resize(kvp.Value);
            }
        }

        // Remove newly added columns
        foreach (var col in _addedColumns)
        {
            _sheet.RemoveColumn(col);
        }
        _sheet.Touch();
    }

    public bool TryMerge(ICommand nextCommand) => false;

    public ICommand? CreateRepeatCommand(object? currentTarget)
    {
        if (currentTarget is ValueTuple<Worksheet, int, int> pos)
        {
            return new PasteClipboardCommand(pos.Item1, pos.Item2, pos.Item3, _tsvText);
        }
        var targetSheet = currentTarget as Worksheet ?? _sheet;
        return new PasteClipboardCommand(targetSheet, _startRow, _startCol, _tsvText);
    }

    public string ToScript() => $"sheet(\"{_sheet.Name}\").Paste({_startRow}, {_startCol}, \"...\");";
}
