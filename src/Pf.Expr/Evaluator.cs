using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Pf.Expr;

public class ExpressionEvaluationException : Exception
{
    public int Position { get; }

    public ExpressionEvaluationException(string message, int position)
        : base(message)
    {
        Position = position;
    }

    public ExpressionEvaluationException(string message) : base(message)
    {
    }

    public ExpressionEvaluationException() { }

    public ExpressionEvaluationException(string message, Exception innerException) : base(message, innerException) { }
}

public interface IExpressionContext
{
    int RowCount { get; }
    ReadOnlySpan<double> GetColumnData(string? sheetName, string? columnName, int? columnIndex);
    bool TryGetVariable(string name, int rowIndex, out double value);
}

public sealed class DictionaryExpressionContext : IExpressionContext
{
    private readonly Dictionary<string, double[]> _columns = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, double> _variables = new(StringComparer.OrdinalIgnoreCase);
    private readonly int _rowCount;

    public int RowCount => _rowCount;

    public DictionaryExpressionContext(int rowCount)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(rowCount);
        _rowCount = rowCount;
    }

    public void AddColumn(string name, double[] data)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(data);
        _columns[name] = data;
    }

    public void SetVariable(string name, double value)
    {
        ArgumentNullException.ThrowIfNull(name);
        _variables[name] = value;
    }

    public ReadOnlySpan<double> GetColumnData(string? sheetName, string? columnName, int? columnIndex)
    {
        if (columnName != null && _columns.TryGetValue(columnName, out var data))
        {
            return data;
        }

        if (columnIndex.HasValue)
        {
            // Try column letter name like "A", "B" etc.
            string letter = GetColumnLetter(columnIndex.Value);
            if (_columns.TryGetValue(letter, out var letterData))
            {
                return letterData;
            }

            int idx = columnIndex.Value - 1;
            if (idx >= 0 && idx < _columns.Count)
            {
                return _columns.Values.ElementAt(idx);
            }
        }

        throw new ExpressionEvaluationException($"Column '{columnName ?? columnIndex?.ToString(CultureInfo.InvariantCulture)}' not found in worksheet '{sheetName ?? "default"}'.");
    }

    public bool TryGetVariable(string name, int rowIndex, out double value)
    {
        if (_variables.TryGetValue(name, out value))
        {
            return true;
        }
        value = 0;
        return false;
    }

    private static string GetColumnLetter(int colIndex)
    {
        string result = string.Empty;
        while (colIndex > 0)
        {
            colIndex--;
            result = (char)('A' + (colIndex % 26)) + result;
            colIndex /= 26;
        }
        return result;
    }
}

public sealed class Evaluator
{
    private readonly IExpressionContext _context;
    private readonly Dictionary<FunctionCallAst, double> _aggregates = [];
    private readonly Dictionary<ExprAst, double[]> _prefixSums = [];

    public Evaluator(IExpressionContext context)
    {
        _context = context ?? throw new ArgumentNullException(nameof(context));
    }

    public void EvaluateVector(ExprAst ast, Span<double> destination)
    {
        ArgumentNullException.ThrowIfNull(ast);
        int n = destination.Length;

        // Try high-performance compiled vector kernel first
        var kernel = ExpressionCompiler.TryCompileVector(ast, _context);
        if (kernel != null && n > 0)
        {
            try
            {
                var buffers = new Dictionary<string, double[]>(StringComparer.OrdinalIgnoreCase);
                var colRefs = new List<ColumnRefAst>();
                CollectColumnRefs(ast, colRefs);

                foreach (var colRef in colRefs)
                {
                    string key = ExpressionCompiler.GetColumnKey(colRef);
                    if (!buffers.ContainsKey(key))
                    {
                        var span = _context.GetColumnData(colRef.SheetName, colRef.ColumnName, colRef.ColumnIndex);
                        buffers[key] = span.ToArray();
                    }
                }

                var temp = new double[n];
                kernel(buffers, temp, n);
                temp.AsSpan().CopyTo(destination);
                return;
            }
#pragma warning disable CA1031
            catch
#pragma warning restore CA1031
            {
                // Fallback to interpreted loop
            }
        }

        for (int i = 0; i < n; i++)
        {
            destination[i] = EvaluateScalar(ast, i);
        }
    }

