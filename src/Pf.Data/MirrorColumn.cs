using System;
using Pf.Core;

namespace Pf.Data;

/// <summary>
/// A zero-copy reference view pointing to a source column anywhere in the project.
/// Changes to the source column are immediately visible with zero allocation overhead.
/// </summary>
public class MirrorColumn<T> : ColumnBase where T : struct
{
    private readonly NativeColumn<T> _sourceColumn;

    public override ColumnDataType DataType => _sourceColumn.DataType;
    public override int RowCount => _sourceColumn.RowCount;

    public NativeColumn<T> SourceColumn => _sourceColumn;

    public MirrorColumn(string name, NativeColumn<T> sourceColumn) : base(name)
    {
        ArgumentNullException.ThrowIfNull(sourceColumn);
        _sourceColumn = sourceColumn;
        _sourceColumn.DataChanged += OnSourceDataChanged;
        LongName = sourceColumn.LongName;
        Units = sourceColumn.Units;
    }

    private void OnSourceDataChanged(object? sender, EventArgs e)
    {
        NotifyDataChanged();
    }

    public T this[int index]
    {
        get => _sourceColumn[index];
        set => throw new InvalidOperationException("Mirror columns are read-only references. Convert to native to edit data.");
    }

    public ReadOnlySpan<T> AsReadOnlySpan() => _sourceColumn.AsReadOnlySpan();

    public override string GetFormattedValue(int row) => _sourceColumn.GetFormattedValue(row);

    /// <summary>
    /// Creates an independent native copy of the source data.
    /// </summary>
    public NativeColumn<T> ConvertToNative()
    {
        var copy = new T[_sourceColumn.RowCount];
        _sourceColumn.AsReadOnlySpan().CopyTo(copy);
        var native = new NativeColumn<T>(Name, copy)
        {
            LongName = LongName,
            Units = Units,
            Comments = Comments,
            Designation = Designation
        };
        return native;
    }
}
