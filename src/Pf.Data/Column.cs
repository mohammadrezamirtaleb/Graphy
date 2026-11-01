using System;
using System.Collections.Generic;

namespace Pf.Data;

public enum ColumnDesignation
{
    X,
    Y,
    Z,
    XError,
    YError,
    Label,
    Group,
    Disregard
}

public interface IColumn
{
    string Name { get; set; }
    string LongName { get; set; }
    string Units { get; set; }
    string Comments { get; set; }
    ColumnDesignation Designation { get; set; }
    Type DataType { get; }
    int RowCount { get; }
    string GetFormattedValue(int row);
}

/// <summary>
/// Contiguous typed columnar data storage optimized for zero-copy operations and zero GC overhead.
/// </summary>
public class NativeColumn<T> : IColumn where T : struct
{
    private T[] _data;
    private int _count;

    public string Name { get; set; } = string.Empty;
    public string LongName { get; set; } = string.Empty;
    public string Units { get; set; } = string.Empty;
    public string Comments { get; set; } = string.Empty;
    public ColumnDesignation Designation { get; set; } = ColumnDesignation.Y;

    public Type DataType => typeof(T);
    public int RowCount => _count;

    public NativeColumn(string name, int initialCapacity = 0)
    {
        Name = name;
        _data = initialCapacity > 0 ? new T[initialCapacity] : [];
        _count = initialCapacity;
    }

    public NativeColumn(string name, T[] buffer)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        Name = name;
        _data = buffer;
        _count = buffer.Length;
    }

    public Span<T> AsSpan() => _data.AsSpan(0, _count);
    public ReadOnlySpan<T> AsReadOnlySpan() => _data.AsSpan(0, _count);

    public T this[int index]
    {
        get => _data[index];
        set => _data[index] = value;
    }

    public string GetFormattedValue(int row)
    {
        if ((uint)row >= (uint)_count) return string.Empty;
        return _data[row].ToString() ?? string.Empty;
    }
}