    private static void CollectColumnRefs(ExprAst ast, List<ColumnRefAst> colRefs)
    {
        switch (ast)
        {
            case ColumnRefAst col:
                colRefs.Add(col);
                break;
            case BinaryAst bin:
                CollectColumnRefs(bin.Left, colRefs);
                CollectColumnRefs(bin.Right, colRefs);
                break;
            case UnaryAst un:
                CollectColumnRefs(un.Operand, colRefs);
                break;
            case TernaryAst ter:
                CollectColumnRefs(ter.Condition, colRefs);
                CollectColumnRefs(ter.WhenTrue, colRefs);
                CollectColumnRefs(ter.WhenFalse, colRefs);
                break;
            case FunctionCallAst fn:
                foreach (var arg in fn.Arguments)
                {
                    CollectColumnRefs(arg, colRefs);
                }
                break;
        }
    }

    public double EvaluateScalar(ExprAst ast, int rowIndex = 0)
    {
        ArgumentNullException.ThrowIfNull(ast);

        switch (ast)
        {
            case NumberAst num:
                return num.Value;

            case VariableAst varAst:
                return ResolveVariable(varAst.Name, rowIndex, varAst.StartPosition);

            case ColumnRefAst colRef:
                return ResolveColumnCell(colRef, rowIndex);

            case UnaryAst unary:
            {
                double val = EvaluateScalar(unary.Operand, rowIndex);
                return unary.Op switch
                {
                    UnaryOp.Negate => -val,
                    UnaryOp.Plus => val,
                    UnaryOp.Not => !IsTrue(val) ? 1.0 : 0.0,
                    _ => throw new ExpressionEvaluationException($"Unsupported unary operator '{unary.Op}'.", unary.StartPosition)
                };
            }

            case BinaryAst binary:
            {
                double left = EvaluateScalar(binary.Left, rowIndex);
                if (binary.Op == BinaryOp.And && !IsTrue(left)) return 0;
                if (binary.Op == BinaryOp.Or && IsTrue(left)) return 1;
                double right = EvaluateScalar(binary.Right, rowIndex);

                return binary.Op switch
                {
                    BinaryOp.Add => left + right,
                    BinaryOp.Subtract => left - right,
                    BinaryOp.Multiply => left * right,
                    BinaryOp.Divide => right == 0 ? double.NaN : left / right,
                    BinaryOp.Modulo => right == 0 ? double.NaN : left % right,
                    BinaryOp.Power => Math.Pow(left, right),
                    BinaryOp.Equal => left == right ? 1.0 : 0.0,
                    BinaryOp.NotEqual => left != right ? 1.0 : 0.0,
                    BinaryOp.LessThan => left < right ? 1.0 : 0.0,
                    BinaryOp.LessOrEqual => left <= right ? 1.0 : 0.0,
                    BinaryOp.GreaterThan => left > right ? 1.0 : 0.0,
                    BinaryOp.GreaterOrEqual => left >= right ? 1.0 : 0.0,
                    BinaryOp.And => (IsTrue(left) && IsTrue(right)) ? 1.0 : 0.0,
                    BinaryOp.Or => (IsTrue(left) || IsTrue(right)) ? 1.0 : 0.0,
                    _ => throw new ExpressionEvaluationException($"Unsupported binary operator '{binary.Op}'.", binary.StartPosition)
                };
            }

            case TernaryAst ternary:
            {
                double cond = EvaluateScalar(ternary.Condition, rowIndex);
                return IsTrue(cond)
                    ? EvaluateScalar(ternary.WhenTrue, rowIndex)
                    : EvaluateScalar(ternary.WhenFalse, rowIndex);
            }

            case FunctionCallAst func:
                return EvaluateFunction(func, rowIndex);

            default:
                throw new ExpressionEvaluationException($"Unknown AST node type '{ast.GetType().Name}'.", ast.StartPosition);
        }
    }

