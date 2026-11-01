using System;
using System.Collections.Generic;
using System.Linq.Expressions;
using System.Reflection;

namespace Pf.Expr;

public static class ExpressionCompiler
{
    private static readonly MethodInfo MathPow = typeof(Math).GetMethod(nameof(Math.Pow), [typeof(double), typeof(double)])!;
    private static readonly MethodInfo MathSin = typeof(Math).GetMethod(nameof(Math.Sin), [typeof(double)])!;
    private static readonly MethodInfo MathCos = typeof(Math).GetMethod(nameof(Math.Cos), [typeof(double)])!;
    private static readonly MethodInfo MathTan = typeof(Math).GetMethod(nameof(Math.Tan), [typeof(double)])!;
    private static readonly MethodInfo MathExp = typeof(Math).GetMethod(nameof(Math.Exp), [typeof(double)])!;
    private static readonly MethodInfo MathLog = typeof(Math).GetMethod(nameof(Math.Log), [typeof(double)])!;
    private static readonly MethodInfo MathLog10 = typeof(Math).GetMethod(nameof(Math.Log10), [typeof(double)])!;
    private static readonly MethodInfo MathLog2 = typeof(Math).GetMethod(nameof(Math.Log2), [typeof(double)])!;
    private static readonly MethodInfo MathSqrt = typeof(Math).GetMethod(nameof(Math.Sqrt), [typeof(double)])!;
    private static readonly MethodInfo MathAbs = typeof(Math).GetMethod(nameof(Math.Abs), [typeof(double)])!;
    private static readonly MethodInfo MathFloor = typeof(Math).GetMethod(nameof(Math.Floor), [typeof(double)])!;
    private static readonly MethodInfo MathCeiling = typeof(Math).GetMethod(nameof(Math.Ceiling), [typeof(double)])!;
    private static readonly MethodInfo MathRound = typeof(Math).GetMethod(nameof(Math.Round), [typeof(double)])!;
    private static readonly MethodInfo MathSign = typeof(Math).GetMethod(nameof(Math.Sign), [typeof(double)])!;
    private static readonly MethodInfo MathMin = typeof(Math).GetMethod(nameof(Math.Min), [typeof(double), typeof(double)])!;
    private static readonly MethodInfo MathMax = typeof(Math).GetMethod(nameof(Math.Max), [typeof(double), typeof(double)])!;

    public delegate void VectorKernel(IReadOnlyDictionary<string, double[]> columnBuffers, double[] destination, int count);

