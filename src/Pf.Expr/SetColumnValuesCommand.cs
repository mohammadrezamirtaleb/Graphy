using System;
using System.Globalization;
using Pf.Core;
using Pf.Data;

namespace Pf.Expr;

public sealed class SetColumnValuesCommand : IRepeatableCommand
{
    private readonly Worksheet _worksheet;
    private readonly ColumnBase _column;
    private readonly string _formula;
    private readonly IExpressionContext _context;
    private readonly Func<Worksheet, IExpressionContext>? _contextFactory;
    private readonly double[] _oldValues;
    private double[]? _newValues;
    private readonly string? _oldFormula;

    public string Description => $"Set values of '{_column.Name}' using formula: {_formula}";

    public SetColumnValuesCommand(Worksheet worksheet, ColumnBase column, string formula, IExpressionContext? context = null,
        Func<Worksheet, IExpressionContext>? contextFactory = null)
    {
        _worksheet = worksheet ?? throw new ArgumentNullException(nameof(worksheet));
        _column = column ?? throw new ArgumentNullException(nameof(column));
        _formula = formula ?? throw new ArgumentNullException(nameof(formula));
        _context = context ?? new WorksheetExpressionContext(worksheet);
        _contextFactory = contextFactory;

        if (!worksheet.Columns.Contains(column)) throw new ArgumentException("Column must belong to the worksheet.", nameof(column));
        if (column is not NativeColumn<double> && column is not FormulaColumn<double>)
            throw new ArgumentException("Select a writable numeric column; mirror columns are read-only.", nameof(column));

        // Snapshot old values
        if (_column is NativeColumn<double> nativeCol)
        {
            _oldValues = nativeCol.AsReadOnlySpan().ToArray();
        }
        else if (_column is FormulaColumn<double> formulaCol)
        {
            _oldValues = formulaCol.AsReadOnlySpan().ToArray();
            _oldFormula = formulaCol.Formula;
        }
        else
        {
            _oldValues = [];
        }
    }

    public void Do()
    {
        if (_newValues == null)
        {
            int rowCount = _worksheet.RowCount > 0 ? _worksheet.RowCount : _column.RowCount;

            var calculated = new double[rowCount];
            ExpressionEngine.EvaluateVector(_formula, _context, calculated);
            _newValues = calculated;
        }

        ApplyValues(_newValues);
    }

    public void Undo()
    {
        ApplyValues(_oldValues, _oldFormula ?? string.Empty);
    }

    private void ApplyValues(double[] values, string? formula = null)
    {
        if (_column is NativeColumn<double> nativeCol)
        {
            nativeCol.Resize(values.Length);
            values.AsSpan().CopyTo(nativeCol.AsSpan());
            nativeCol.NotifyDataChanged();
        }
        else if (_column is FormulaColumn<double> formulaCol)
        {
            formulaCol.Formula = formula ?? _formula;
            formulaCol.SetEvaluatedData((double[])values.Clone());
        }
    }

    public bool TryMerge(ICommand nextCommand) => false;

    public ICommand? CreateRepeatCommand(object? currentTarget)
    {
        if (currentTarget == null) return new SetColumnValuesCommand(_worksheet, _column, _formula, _context, _contextFactory);
        if (currentTarget is Worksheet sheet)
        {
            int selected = sheet.Selection.Ranges.Count > 0 ? sheet.Selection.Ranges[0].StartColumn : -1;
            currentTarget = sheet.Selection.Ranges.Count > 0 && selected >= 0 && selected < sheet.ColumnCount
                ? sheet.Columns[selected] : sheet.FindColumn(_column.Name);
        }
        if (currentTarget is ColumnBase targetCol && targetCol.Parent is Worksheet targetSheet)
        {
            var context = _contextFactory?.Invoke(targetSheet) ?? (targetSheet == _worksheet ? _context : new WorksheetExpressionContext(targetSheet));
            return new SetColumnValuesCommand(targetSheet, targetCol, _formula, context, _contextFactory);
        }
        return null;
    }

    public string ToScript() => $"col(\"{_column.Name}\").SetFormula(\"{_formula}\");";
}