    private static bool IsTrue(double value) => value != 0 && !double.IsNaN(value);

    private double ResolveVariable(string name, int rowIndex, int position)
    {
        if (string.Equals(name, "i", StringComparison.OrdinalIgnoreCase))
        {
            return rowIndex + 1; // 1-based row index per scientific standard
        }
        if (string.Equals(name, "n", StringComparison.OrdinalIgnoreCase))
        {
            return _context.RowCount;
        }
        if (string.Equals(name, "pi", StringComparison.OrdinalIgnoreCase))
        {
            return Math.PI;
        }
        if (string.Equals(name, "e", StringComparison.OrdinalIgnoreCase))
        {
            return Math.E;
        }

        if (_context.TryGetVariable(name, rowIndex, out double val))
        {
            return val;
        }

        throw new ExpressionEvaluationException($"Unknown variable or identifier '{name}'.", position);
    }

    private double ResolveColumnCell(ColumnRefAst colRef, int rowIndex)
    {
        var colData = _context.GetColumnData(colRef.SheetName, colRef.ColumnName, colRef.ColumnIndex);
        if (rowIndex >= 0 && rowIndex < colData.Length)
        {
            return colData[rowIndex];
        }
        return double.NaN;
    }

    private double EvaluateFunction(FunctionCallAst func, int rowIndex)
    {
        bool aggregate = func.Name.ToUpperInvariant() is "SUM" or "MEAN" or "AVG" or "SD" or "STD" or "SE" or "COUNT";
        if (aggregate && _aggregates.TryGetValue(func, out double cached)) return cached;
        double result = EvaluateFunctionCore(func, rowIndex);
        if (aggregate) _aggregates[func] = result;
        return result;
    }

