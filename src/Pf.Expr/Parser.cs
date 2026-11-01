using System;
using System.Collections.Generic;
using System.Globalization;

namespace Pf.Expr;

public sealed class Parser
{
    private readonly IReadOnlyList<Token> _tokens;
    private int _idx;

    public Parser(IReadOnlyList<Token> tokens)
    {
        _tokens = tokens ?? throw new ArgumentNullException(nameof(tokens));
        _idx = 0;
    }

    private Token Current => _idx < _tokens.Count ? _tokens[_idx] : _tokens[^1];

    private Token Match(TokenType type)
    {
        if (Current.Type == type)
        {
            var t = Current;
            _idx++;
            return t;
        }
        throw new ExpressionParseException($"Expected token '{type}', but found '{Current.Type}' ('{Current.Text}') at position {Current.StartPosition}.", Current.StartPosition, Current.Length);
    }

    private bool Check(TokenType type) => Current.Type == type;

    private bool CheckAndConsume(TokenType type, out Token token)
    {
        if (Check(type))
        {
            token = Current;
            _idx++;
            return true;
        }
        token = default;
        return false;
    }

    public ExprAst Parse()
    {
        var expr = ParseTernary();
        if (Current.Type != TokenType.EndOfFile)
        {
            throw new ExpressionParseException($"Unexpected token '{Current.Text}' at position {Current.StartPosition}.", Current.StartPosition, Current.Length);
        }
        return expr;
    }

    // Ternary: condition ? whenTrue : whenFalse
    private ExprAst ParseTernary()
    {
        var condition = ParseLogicalOr();

        if (CheckAndConsume(TokenType.Question, out var qToken))
        {
            var whenTrue = ParseTernary();
            Match(TokenType.Colon);
            var whenFalse = ParseTernary();

            return new TernaryAst(condition, whenTrue, whenFalse)
            {
                StartPosition = condition.StartPosition,
                Length = (whenFalse.StartPosition + whenFalse.Length) - condition.StartPosition
            };
        }

        return condition;
    }

    // Logical OR: expr || expr, expr or expr
    private ExprAst ParseLogicalOr()
    {
        var left = ParseLogicalAnd();

        while (CheckAndConsume(TokenType.Or, out _))
        {
            var right = ParseLogicalAnd();
            left = new BinaryAst(BinaryOp.Or, left, right)
            {
                StartPosition = left.StartPosition,
                Length = (right.StartPosition + right.Length) - left.StartPosition
            };
        }

        return left;
    }

    // Logical AND: expr && expr, expr and expr
    private ExprAst ParseLogicalAnd()
    {
        var left = ParseEquality();

        while (CheckAndConsume(TokenType.And, out _))
        {
            var right = ParseEquality();
            left = new BinaryAst(BinaryOp.And, left, right)
            {
                StartPosition = left.StartPosition,
                Length = (right.StartPosition + right.Length) - left.StartPosition
            };
        }

        return left;
    }

    // Equality: ==, !=
    private ExprAst ParseEquality()
    {
        var left = ParseRelational();

        while (true)
        {
            if (CheckAndConsume(TokenType.Equal, out _))
            {
                var right = ParseRelational();
                left = new BinaryAst(BinaryOp.Equal, left, right)
                {
                    StartPosition = left.StartPosition,
                    Length = (right.StartPosition + right.Length) - left.StartPosition
                };
            }
            else if (CheckAndConsume(TokenType.NotEqual, out _))
            {
                var right = ParseRelational();
                left = new BinaryAst(BinaryOp.NotEqual, left, right)
                {
                    StartPosition = left.StartPosition,
                    Length = (right.StartPosition + right.Length) - left.StartPosition
                };
            }
            else
            {
                break;
            }
        }

        return left;
    }

    // Relational: <, <=, >, >=
    private ExprAst ParseRelational()
    {
        var left = ParseAdditive();

        while (true)
        {
            if (CheckAndConsume(TokenType.Less, out _))
            {
                var right = ParseAdditive();
                left = new BinaryAst(BinaryOp.LessThan, left, right)
                {
                    StartPosition = left.StartPosition,
                    Length = (right.StartPosition + right.Length) - left.StartPosition
                };
            }
            else if (CheckAndConsume(TokenType.LessOrEqual, out _))
            {
                var right = ParseAdditive();
                left = new BinaryAst(BinaryOp.LessOrEqual, left, right)
                {
                    StartPosition = left.StartPosition,
                    Length = (right.StartPosition + right.Length) - left.StartPosition
                };
            }
            else if (CheckAndConsume(TokenType.Greater, out _))
            {
                var right = ParseAdditive();
                left = new BinaryAst(BinaryOp.GreaterThan, left, right)
                {
                    StartPosition = left.StartPosition,
                    Length = (right.StartPosition + right.Length) - left.StartPosition
                };
            }
            else if (CheckAndConsume(TokenType.GreaterOrEqual, out _))
            {
                var right = ParseAdditive();
                left = new BinaryAst(BinaryOp.GreaterOrEqual, left, right)
                {
                    StartPosition = left.StartPosition,
                    Length = (right.StartPosition + right.Length) - left.StartPosition
                };
            }
            else
            {
                break;
            }
        }

        return left;
    }

