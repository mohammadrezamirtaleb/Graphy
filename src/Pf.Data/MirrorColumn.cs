using System;

namespace Pf.Data;

/// <summary>
/// A zero-copy reference view pointing to a source column anywhere in the project.
/// Changes to the source column are immediately visible with zero allocation overhead.
/// </summary>
public class MirrorColumn<T> : IColumn where T : struct
{
    private readonly NativeColumn<T> _sourceColumn;

    public string Name { get; set; }
    public string LongName { get; set; } = string.Empty;
    public string Units { get; set; } = string.Empty;
    public string Comments { get; set; } = string.Empty;
    public ColumnDesignation Designation { get; set; } = ColumnDesignation.Y;

    public Type DataType => typeof(T);
    public int RowCount => _sourceColumn.RowCount;

    public NativeColumn<T> SourceColumn => _sourceColumn;

    public MirrorColumn(string name, NativeColumn<T> sourceColumn)
    {
        ArgumentNullException.ThrowIfNull(sourceColumn);
        Name = name;
        _sourceColumn = sourceColumn;
        LongName = sourceColumn.LongName;
        Units = sourceColumn.Units;
    }

    public T this[int index] => _sourceColumn[index];

    public ReadOnlySpan<T> AsReadOnlySpan() => _sourceColumn.AsReadOnlySpan();

    public string GetFormattedValue(int row) => _sourceColumn.GetFormattedValue(row);
}