    private double EvaluateFunctionCore(FunctionCallAst func, int rowIndex)
    {
        string name = func.Name.ToUpperInvariant();
        var args = func.Arguments;

        // Sandboxed built-in functions
        switch (name)
        {
            case "SIN" when args.Count == 1:
                return Math.Sin(EvaluateScalar(args[0], rowIndex));
            case "COS" when args.Count == 1:
                return Math.Cos(EvaluateScalar(args[0], rowIndex));
            case "TAN" when args.Count == 1:
                return Math.Tan(EvaluateScalar(args[0], rowIndex));
            case "ASIN" when args.Count == 1:
                return Math.Asin(EvaluateScalar(args[0], rowIndex));
            case "ACOS" when args.Count == 1:
                return Math.Acos(EvaluateScalar(args[0], rowIndex));
            case "ATAN" when args.Count == 1:
                return Math.Atan(EvaluateScalar(args[0], rowIndex));
            case "ATAN2" when args.Count == 2:
                return Math.Atan2(EvaluateScalar(args[0], rowIndex), EvaluateScalar(args[1], rowIndex));
            case "SINH" when args.Count == 1:
                return Math.Sinh(EvaluateScalar(args[0], rowIndex));
            case "COSH" when args.Count == 1:
                return Math.Cosh(EvaluateScalar(args[0], rowIndex));
            case "TANH" when args.Count == 1:
                return Math.Tanh(EvaluateScalar(args[0], rowIndex));
            case "EXP" when args.Count == 1:
                return Math.Exp(EvaluateScalar(args[0], rowIndex));
            case "LOG" or "LN" when args.Count == 1:
                return Math.Log(EvaluateScalar(args[0], rowIndex));
            case "LOG10" when args.Count == 1:
                return Math.Log10(EvaluateScalar(args[0], rowIndex));
            case "LOG2" when args.Count == 1:
                return Math.Log2(EvaluateScalar(args[0], rowIndex));
            case "SQRT" when args.Count == 1:
                return Math.Sqrt(EvaluateScalar(args[0], rowIndex));
            case "ABS" when args.Count == 1:
                return Math.Abs(EvaluateScalar(args[0], rowIndex));
            case "FLOOR" when args.Count == 1:
                return Math.Floor(EvaluateScalar(args[0], rowIndex));
            case "CEIL" when args.Count == 1:
                return Math.Ceiling(EvaluateScalar(args[0], rowIndex));
            case "ROUND" when args.Count == 1:
                return Math.Round(EvaluateScalar(args[0], rowIndex));
            case "ROUND" when args.Count == 2:
                return Math.Round(EvaluateScalar(args[0], rowIndex), (int)EvaluateScalar(args[1], rowIndex));
            case "SIGN" when args.Count == 1:
                return Math.Sign(EvaluateScalar(args[0], rowIndex));
            case "POW" when args.Count == 2:
                return Math.Pow(EvaluateScalar(args[0], rowIndex), EvaluateScalar(args[1], rowIndex));
            case "MIN" when args.Count == 2:
                return Math.Min(EvaluateScalar(args[0], rowIndex), EvaluateScalar(args[1], rowIndex));
            case "MAX" when args.Count == 2:
                return Math.Max(EvaluateScalar(args[0], rowIndex), EvaluateScalar(args[1], rowIndex));
            case "CLAMP" when args.Count == 3:
                return Math.Clamp(EvaluateScalar(args[0], rowIndex), EvaluateScalar(args[1], rowIndex), EvaluateScalar(args[2], rowIndex));
            case "IF" when args.Count == 3:
                return IsTrue(EvaluateScalar(args[0], rowIndex))
                    ? EvaluateScalar(args[1], rowIndex)
                    : EvaluateScalar(args[2], rowIndex);

            case "LOOKUP" when args.Count == 3:
            {
                double query = EvaluateScalar(args[0], rowIndex);
                var keys = GetColumnSpan(args[1]); var values = GetColumnSpan(args[2]);
                if (keys.Length != values.Length) throw new ExpressionEvaluationException("Lookup columns must have equal lengths.");
                for (int k = 0; k < keys.Length; k++) if (keys[k] == query) return values[k];
                return double.NaN;
            }
            // Vector aggregate / rolling functions: sum, mean, avg, sd, se, count, cumsum, diff, lag, lead
            case "SUM" when args.Count == 1:
                return CalculateSum(args[0]);
            case "MEAN" or "AVG" when args.Count == 1:
                return CalculateMean(args[0]);
            case "SD" or "STD" when args.Count == 1:
                return CalculateStandardDeviation(args[0]);
            case "SE" when args.Count == 1:
                return CalculateStandardError(args[0]);
            case "COUNT" when args.Count == 1:
                return GetColumnSpan(args[0]).Length;
            case "CUMSUM" when args.Count == 1:
                return CalculateCumSum(args[0], rowIndex);
            case "DIFF" when args.Count == 1:
                return CalculateDiff(args[0], rowIndex);
            case "LAG" when args.Count is 1 or 2:
            {
                int k = args.Count == 2 ? (int)EvaluateScalar(args[1], rowIndex) : 1;
                return CalculateLag(args[0], rowIndex, k);
            }
            case "LEAD" when args.Count is 1 or 2:
            {
                int k = args.Count == 2 ? (int)EvaluateScalar(args[1], rowIndex) : 1;
                return CalculateLead(args[0], rowIndex, k);
            }
            case "MOVAVG" when args.Count == 2:
            {
                int window = (int)EvaluateScalar(args[1], rowIndex);
                return CalculateMovingAverage(args[0], rowIndex, window);
            }

            default:
                throw new ExpressionEvaluationException($"Unknown function '{func.Name}' with {args.Count} arguments.", func.StartPosition);
        }
    }