    // Additive: +, -
    private ExprAst ParseAdditive()
    {
        var left = ParseMultiplicative();

        while (true)
        {
            if (CheckAndConsume(TokenType.Plus, out _))
            {
                var right = ParseMultiplicative();
                left = new BinaryAst(BinaryOp.Add, left, right)
                {
                    StartPosition = left.StartPosition,
                    Length = (right.StartPosition + right.Length) - left.StartPosition
                };
            }
            else if (CheckAndConsume(TokenType.Minus, out _))
            {
                var right = ParseMultiplicative();
                left = new BinaryAst(BinaryOp.Subtract, left, right)
                {
                    StartPosition = left.StartPosition,
                    Length = (right.StartPosition + right.Length) - left.StartPosition
                };
            }
            else
            {
                break;
            }
        }

        return left;
    }

    // Multiplicative: *, /, %
    private ExprAst ParseMultiplicative()
    {
        var left = ParsePower();

        while (true)
        {
            if (CheckAndConsume(TokenType.Multiply, out _))
            {
                var right = ParsePower();
                left = new BinaryAst(BinaryOp.Multiply, left, right)
                {
                    StartPosition = left.StartPosition,
                    Length = (right.StartPosition + right.Length) - left.StartPosition
                };
            }
            else if (CheckAndConsume(TokenType.Divide, out _))
            {
                var right = ParsePower();
                left = new BinaryAst(BinaryOp.Divide, left, right)
                {
                    StartPosition = left.StartPosition,
                    Length = (right.StartPosition + right.Length) - left.StartPosition
                };
            }
            else if (CheckAndConsume(TokenType.Modulo, out _))
            {
                var right = ParsePower();
                left = new BinaryAst(BinaryOp.Modulo, left, right)
                {
                    StartPosition = left.StartPosition,
                    Length = (right.StartPosition + right.Length) - left.StartPosition
                };
            }
            else
            {
                break;
            }
        }

        return left;
    }

    // Power: ^ (Right associative)
    private ExprAst ParsePower()
    {
        var left = ParseUnary();

        if (CheckAndConsume(TokenType.Power, out _))
        {
            var right = ParsePower(); // Right associative recursion
            return new BinaryAst(BinaryOp.Power, left, right)
            {
                StartPosition = left.StartPosition,
                Length = (right.StartPosition + right.Length) - left.StartPosition
            };
        }

        return left;
    }

    // Unary: -, +, !, not
    private ExprAst ParseUnary()
    {
        if (CheckAndConsume(TokenType.Minus, out var minusToken))
        {
            var operand = ParseUnary();
            return new UnaryAst(UnaryOp.Negate, operand)
            {
                StartPosition = minusToken.StartPosition,
                Length = (operand.StartPosition + operand.Length) - minusToken.StartPosition
            };
        }

        if (CheckAndConsume(TokenType.Plus, out var plusToken))
        {
            var operand = ParseUnary();
            return new UnaryAst(UnaryOp.Plus, operand)
            {
                StartPosition = plusToken.StartPosition,
                Length = (operand.StartPosition + operand.Length) - plusToken.StartPosition
            };
        }

        if (CheckAndConsume(TokenType.Not, out var notToken) || CheckAndConsume(TokenType.Exclamation, out notToken))
        {
            var operand = ParseUnary();
            return new UnaryAst(UnaryOp.Not, operand)
            {
                StartPosition = notToken.StartPosition,
                Length = (operand.StartPosition + operand.Length) - notToken.StartPosition
            };
        }

        return ParsePrimary();
    }

