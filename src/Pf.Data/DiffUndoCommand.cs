using System;
using System.Globalization;
using Pf.Core;

namespace Pf.Data;

/// <summary>
/// Diff-based undo command storing only modified index ranges rather than cloning full multi-million-row columns.
/// Provides O(delta) memory efficiency on large datasets.
/// </summary>
public sealed class DiffUndoCommand<T> : ICommand where T : struct
{
    private readonly NativeColumn<T> _column;
    private readonly int _startIndex;
    private readonly T[] _oldValues;
    private readonly T[] _newValues;

    public string Description => string.Format(CultureInfo.InvariantCulture, "Edit {0} values in column '{1}' at index {2}", _newValues.Length, _column.Name, _startIndex);

    public DiffUndoCommand(NativeColumn<T> column, int startIndex, T[] oldValues, T[] newValues)
    {
        ArgumentNullException.ThrowIfNull(column);
        ArgumentNullException.ThrowIfNull(oldValues);
        ArgumentNullException.ThrowIfNull(newValues);

        _column = column;
        _startIndex = startIndex;
        _oldValues = (T[])oldValues.Clone();
        _newValues = (T[])newValues.Clone();
    }

    public void Do()
    {
        for (int i = 0; i < _newValues.Length; i++)
        {
            _column[_startIndex + i] = _newValues[i];
        }
        _column.NotifyDataChanged();
    }

    public void Undo()
    {
        for (int i = 0; i < _oldValues.Length; i++)
        {
            _column[_startIndex + i] = _oldValues[i];
        }
        _column.NotifyDataChanged();
    }

    public bool TryMerge(ICommand nextCommand)
    {
        return false;
    }

    public string ToScript()
    {
        return string.Format(CultureInfo.InvariantCulture, "sheet.ApplyDiff(\"{0}\", {1}, count={2});", _column.Name, _startIndex, _newValues.Length);
    }
}