    private ReadOnlySpan<double> GetColumnSpan(ExprAst ast)
    {
        if (ast is ColumnRefAst colRef)
        {
            return _context.GetColumnData(colRef.SheetName, colRef.ColumnName, colRef.ColumnIndex);
        }
        if (ast is FunctionCallAst range && range.Name.Equals("range", StringComparison.OrdinalIgnoreCase) && range.Arguments.Count == 3)
        {
            var source = GetColumnSpan(range.Arguments[0]);
            double first = EvaluateScalar(range.Arguments[1]), last = EvaluateScalar(range.Arguments[2]);
            if (!double.IsFinite(first) || !double.IsFinite(last) || first != Math.Truncate(first) || last != Math.Truncate(last)
                || first < 1 || last < first || last > source.Length)
                throw new ExpressionEvaluationException("Range uses inclusive 1-based integer bounds within the column.");
            return source.Slice((int)first - 1, (int)(last - first + 1));
        }
        throw new ExpressionEvaluationException("Aggregate function expects a column reference argument.", ast.StartPosition);
    }

    private double CalculateSum(ExprAst colAst)
    {
        var span = GetColumnSpan(colAst);
        double sum = 0;
        for (int i = 0; i < span.Length; i++)
        {
            if (!double.IsNaN(span[i]))
            {
                sum += span[i];
            }
        }
        return sum;
    }

    private double CalculateMean(ExprAst colAst)
    {
        var span = GetColumnSpan(colAst);
        double sum = 0;
        int count = 0;
        for (int i = 0; i < span.Length; i++)
        {
            if (!double.IsNaN(span[i]))
            {
                sum += span[i];
                count++;
            }
        }
        return count > 0 ? sum / count : double.NaN;
    }

    private double CalculateStandardDeviation(ExprAst colAst)
    {
        var span = GetColumnSpan(colAst);
        double mean = CalculateMean(colAst);
        if (double.IsNaN(mean)) return double.NaN;

        double sumSq = 0;
        int count = 0;
        for (int i = 0; i < span.Length; i++)
        {
            if (!double.IsNaN(span[i]))
            {
                double d = span[i] - mean;
                sumSq += d * d;
                count++;
            }
        }
        return count > 1 ? Math.Sqrt(sumSq / (count - 1)) : double.NaN;
    }

    private double CalculateStandardError(ExprAst colAst)
    {
        var span = GetColumnSpan(colAst);
        double sd = CalculateStandardDeviation(colAst);
        int count = 0;
        for (int i = 0; i < span.Length; i++)
        {
            if (!double.IsNaN(span[i])) count++;
        }
        return count > 0 ? sd / Math.Sqrt(count) : double.NaN;
    }

    private double CalculateCumSum(ExprAst colAst, int rowIndex)
    {
        var span = GetColumnSpan(colAst);
        if (!_prefixSums.TryGetValue(colAst, out var prefix))
        {
            prefix = new double[span.Length + 1];
            for (int i = 0; i < span.Length; i++) prefix[i + 1] = prefix[i] + (double.IsNaN(span[i]) ? 0 : span[i]);
            _prefixSums[colAst] = prefix;
        }
        return prefix[Math.Clamp(rowIndex + 1, 0, span.Length)];
    }

    private double CalculateDiff(ExprAst colAst, int rowIndex)
    {
        var span = GetColumnSpan(colAst);
        if (rowIndex <= 0 || rowIndex >= span.Length) return double.NaN;
        return span[rowIndex] - span[rowIndex - 1];
    }

    private double CalculateLag(ExprAst colAst, int rowIndex, int k)
    {
        var span = GetColumnSpan(colAst);
        int target = rowIndex - k;
        if (target < 0 || target >= span.Length) return double.NaN;
        return span[target];
    }

    private double CalculateLead(ExprAst colAst, int rowIndex, int k)
    {
        var span = GetColumnSpan(colAst);
        int target = rowIndex + k;
        if (target < 0 || target >= span.Length) return double.NaN;
        return span[target];
    }