    public static VectorKernel? TryCompileVector(ExprAst ast, IExpressionContext context)
    {
        ArgumentNullException.ThrowIfNull(ast);
        ArgumentNullException.ThrowIfNull(context);
        try
        {
            // Collect all column references
            var colRefs = new List<ColumnRefAst>();
            CollectColumnRefs(ast, colRefs);

            // Parameter expressions
            var buffersParam = Expression.Parameter(typeof(IReadOnlyDictionary<string, double[]>), "buffers");
            var destParam = Expression.Parameter(typeof(double[]), "destination");
            var countParam = Expression.Parameter(typeof(int), "count");
            var indexVar = Expression.Variable(typeof(int), "i");

            // Local variables for column arrays
            var colLocalVars = new Dictionary<string, ParameterExpression>(StringComparer.OrdinalIgnoreCase);
            var initExpressions = new List<Expression>();

            var dictIndexer = typeof(IReadOnlyDictionary<string, double[]>).GetProperty("Item")!.GetGetMethod()!;

            foreach (var colRef in colRefs)
            {
                string key = GetColumnKey(colRef);
                if (!colLocalVars.ContainsKey(key))
                {
                    var varExpr = Expression.Variable(typeof(double[]), $"arr_{key}");
                    colLocalVars[key] = varExpr;

                    // arr = buffers[key]
                    var assign = Expression.Assign(varExpr, Expression.Call(buffersParam, dictIndexer, Expression.Constant(key)));
                    initExpressions.Add(assign);
                }
            }

            // Build scalar expression for row i
            var rowCountVar = Expression.Variable(typeof(int), "rowCount");
            initExpressions.Add(Expression.Assign(rowCountVar, Expression.Constant(context.RowCount)));
            var rowExpr = BuildRowExpression(ast, colLocalVars, indexVar, rowCountVar);

            // Loop:
            // for (int i = 0; i < count; i++) { destination[i] = rowExpr; }
            var loopBreak = Expression.Label();
            var loopBody = Expression.Block(
                Expression.IfThen(
                    Expression.GreaterThanOrEqual(indexVar, countParam),
                    Expression.Break(loopBreak)
                ),
                Expression.Assign(
                    Expression.ArrayAccess(destParam, indexVar),
                    rowExpr
                ),
                Expression.PreIncrementAssign(indexVar)
            );

            var loop = Expression.Loop(loopBody, loopBreak);

            var blockVariables = new List<ParameterExpression> { indexVar, rowCountVar };
            blockVariables.AddRange(colLocalVars.Values);

            var blockExpressions = new List<Expression>
            {
                Expression.Assign(indexVar, Expression.Constant(0))
            };
            blockExpressions.AddRange(initExpressions);
            blockExpressions.Add(loop);

            var fullBlock = Expression.Block(blockVariables, blockExpressions);

            var lambda = Expression.Lambda<VectorKernel>(fullBlock, buffersParam, destParam, countParam);
            return lambda.Compile();
        }
#pragma warning disable CA1031 // Fall back to interpreter if compilation fails for any reason
        catch
#pragma warning restore CA1031
        {
            // Fall back to interpreter if dynamic compilation cannot handle specialized functions
            return null;
        }
    }

    internal static string GetColumnKey(ColumnRefAst column) =>
        string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{column.SheetName}\u001f{column.ColumnName}\u001f{column.ColumnIndex}");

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

    private static Expression BuildRowExpression(ExprAst ast, Dictionary<string, ParameterExpression> colLocalVars, ParameterExpression indexVar, ParameterExpression countParam)
    {
        return ast switch
        {
            NumberAst num => Expression.Constant(num.Value),
            VariableAst varAst when string.Equals(varAst.Name, "i", StringComparison.OrdinalIgnoreCase) =>
                Expression.Convert(Expression.Add(indexVar, Expression.Constant(1)), typeof(double)),
            VariableAst varAst when string.Equals(varAst.Name, "n", StringComparison.OrdinalIgnoreCase) =>
                Expression.Convert(countParam, typeof(double)),
            VariableAst varAst when string.Equals(varAst.Name, "pi", StringComparison.OrdinalIgnoreCase) =>
                Expression.Constant(Math.PI),
            VariableAst varAst when string.Equals(varAst.Name, "e", StringComparison.OrdinalIgnoreCase) =>
                Expression.Constant(Math.E),

            ColumnRefAst colRef =>
                Expression.ArrayAccess(colLocalVars[GetColumnKey(colRef)], indexVar),

            UnaryAst un when un.Op == UnaryOp.Negate =>
                Expression.Negate(BuildRowExpression(un.Operand, colLocalVars, indexVar, countParam)),
            UnaryAst un when un.Op == UnaryOp.Plus =>
                BuildRowExpression(un.Operand, colLocalVars, indexVar, countParam),

            BinaryAst bin => BuildBinaryExpression(bin, colLocalVars, indexVar, countParam),

            TernaryAst ter =>
                Expression.Condition(
                    BuildCondition(BuildRowExpression(ter.Condition, colLocalVars, indexVar, countParam)),
                    BuildRowExpression(ter.WhenTrue, colLocalVars, indexVar, countParam),
                    BuildRowExpression(ter.WhenFalse, colLocalVars, indexVar, countParam)
                ),

            FunctionCallAst fn => BuildFunctionCall(fn, colLocalVars, indexVar, countParam),

            _ => throw new NotSupportedException($"Node type {ast.GetType().Name} not supported in compiled kernel.")
        };
    }

