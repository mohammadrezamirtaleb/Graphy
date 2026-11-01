using System;
using System.Collections.Generic;
using System.Linq;
using Pf.Core;

namespace Pf.Data;

public enum HeaderRowType
{
    ShortName,
    Designation,
    LongName,
    Units,
    Comments,
    UserParameter
}

public class Worksheet : ProjectObject
{
    private readonly List<ColumnBase> _columns = [];
    private readonly List<string> _userParameterRows = [];

    public IReadOnlyList<ColumnBase> Columns => _columns;

    public IList<string> UserParameterRows => _userParameterRows;

    public WorksheetSelection Selection { get; } = new();

    public int ColumnCount => _columns.Count;

    public int RowCount => _columns.Count > 0 ? _columns.Max(c => c.RowCount) : 0;

    public Worksheet(string name) : base(name) { }

    public string GetHeaderValue(HeaderRowType type, int columnIndex, string? userParamName = null)
    {
        if ((uint)columnIndex >= (uint)_columns.Count) return string.Empty;
        var col = _columns[columnIndex];
        return type switch
        {
            HeaderRowType.ShortName => col.Name,
            HeaderRowType.Designation => $"({col.Designation})",
            HeaderRowType.LongName => col.LongName,
            HeaderRowType.Units => col.Units,
            HeaderRowType.Comments => col.Comments,
            HeaderRowType.UserParameter => userParamName != null && col.UserParameters.TryGetValue(userParamName, out var v) ? v : string.Empty,
            _ => string.Empty
        };
    }

    public void AddColumn(ColumnBase column)
    {
        ArgumentNullException.ThrowIfNull(column);
        if (_columns.Any(c => string.Equals(c.Name, column.Name, StringComparison.OrdinalIgnoreCase)))
        {
            throw new InvalidOperationException($"A column named '{column.Name}' already exists in worksheet '{Name}'.");
        }

        column.SetParent(this);
        _columns.Add(column);
        Touch();
    }

    public ColumnBase? FindColumn(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        return _columns.FirstOrDefault(c => string.Equals(c.Name, name, StringComparison.OrdinalIgnoreCase));
    }

    public ColumnBase this[int index] => _columns[index];

    public ColumnBase this[string name] => FindColumn(name)
        ?? throw new KeyNotFoundException($"Column '{name}' was not found in worksheet '{Name}'.");

    public bool RemoveColumn(ColumnBase column)
    {
        ArgumentNullException.ThrowIfNull(column);
        bool removed = _columns.Remove(column);
        if (removed)
        {
            column.SetParent(null);
            Touch();
        }
        return removed;
    }

    /// <summary>Replaces a column in place, preserving column order during model restoration.</summary>
    public void ReplaceColumn(ColumnBase original, ColumnBase replacement)
    {
        ArgumentNullException.ThrowIfNull(original); ArgumentNullException.ThrowIfNull(replacement);
        int index = _columns.IndexOf(original);
        if (index < 0) throw new ArgumentException("Original column does not belong to this worksheet.", nameof(original));
        if (_columns.Any(column => column != original && string.Equals(column.Name, replacement.Name, StringComparison.OrdinalIgnoreCase)))
            throw new ArgumentException("Replacement column name is already used.", nameof(replacement));
        original.SetParent(null); replacement.SetParent(this); _columns[index] = replacement; Touch();
    }
}

public class Workbook : ProjectObject
{
    private readonly List<Worksheet> _sheets = [];

    public IReadOnlyList<Worksheet> Sheets => _sheets;

    public Workbook(string name) : base(name)
    {
        // Add a default sheet
        AddSheet(new Worksheet("Sheet1"));
    }

    public void AddSheet(Worksheet sheet)
    {
        ArgumentNullException.ThrowIfNull(sheet);
        if (_sheets.Any(s => string.Equals(s.Name, sheet.Name, StringComparison.OrdinalIgnoreCase)))
        {
            throw new InvalidOperationException($"A sheet named '{sheet.Name}' already exists in workbook '{Name}'.");
        }

        sheet.SetParent(this);
        _sheets.Add(sheet);
        Touch();
    }

    public bool RemoveSheet(Worksheet sheet)
    {
        ArgumentNullException.ThrowIfNull(sheet);
        bool removed = _sheets.Remove(sheet);
        if (removed)
        {
            sheet.SetParent(null);
            Touch();
        }
        return removed;
    }

    public Worksheet? FindSheet(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        return _sheets.FirstOrDefault(s => string.Equals(s.Name, name, StringComparison.OrdinalIgnoreCase));
    }

    public Worksheet this[int index] => _sheets[index];

    public Worksheet this[string name] => FindSheet(name)
        ?? throw new KeyNotFoundException($"Sheet '{name}' was not found in workbook '{Name}'.");
}
