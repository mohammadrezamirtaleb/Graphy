using System;
using System.Collections.Generic;

namespace Pf.Expr;

public class ExpressionParseException : Exception
{
    public int Position { get; }
    public int Length { get; }

    public ExpressionParseException(string message, int position, int length)
        : base(message)
    {
        Position = position;
        Length = length;
    }

    public ExpressionParseException(string message) : base(message) { }
    public ExpressionParseException() { }
    public ExpressionParseException(string message, Exception innerException) : base(message, innerException) { }
}

public enum BinaryOp
{
    Add,
    Subtract,
    Multiply,
    Divide,
    Modulo,
    Power,
    Equal,
    NotEqual,
    LessThan,
    LessOrEqual,
    GreaterThan,
    GreaterOrEqual,
    And,
    Or
}

public enum UnaryOp
{
    Negate,
    Plus,
    Not
}

public abstract class ExprAst
{
    public int StartPosition { get; init; }
    public int Length { get; init; }
}

public sealed class NumberAst : ExprAst
{
    public double Value { get; }
    public NumberAst(double value) => Value = value;
}

public sealed class StringAst : ExprAst
{
    public string Value { get; }
    public StringAst(string value) => Value = value;
}

public sealed class VariableAst : ExprAst
{
    public string Name { get; }
    public VariableAst(string name) => Name = name;
}

public sealed class ColumnRefAst : ExprAst
{
    public string? SheetName { get; }
    public string? ColumnName { get; }
    public int? ColumnIndex { get; } // 1-based index (e.g. col(1) -> ColumnIndex=1, or A -> ColumnIndex=1)

    public ColumnRefAst(string? sheetName, string? columnName, int? columnIndex)
    {
        SheetName = sheetName;
        ColumnName = columnName;
        ColumnIndex = columnIndex;
    }
}

public sealed class BinaryAst : ExprAst
{
    public BinaryOp Op { get; }
    public ExprAst Left { get; }
    public ExprAst Right { get; }

    public BinaryAst(BinaryOp op, ExprAst left, ExprAst right)
    {
        Op = op;
        Left = left;
        Right = right;
    }
}

public sealed class UnaryAst : ExprAst
{
    public UnaryOp Op { get; }
    public ExprAst Operand { get; }

    public UnaryAst(UnaryOp op, ExprAst operand)
    {
        Op = op;
        Operand = operand;
    }
}

public sealed class TernaryAst : ExprAst
{
    public ExprAst Condition { get; }
    public ExprAst WhenTrue { get; }
    public ExprAst WhenFalse { get; }

    public TernaryAst(ExprAst condition, ExprAst whenTrue, ExprAst whenFalse)
    {
        Condition = condition;
        WhenTrue = whenTrue;
        WhenFalse = whenFalse;
    }
}

public sealed class FunctionCallAst : ExprAst
{
    public string Name { get; }
    public IReadOnlyList<ExprAst> Arguments { get; }

    public FunctionCallAst(string name, IReadOnlyList<ExprAst> arguments)
    {
        Name = name;
        Arguments = arguments;
    }
}
