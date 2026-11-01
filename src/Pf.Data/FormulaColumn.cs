using System;
using Pf.Core;

namespace Pf.Data;

public class FormulaColumn<T> : ColumnBase where T : struct
{
    private T[] _evaluatedData;
    private int _count;

    public string Formula { get; set; } = string.Empty;
    public RecalculateMode RecalcMode { get; set; } = RecalculateMode.Auto;

    public override ColumnDataType DataType => typeof(T) switch
    {
        _ when typeof(T) == typeof(double) => ColumnDataType.Numeric,
        _ when typeof(T) == typeof(long) => ColumnDataType.Integer,
        _ when typeof(T) == typeof(bool) => ColumnDataType.Boolean,
        _ => ColumnDataType.Numeric
    };

    public override int RowCount => _count;

    public FormulaColumn(string name, string formula, int initialCapacity = 0) : base(name)
    {
        Formula = formula;
        _evaluatedData = initialCapacity > 0 ? new T[initialCapacity] : [];
        _count = initialCapacity;
    }

    public void SetEvaluatedData(T[] data)
    {
        ArgumentNullException.ThrowIfNull(data);
        _evaluatedData = data;
        _count = data.Length;
        NotifyDataChanged();
    }

    public ReadOnlySpan<T> AsReadOnlySpan() => _evaluatedData.AsSpan(0, _count);

    public T this[int index] => _evaluatedData[index];

    public override string GetFormattedValue(int row)
    {
        if ((uint)row >= (uint)_count) return string.Empty;
        return string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{_evaluatedData[row]}");
    }
}