    private double CalculateMovingAverage(ExprAst colAst, int rowIndex, int window)
    {
        if (window <= 0) return double.NaN;
        var span = GetColumnSpan(colAst);
        int start = Math.Max(0, rowIndex - window + 1);
        int end = Math.Min(rowIndex, span.Length - 1);
        double sum = 0;
        int count = 0;
        for (int i = start; i <= end; i++)
        {
            if (!double.IsNaN(span[i]))
            {
                sum += span[i];
                count++;
            }
        }
        return count > 0 ? sum / count : double.NaN;
    }
}

public static class ExpressionEngine
{
    private static readonly string[] BuiltInKeywordsAndFunctions =
    [
        "sin", "cos", "tan", "asin", "acos", "atan", "atan2", "sinh", "cosh", "tanh",
        "exp", "log", "ln", "log10", "log2", "sqrt", "abs", "floor", "ceil", "round",
        "sign", "pow", "min", "max", "clamp", "if",
        "sum", "mean", "avg", "sd", "std", "se", "count", "cumsum", "diff", "lag", "lead", "movavg", "range", "lookup",
        "i", "n", "pi", "e", "and", "or", "not"
    ];

    public static ExprAst Parse(string expression)
    {
        ArgumentNullException.ThrowIfNull(expression);
        var tokenizer = new Tokenizer(expression);
        var tokens = tokenizer.Tokenize();
        if (tokens.Count > 512) throw new ExpressionParseException("Expression exceeds the 512-token safety limit.", 0, expression.Length);
        var parser = new Parser(tokens);
        return parser.Parse();
    }

    public static void EvaluateVector(string expression, IExpressionContext context, Span<double> destination)
    {
        ArgumentNullException.ThrowIfNull(expression);
        ArgumentNullException.ThrowIfNull(context);
        var ast = Parse(expression);
        var evaluator = new Evaluator(context);
        evaluator.EvaluateVector(ast, destination);
    }

    public static double EvaluateScalar(string expression, IExpressionContext context, int rowIndex = 0)
    {
        ArgumentNullException.ThrowIfNull(expression);
        ArgumentNullException.ThrowIfNull(context);
        var ast = Parse(expression);
        var evaluator = new Evaluator(context);
        return evaluator.EvaluateScalar(ast, rowIndex);
    }

    public static bool TryValidate(string expression, out string? errorMessage, out int errorPosition, out int errorLength)
    {
        ArgumentNullException.ThrowIfNull(expression);
        try
        {
            var ast = Parse(expression);
            errorMessage = null;
            errorPosition = 0;
            errorLength = 0;
            return true;
        }
        catch (ExpressionParseException ex)
        {
            errorMessage = ex.Message;
            errorPosition = ex.Position;
            errorLength = ex.Length > 0 ? ex.Length : 1;
            return false;
        }
#pragma warning disable CA1031 // Catch general exception for syntax validation error reporting
        catch (Exception ex)
#pragma warning restore CA1031
        {
            errorMessage = ex.Message;
            errorPosition = 0;
            errorLength = expression.Length;
            return false;
        }
    }

    public static IReadOnlyList<string> GetCompletions(string prefix)
    {
        if (string.IsNullOrEmpty(prefix)) return BuiltInKeywordsAndFunctions;
        return BuiltInKeywordsAndFunctions
            .Where(f => f.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            .ToList();
    }

    public static IReadOnlyList<double> LivePreview(string expression, IExpressionContext context, int count = 5)
    {
        ArgumentNullException.ThrowIfNull(expression);
        ArgumentNullException.ThrowIfNull(context);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(count);
        int n = Math.Min(count, context.RowCount);
        if (n <= 0) n = count; // If row count not known, generate count
        var result = new double[n];
        EvaluateVector(expression, context, result);
        return result;
    }
}
