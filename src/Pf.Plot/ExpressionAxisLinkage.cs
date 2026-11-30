using System.Linq.Expressions;
using Pf.Expr;

namespace Pf.Plot;

/// <summary>A reproducible axis mapping compiled from scalar arithmetic in x.</summary>
public sealed class ExpressionAxisLinkage : AxisLinkage
{
    private readonly Func<double, double> _forward;
    private readonly Func<double, double>? _inverse;
    /// <summary>Gets the master-to-slave expression.</summary>
    public string ForwardExpression { get; }
    /// <summary>Gets the optional slave-to-master expression.</summary>
    public string? InverseExpression { get; }
    /// <summary>Whether the original compiled delegates are still installed.</summary>
    public bool IsPersistable => Mode == AxisLinkMode.Formula &&
        ReferenceEquals(ForwardTransform, _forward) && ReferenceEquals(InverseTransform, _inverse);

    /// <summary>Creates a mapping using x, arithmetic, powers and supported scalar functions.</summary>
    public ExpressionAxisLinkage(Axis masterAxis, string forwardExpression, string? inverseExpression = null)
        : base(masterAxis, AxisLinkMode.Formula)
    {
        ForwardExpression = forwardExpression;
        InverseExpression = inverseExpression;
        ForwardTransform = _forward = Compile(forwardExpression);
        InverseTransform = _inverse = inverseExpression == null ? null : Compile(inverseExpression);
    }

    private static Func<double, double> Compile(string text)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(text);
        if (text.Length > 4096) throw new ArgumentException("Axis expression exceeds 4096 characters.", nameof(text));
        var x = Expression.Parameter(typeof(double), "x");
        var compiled = Expression.Lambda<Func<double, double>>(Build(ExpressionEngine.Parse(text), x), x).Compile();
        return value =>
        {
            double result = compiled(value);
            return double.IsFinite(result) ? result : throw new ArgumentException("Axis expression must produce a finite value.");
        };
    }

    private static Expression Build(ExprAst ast, ParameterExpression x) => ast switch
    {
        NumberAst number => Expression.Constant(number.Value),
        VariableAst { Name: "x" } => x,
        ColumnRefAst { SheetName: null, ColumnName: "x" } => x,
        UnaryAst { Op: UnaryOp.Plus } unary => Build(unary.Operand, x),
        UnaryAst { Op: UnaryOp.Negate } unary => Expression.Negate(Build(unary.Operand, x)),
        BinaryAst binary => Binary(binary, x),
        FunctionCallAst function when function.Arguments.Count == 1 => Function(function, x),
        _ => throw new ArgumentException("Axis formulas support only x, numbers, arithmetic and scalar functions.")
    };

    private static BinaryExpression Binary(BinaryAst binary, ParameterExpression x)
    {
        var left = Build(binary.Left, x);
        var right = Build(binary.Right, x);
        return binary.Op switch
        {
            BinaryOp.Add => Expression.Add(left, right), BinaryOp.Subtract => Expression.Subtract(left, right),
            BinaryOp.Multiply => Expression.Multiply(left, right), BinaryOp.Divide => Expression.Divide(left, right),
            BinaryOp.Modulo => Expression.Modulo(left, right), BinaryOp.Power => Expression.Power(left, right),
            _ => throw new ArgumentException("Unsupported axis operator.")
        };
    }

    private static MethodCallExpression Function(FunctionCallAst function, ParameterExpression x)
    {
        string name = function.Name switch
        {
            "sqrt" => nameof(Math.Sqrt), "abs" => nameof(Math.Abs), "sin" => nameof(Math.Sin),
            "cos" => nameof(Math.Cos), "exp" => nameof(Math.Exp), "ln" or "log" => nameof(Math.Log),
            "log10" => nameof(Math.Log10), "log2" => nameof(Math.Log2),
            _ => throw new ArgumentException("Unsupported axis function.")
        };
        return Expression.Call(typeof(Math).GetMethod(name, [typeof(double)])!, Build(function.Arguments[0], x));
    }
}
