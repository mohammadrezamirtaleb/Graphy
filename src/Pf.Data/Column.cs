using System;
using System.Collections;
using System.Collections.Generic;
using Pf.Core;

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

[System.Diagnostics.CodeAnalysis.SuppressMessage("Naming", "CA1720:Identifiers should not contain type names", Justification = "ColumnDataType explicitly represents data types.")]
public enum ColumnDataType
{
    Numeric,
    Integer,
    Text,
    DateTime,
    Boolean,
    Category
}

public sealed class ColumnMask
{
    private BitArray _bits = new(0);

    public int MaskedCount
    {
        get
        {
            int count = 0;
            for (int i = 0; i < _bits.Count; i++)
            {
                if (_bits[i]) count++;
            }
            return count;
        }
    }

    public bool IsMasked(int row)
    {
        if (row < 0 || row >= _bits.Count) return false;
        return _bits[row];
    }

    public void SetMasked(int row, bool masked)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(row);
        if (row >= _bits.Count)
        {
            _bits.Length = row + 1;
        }
        _bits[row] = masked;
    }

    public void Clear()
    {
        _bits.SetAll(false);
    }
}

public interface IColumn
{
    Guid Id { get; }
    string Name { get; set; }
    string LongName { get; set; }
    string Units { get; set; }
    string Comments { get; set; }
    ColumnDesignation Designation { get; set; }
    ColumnDataType DataType { get; }
    int RowCount { get; }
    ColumnMask Mask { get; }
    Dictionary<string, string> UserParameters { get; }
    event EventHandler? DataChanged;
    string GetFormattedValue(int row);
}

public abstract class ColumnBase : ProjectObject, IColumn
{
    public string Units { get; set; } = string.Empty;
    public ColumnDesignation Designation { get; set; } = ColumnDesignation.Y;
    public abstract ColumnDataType DataType { get; }
    public abstract int RowCount { get; }
    public ColumnMask Mask { get; } = new();
    public Dictionary<string, string> UserParameters { get; } = new(StringComparer.Ordinal);

    public event EventHandler? DataChanged;

    public void NotifyDataChanged()
    {
        Touch();
        DataChanged?.Invoke(this, EventArgs.Empty);
    }

    protected ColumnBase(string name) : base(name) { }

    public abstract string GetFormattedValue(int row);
}

public class NativeColumn<T> : ColumnBase where T : struct
{
    private T[] _data;
    private int _count;

    public override ColumnDataType DataType => typeof(T) switch
    {
        _ when typeof(T) == typeof(double) => ColumnDataType.Numeric,
        _ when typeof(T) == typeof(long) => ColumnDataType.Integer,
        _ when typeof(T) == typeof(bool) => ColumnDataType.Boolean,
        _ when typeof(T) == typeof(DateTime) => ColumnDataType.DateTime,
        _ => ColumnDataType.Numeric
    };

    public override int RowCount => _count;

    public NativeColumn(string name, int initialCapacity = 0) : base(name)
    {
        _data = initialCapacity > 0 ? new T[initialCapacity] : [];
        _count = initialCapacity;
    }

    public NativeColumn(string name, T[] buffer) : base(name)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        _data = buffer;
        _count = buffer.Length;
    }

    public Span<T> AsSpan() => _data.AsSpan(0, _count);
    public ReadOnlySpan<T> AsReadOnlySpan() => _data.AsSpan(0, _count);

    public void Resize(int newRowCount)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(newRowCount);
        if (newRowCount == _count) return;

        if (newRowCount > _data.Length)
        {
            int newCap = Math.Max(newRowCount, _data.Length == 0 ? 4 : _data.Length * 2);
            Array.Resize(ref _data, newCap);
        }
        _count = newRowCount;
        NotifyDataChanged();
    }

    public T this[int index]
    {
        get => _data[index];
        set
        {
            if (index >= _count)
            {
                Resize(index + 1);
            }
            _data[index] = value;
            NotifyDataChanged();
        }
    }

    public override string GetFormattedValue(int row)
    {
        if ((uint)row >= (uint)_count) return string.Empty;
        return string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{_data[row]}");
    }
}

public class TextColumn : ColumnBase
{
    private string[] _data;
    private int _count;

    public override ColumnDataType DataType => ColumnDataType.Text;
    public override int RowCount => _count;

    public TextColumn(string name, int initialCapacity = 0) : base(name)
    {
        _data = initialCapacity > 0 ? new string[initialCapacity] : [];
        _count = initialCapacity;
    }

    public TextColumn(string name, string[] buffer) : base(name)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        _data = buffer;
        _count = buffer.Length;
    }

    /// <summary>Replaces text values with an owned copy and emits one change notification.</summary>
    public void ReplaceValues(ReadOnlySpan<string> values)
    {
        _data = values.ToArray();
        _count = values.Length;
        NotifyDataChanged();
    }

    public string this[int index]
    {
        get => index < _count ? _data[index] ?? string.Empty : string.Empty;
        set
        {
            if (index >= _count)
            {
                Resize(index + 1);
            }
            _data[index] = value;
            NotifyDataChanged();
        }
    }

    public void Resize(int newRowCount)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(newRowCount);
        if (newRowCount == _count) return;

        if (newRowCount > _data.Length)
        {
            int newCap = Math.Max(newRowCount, _data.Length == 0 ? 4 : _data.Length * 2);
            Array.Resize(ref _data, newCap);
        }
        _count = newRowCount;
        NotifyDataChanged();
    }

    public override string GetFormattedValue(int row)
    {
        if ((uint)row >= (uint)_count) return string.Empty;
        return _data[row] ?? string.Empty;
    }
}