    private static BinaryExpression BuildCondition(Expression value) => Expression.AndAlso(
        Expression.NotEqual(value, Expression.Constant(0.0)),
        Expression.Not(Expression.Call(typeof(double).GetMethod(nameof(double.IsNaN), [typeof(double)])!, value)));

    private static Expression BuildBinaryExpression(BinaryAst bin, Dictionary<string, ParameterExpression> colLocalVars, ParameterExpression indexVar, ParameterExpression countParam)
    {
        var left = BuildRowExpression(bin.Left, colLocalVars, indexVar, countParam);
        var right = BuildRowExpression(bin.Right, colLocalVars, indexVar, countParam);

        return bin.Op switch
        {
            BinaryOp.Add => Expression.Add(left, right),
            BinaryOp.Subtract => Expression.Subtract(left, right),
            BinaryOp.Multiply => Expression.Multiply(left, right),
            BinaryOp.Divide => Expression.Condition(Expression.Equal(right, Expression.Constant(0.0)), Expression.Constant(double.NaN), Expression.Divide(left, right)),
            BinaryOp.Modulo => Expression.Condition(Expression.Equal(right, Expression.Constant(0.0)), Expression.Constant(double.NaN), Expression.Modulo(left, right)),
            BinaryOp.Power => Expression.Call(MathPow, left, right),
            BinaryOp.Equal => Expression.Condition(Expression.Equal(left, right), Expression.Constant(1.0), Expression.Constant(0.0)),
            BinaryOp.NotEqual => Expression.Condition(Expression.NotEqual(left, right), Expression.Constant(1.0), Expression.Constant(0.0)),
            BinaryOp.LessThan => Expression.Condition(Expression.LessThan(left, right), Expression.Constant(1.0), Expression.Constant(0.0)),
            BinaryOp.LessOrEqual => Expression.Condition(Expression.LessThanOrEqual(left, right), Expression.Constant(1.0), Expression.Constant(0.0)),
            BinaryOp.GreaterThan => Expression.Condition(Expression.GreaterThan(left, right), Expression.Constant(1.0), Expression.Constant(0.0)),
            BinaryOp.GreaterOrEqual => Expression.Condition(Expression.GreaterThanOrEqual(left, right), Expression.Constant(1.0), Expression.Constant(0.0)),
            _ => throw new NotSupportedException($"Binary op {bin.Op} not supported in compiled vector.")
        };
    }

    private static Expression BuildFunctionCall(FunctionCallAst fn, Dictionary<string, ParameterExpression> colLocalVars, ParameterExpression indexVar, ParameterExpression countParam)
    {
        string name = fn.Name.ToUpperInvariant();
        var args = fn.Arguments;

        if (args.Count == 1)
        {
            var arg = BuildRowExpression(args[0], colLocalVars, indexVar, countParam);
            MethodInfo? method = name switch
            {
                "SIN" => MathSin,
                "COS" => MathCos,
                "TAN" => MathTan,
                "EXP" => MathExp,
                "LOG" or "LN" => MathLog,
                "LOG10" => MathLog10,
                "LOG2" => MathLog2,
                "SQRT" => MathSqrt,
                "ABS" => MathAbs,
                "FLOOR" => MathFloor,
                "CEIL" => MathCeiling,
                "ROUND" => MathRound,
                "SIGN" => MathSign,
                _ => null
            };

            if (method != null)
            {
                var call = Expression.Call(method, arg);
                return method.ReturnType == typeof(int) ? Expression.Convert(call, typeof(double)) : call;
            }
        }
        else if (args.Count == 2)
        {
            var arg1 = BuildRowExpression(args[0], colLocalVars, indexVar, countParam);
            var arg2 = BuildRowExpression(args[1], colLocalVars, indexVar, countParam);

            MethodInfo? method = name switch
            {
                "POW" => MathPow,
                "MIN" => MathMin,
                "MAX" => MathMax,
                _ => null
            };

            if (method != null)
            {
                return Expression.Call(method, arg1, arg2);
            }
        }

        throw new NotSupportedException($"Function '{fn.Name}' not directly compilable in JIT vector kernel.");
    }
}
