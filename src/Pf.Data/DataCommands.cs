using System;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Pf.Core;

namespace Pf.Data;

public static class StateHasher
{
    public static string ComputeWorksheetHash(Worksheet sheet)
    {
        ArgumentNullException.ThrowIfNull(sheet);

        var sb = new StringBuilder();

        sb.Append("Worksheet:").Append(sheet.Name).Append(';');
        sb.Append("ColCount:").Append(sheet.ColumnCount).Append(';');

        foreach (var col in sheet.Columns)
        {
            sb.Append("Col:").Append(col.Name).Append(',')
              .Append("Units:").Append(col.Units).Append(',')
              .Append("Rows:").Append(col.RowCount).Append(';');

            for (int r = 0; r < col.RowCount; r++)
            {
                sb.Append(col.GetFormattedValue(r)).Append(',');
                if (col.Mask.IsMasked(r))
                {
                    sb.Append("[MASKED],");
                }
            }
        }

        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(sb.ToString()));
        return Convert.ToHexString(hash);
    }
}

public class SetCellValueCommand<T> : ICommand where T : struct, IEquatable<T>
{
    private readonly NativeColumn<T> _column;
    private readonly int _row;
    private readonly T _oldValue;
    private T _newValue;

    public string Description => $"Edit {_column.Name}[{_row}] = {_newValue}";

    public SetCellValueCommand(NativeColumn<T> column, int row, T newValue)
    {
        ArgumentNullException.ThrowIfNull(column);
        _column = column;
        _row = row;
        _oldValue = column[row];
        _newValue = newValue;
    }

    public void Do()
    {
        _column[_row] = _newValue;
    }

    public void Undo()
    {
        _column[_row] = _oldValue;
    }

    public bool TryMerge(ICommand nextCommand)
    {
        if (nextCommand is SetCellValueCommand<T> next &&
            next._column == _column &&
            next._row == _row)
        {
            _newValue = next._newValue;
            return true;
        }
        return false;
    }

    public string ToScript()
    {
        string valStr = Convert.ToString(_newValue, CultureInfo.InvariantCulture) ?? "0";
        return $"col(\"{_column.Name}\")[{_row}] = {valStr};";
    }
}

public class SetColumnMaskCommand : ICommand
{
    private readonly ColumnBase _column;
    private readonly int _row;
    private readonly bool _oldMask;
    private readonly bool _newMask;

    public string Description => $"Set mask on {_column.Name}[{_row}] to {_newMask}";

    public SetColumnMaskCommand(ColumnBase column, int row, bool masked)
    {
        ArgumentNullException.ThrowIfNull(column);
        _column = column;
        _row = row;
        _oldMask = column.Mask.IsMasked(row);
        _newMask = masked;
    }

    public void Do()
    {
        _column.Mask.SetMasked(_row, _newMask);
        _column.Touch();
    }

    public void Undo()
    {
        _column.Mask.SetMasked(_row, _oldMask);
        _column.Touch();
    }

    public bool TryMerge(ICommand nextCommand) => false;

    public string ToScript() => $"col(\"{_column.Name}\").Mask.SetMasked({_row}, {(_newMask ? "true" : "false")});";
}

public class AddColumnCommand(Worksheet sheet, ColumnBase column) : ICommand
{
    private readonly Worksheet _sheet = sheet ?? throw new ArgumentNullException(nameof(sheet));
    private readonly ColumnBase _column = column ?? throw new ArgumentNullException(nameof(column));

    public string Description => $"Add column {_column.Name} to {_sheet.Name}";

    public void Do()
    {
        _sheet.AddColumn(_column);
    }

    public void Undo()
    {
        _sheet.RemoveColumn(_column);
    }

    public bool TryMerge(ICommand nextCommand) => false;

    public string ToScript() => $"sheet(\"{_sheet.Name}\").AddColumn(new NativeColumn<double>(\"{_column.Name}\", {_column.RowCount}));";
}

public class SetColumnFormulaCommand(FormulaColumn<double> column, string newFormula) : ICommand
{
    private readonly FormulaColumn<double> _column = column ?? throw new ArgumentNullException(nameof(column));
    private readonly string _oldFormula = column.Formula;
    private readonly string _newFormula = newFormula ?? string.Empty;

    public string Description => $"Set formula on {_column.Name} to {_newFormula}";

    public void Do()
    {
        _column.Formula = _newFormula;
        _column.Touch();
    }

    public void Undo()
    {
        _column.Formula = _oldFormula;
        _column.Touch();
    }

    public bool TryMerge(ICommand nextCommand) => false;

    public string ToScript() => $"col(\"{_column.Name}\").Formula = \"{_newFormula.Replace("\"", "\\\"", StringComparison.Ordinal)}\";";
}
