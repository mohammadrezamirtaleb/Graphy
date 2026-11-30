using System.Globalization;
using System.Text.RegularExpressions;
using Pf.Data;
using Pf.Expr;

namespace Pf.Api;

/// <summary>Actual output and history effects of a console operation.</summary>
public sealed record ConsoleExecutionResult(bool Success, string Output, bool StateChanged = false);

public sealed partial class PlotforgeSession
{
    /// <summary>
    /// Evaluates a worksheet expression or executes set, undo, redo, help or version.
    /// Set uses a column name, a one-based row and a finite numeric expression.
    /// </summary>
    public ConsoleExecutionResult ExecuteConsoleCommand(string input, Worksheet? worksheet = null)
    {
        ArgumentNullException.ThrowIfNull(input);
        string command = input.Trim();
        if (command.Length == 0) return new(true, string.Empty);
        if (command.Length > 4096 || command.Contains('\n', StringComparison.Ordinal) || command.Contains('\r', StringComparison.Ordinal))
            return new(false, "Enter one command of up to 4096 characters.");
        if (command.Equals("help", StringComparison.OrdinalIgnoreCase))
            return new(true, "Available commands: help, version, undo, redo; set <column> <row> <expression>. Quote column names containing spaces. Rows start at 1. Enter a formula to evaluate it at row 1. Use decimal points.");
        if (command.Equals("version", StringComparison.OrdinalIgnoreCase))
            return new(true, "Graphy " + typeof(PlotforgeSession).Assembly.GetName().Version);
        if (command.Equals("undo", StringComparison.OrdinalIgnoreCase))
            return Undo() ? new(true, "Undo performed.", true) : new(false, "Nothing to undo.");
        if (command.Equals("redo", StringComparison.OrdinalIgnoreCase))
            return Redo() ? new(true, "Redo performed.", true) : new(false, "Nothing to redo.");

        try
        {
            if (worksheet != null && !OwnsObject(worksheet))
                throw new ArgumentException("Select a worksheet from the current project.");
            var edit = CellCommandPattern().Match(command);
            if (edit.Success)
            {
                if (worksheet == null) throw new InvalidOperationException("Select a worksheet before editing a cell.");
                string name = edit.Groups["quoted"].Success ? edit.Groups["quoted"].Value : edit.Groups["column"].Value;
                var column = worksheet.Columns.SingleOrDefault(column => string.Equals(column.Name, name, StringComparison.Ordinal));
                if (column is not NativeColumn<double> numeric)
                    throw new ArgumentException("Select an existing numeric double column by its exact name.");
                int row = int.Parse(edit.Groups["row"].Value, NumberStyles.None, CultureInfo.InvariantCulture);
                if (row < 1 || row > numeric.RowCount)
                    throw new ArgumentOutOfRangeException(nameof(input), "Row is outside the column. Rows start at 1.");
                double value = EvaluateScalarFormula(edit.Groups["expression"].Value, CreateExpressionContext(worksheet), row - 1);
                if (!double.IsFinite(value)) throw new ArgumentException("Cell expressions must produce a finite number.");
                SetCellValue(numeric, row - 1, value);
                return new(true, string.Create(CultureInfo.InvariantCulture, $"{name}[{row}] = {value:G17}"), true);
            }

            IExpressionContext context = worksheet == null ? new DictionaryExpressionContext(1) : CreateExpressionContext(worksheet);
            double result = EvaluateScalarFormula(command, context);
            return new(true, result.ToString("G17", CultureInfo.InvariantCulture));
        }
        catch (Exception error) when (error is ArgumentException or InvalidOperationException or
            ExpressionParseException or ExpressionEvaluationException or OverflowException)
        {
            return new(false, error.Message);
        }
    }

    [GeneratedRegex("""\Aset\s+(?:"(?<quoted>[^"]+)"|(?<column>[^\s"]+))\s+(?<row>[0-9]+)\s+(?<expression>[^\r\n]+)\z""",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex CellCommandPattern();
}