    // Primary: numbers, strings, bracketed cols, identifier / function calls, parens
    private ExprAst ParsePrimary()
    {
        var tok = Current;

        // Number literal
        if (CheckAndConsume(TokenType.Number, out var numToken))
        {
            return new NumberAst(numToken.NumberValue)
            {
                StartPosition = numToken.StartPosition,
                Length = numToken.Length
            };
        }

        // String literal
        if (CheckAndConsume(TokenType.TextLiteral, out var strToken))
        {
            return new StringAst(strToken.Text)
            {
                StartPosition = strToken.StartPosition,
                Length = strToken.Length
            };
        }

        // Bracketed column: [Voltage]
        if (CheckAndConsume(TokenType.ColumnRef, out var colToken))
        {
            return new ColumnRefAst(null, colToken.Text, null)
            {
                StartPosition = colToken.StartPosition,
                Length = colToken.Length
            };
        }

        // Parentheses: ( expr )
        if (CheckAndConsume(TokenType.OpenParen, out var parenToken))
        {
            var inner = ParseTernary();
            var close = Match(TokenType.CloseParen);
            return inner;
        }

        // Identifiers: functions, variables, cross-sheet refs, column letters
        if (CheckAndConsume(TokenType.Identifier, out var idToken))
        {
            // Check for cross-sheet reference: SheetName!A or SheetName!col("...") or SheetName![Col]
            if (CheckAndConsume(TokenType.Exclamation, out _))
            {
                string sheetName = idToken.Text;

                if (CheckAndConsume(TokenType.ColumnRef, out var crossColToken))
                {
                    return new ColumnRefAst(sheetName, crossColToken.Text, null)
                    {
                        StartPosition = idToken.StartPosition,
                        Length = (crossColToken.StartPosition + crossColToken.Length) - idToken.StartPosition
                    };
                }

                if (Check(TokenType.Identifier))
                {
                    var targetId = Match(TokenType.Identifier);
                    // Check if it's col(...) on other sheet
                    if (string.Equals(targetId.Text, "col", StringComparison.OrdinalIgnoreCase) && Check(TokenType.OpenParen))
                    {
                        var colRef = ParseColFunction(sheetName, idToken.StartPosition);
                        return colRef;
                    }

                    // Otherwise it's a column letter or column name: Sheet1!A
                    int? colLetterIdx = TryParseColumnLetter(targetId.Text);
                    return new ColumnRefAst(sheetName, targetId.Text, colLetterIdx)
                    {
                        StartPosition = idToken.StartPosition,
                        Length = (targetId.StartPosition + targetId.Length) - idToken.StartPosition
                    };
                }

                throw new ExpressionParseException($"Expected column reference after sheet qualifier '{sheetName}!' at position {Current.StartPosition}.", idToken.StartPosition, Current.StartPosition - idToken.StartPosition);
            }

            // Function call: Name ( arg1, arg2, ... )
            if (Check(TokenType.OpenParen))
            {
                if (string.Equals(idToken.Text, "col", StringComparison.OrdinalIgnoreCase))
                {
                    return ParseColFunction(null, idToken.StartPosition);
                }

                if (string.Equals(idToken.Text, "if", StringComparison.OrdinalIgnoreCase))
                {
                    return ParseIfFunction(idToken.StartPosition);
                }

                return ParseGeneralFunction(idToken.Text, idToken.StartPosition);
            }

            // Standalone identifier: column letter (A, B, C, AA) or variable (i, n, pi, e)
            int? colIdx = TryParseColumnLetter(idToken.Text);
            if (colIdx.HasValue)
            {
                return new ColumnRefAst(null, idToken.Text, colIdx)
                {
                    StartPosition = idToken.StartPosition,
                    Length = idToken.Length
                };
            }

            return new VariableAst(idToken.Text)
            {
                StartPosition = idToken.StartPosition,
                Length = idToken.Length
            };
        }

        throw new ExpressionParseException($"Unexpected token '{tok.Text}' at position {tok.StartPosition}.", tok.StartPosition, tok.Length);
    }

    private ExprAst ParseColFunction(string? sheetName, int startPos)
    {
        Match(TokenType.OpenParen);
        var arg = ParseTernary();
        var close = Match(TokenType.CloseParen);

        int totalLen = (close.StartPosition + close.Length) - startPos;

        if (arg is StringAst str)
        {
            return new ColumnRefAst(sheetName, str.Value, null) { StartPosition = startPos, Length = totalLen };
        }
        if (arg is NumberAst num)
        {
            return new ColumnRefAst(sheetName, null, (int)num.Value) { StartPosition = startPos, Length = totalLen };
        }
        if (arg is VariableAst varAst)
        {
            return new ColumnRefAst(sheetName, varAst.Name, null) { StartPosition = startPos, Length = totalLen };
        }

        return new FunctionCallAst("col", [arg]) { StartPosition = startPos, Length = totalLen };
    }

    private TernaryAst ParseIfFunction(int startPos)
    {
        Match(TokenType.OpenParen);
        var cond = ParseTernary();
        Match(TokenType.Comma);
        var whenTrue = ParseTernary();
        Match(TokenType.Comma);
        var whenFalse = ParseTernary();
        var close = Match(TokenType.CloseParen);

        return new TernaryAst(cond, whenTrue, whenFalse)
        {
            StartPosition = startPos,
            Length = (close.StartPosition + close.Length) - startPos
        };
    }

    private FunctionCallAst ParseGeneralFunction(string name, int startPos)
    {
        Match(TokenType.OpenParen);
        var args = new List<ExprAst>();

        if (!Check(TokenType.CloseParen))
        {
            while (true)
            {
                args.Add(ParseTernary());
                if (!CheckAndConsume(TokenType.Comma, out _)) break;
            }
        }

        var close = Match(TokenType.CloseParen);
        return new FunctionCallAst(name, args)
        {
            StartPosition = startPos,
            Length = (close.StartPosition + close.Length) - startPos
        };
    }

    public static int? TryParseColumnLetter(string text)
    {
        if (string.IsNullOrEmpty(text) || text.Length > 3) return null;

        // Skip known variables or constants
        if (string.Equals(text, "i", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(text, "n", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(text, "pi", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(text, "e", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        int col = 0;
        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if (c is < 'A' or > 'Z' and < 'a' or > 'z') return null;
            col = (col * 26) + (char.ToUpperInvariant(c) - 'A' + 1);
        }

        return col > 0 ? col : null;
    }
}
