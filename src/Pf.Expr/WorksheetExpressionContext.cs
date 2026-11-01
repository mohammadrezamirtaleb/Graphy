using System;
using System.Collections.Generic;
using System.Globalization;
using Pf.Core;
using Pf.Data;

namespace Pf.Expr;

public sealed class WorksheetExpressionContext : IExpressionContext
{
    private readonly Worksheet _worksheet;
    private readonly Func<string, Worksheet?>? _worksheetLookup;
    private readonly IReadOnlyDictionary<string, string>? _variables;

    public int RowCount => _worksheet.RowCount;

    public WorksheetExpressionContext(Worksheet worksheet, Func<string, Worksheet?>? worksheetLookup = null,
        IReadOnlyDictionary<string, string>? variables = null)
    {
        _worksheet = worksheet ?? throw new ArgumentNullException(nameof(worksheet));
        _worksheetLookup = worksheetLookup;
        _variables = variables;
    }

    public ReadOnlySpan<double> GetColumnData(string? sheetName, string? columnName, int? columnIndex)
    {
        var targetSheet = _worksheet;
        if (!string.IsNullOrEmpty(sheetName))
        {
            targetSheet = _worksheetLookup?.Invoke(sheetName) ?? throw new ExpressionEvaluationException($"Worksheet '{sheetName}' not found.");
        }

        ColumnBase? col = null;

        if (!string.IsNullOrEmpty(columnName))
        {
            col = targetSheet.FindColumn(columnName);
        }

        if (col == null && columnIndex.HasValue)
        {
            int idx = columnIndex.Value - 1; // 1-based index
            if (idx >= 0 && idx < targetSheet.Columns.Count)
            {
                col = targetSheet.Columns[idx];
            }
        }

        if (col == null)
        {
            throw new ExpressionEvaluationException($"Column '{columnName ?? columnIndex?.ToString(CultureInfo.InvariantCulture)}' not found in worksheet '{targetSheet.Name}'.");
        }

        if (col is NativeColumn<double> numCol)
        {
            return numCol.AsReadOnlySpan();
        }
        if (col is FormulaColumn<double> formCol)
        {
            return formCol.AsReadOnlySpan();
        }
        if (col is MirrorColumn<double> mirCol)
        {
            return mirCol.AsReadOnlySpan();
        }

        if (col is NativeColumn<long> integers)
        {
            var source = integers.AsReadOnlySpan(); var converted = new double[source.Length];
            for (int i = 0; i < source.Length; i++) converted[i] = source[i];
            return converted;
        }
        if (col is NativeColumn<bool> booleans)
        {
            var source = booleans.AsReadOnlySpan(); var converted = new double[source.Length];
            for (int i = 0; i < source.Length; i++) converted[i] = source[i] ? 1 : 0;
            return converted;
        }
        // Convert other types or return empty
        var data = new double[col.RowCount];
        for (int i = 0; i < col.RowCount; i++)
        {
            string s = col.GetFormattedValue(i);
            if (double.TryParse(s, CultureInfo.InvariantCulture, out double val))
            {
                data[i] = val;
            }
            else
            {
                data[i] = double.NaN;
            }
        }
        return data;
    }

    public bool TryGetVariable(string name, int rowIndex, out double value)
    {
        if (_variables != null && _variables.TryGetValue(name, out string? text) &&
            double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value)) return true;
        value = 0;
        return false;
    }
}
