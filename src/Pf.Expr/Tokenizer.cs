using System;
using System.Collections.Generic;
using System.Globalization;

namespace Pf.Expr;

public sealed class Tokenizer
{
    private readonly string _text;
    private int _pos;

    public Tokenizer(string text)
    {
        _text = text ?? string.Empty;
        _pos = 0;
    }

    public IReadOnlyList<Token> Tokenize()
    {
        var tokens = new List<Token>();
        while (_pos < _text.Length)
        {
            char ch = _text[_pos];

            if (char.IsWhiteSpace(ch))
            {
                _pos++;
                continue;
            }

            int start = _pos;

            // Numbers
            if (char.IsDigit(ch) || (ch == '.' && _pos + 1 < _text.Length && char.IsDigit(_text[_pos + 1])))
            {
                tokens.Add(ReadNumber());
                continue;
            }

            // String literals
            if (ch is '"' or '\'')
            {
                tokens.Add(ReadString(ch));
                continue;
            }

            // Bracketed column reference: [ColName]
            if (ch == '[')
            {
                tokens.Add(ReadBracketedColumn());
                continue;
            }

            // Identifiers or keyword operators
            if (char.IsLetter(ch) || ch == '_')
            {
                tokens.Add(ReadIdentifierOrKeyword());
                continue;
            }

            // Operators and delimiters
            switch (ch)
            {
                case '+':
                    _pos++;
                    tokens.Add(new Token(TokenType.Plus, "+", 0, start, 1));
                    break;
                case '-':
                    _pos++;
                    tokens.Add(new Token(TokenType.Minus, "-", 0, start, 1));
                    break;
                case '*':
                    _pos++;
                    tokens.Add(new Token(TokenType.Multiply, "*", 0, start, 1));
                    break;
                case '/':
                    _pos++;
                    tokens.Add(new Token(TokenType.Divide, "/", 0, start, 1));
                    break;
                case '%':
                    _pos++;
                    tokens.Add(new Token(TokenType.Modulo, "%", 0, start, 1));
                    break;
                case '^':
                    _pos++;
                    tokens.Add(new Token(TokenType.Power, "^", 0, start, 1));
                    break;
                case '?':
                    _pos++;
                    tokens.Add(new Token(TokenType.Question, "?", 0, start, 1));
                    break;
                case ':':
                    _pos++;
                    tokens.Add(new Token(TokenType.Colon, ":", 0, start, 1));
                    break;
                case '(':
                    _pos++;
                    tokens.Add(new Token(TokenType.OpenParen, "(", 0, start, 1));
                    break;
                case ')':
                    _pos++;
                    tokens.Add(new Token(TokenType.CloseParen, ")", 0, start, 1));
                    break;
                case ',':
                    _pos++;
                    tokens.Add(new Token(TokenType.Comma, ",", 0, start, 1));
                    break;
                case '!':
                    if (_pos + 1 < _text.Length && _text[_pos + 1] == '=')
                    {
                        _pos += 2;
                        tokens.Add(new Token(TokenType.NotEqual, "!=", 0, start, 2));
                    }
                    else
                    {
                        _pos++;
                        tokens.Add(new Token(TokenType.Exclamation, "!", 0, start, 1));
                    }
                    break;
                case '=':
                    if (_pos + 1 < _text.Length && _text[_pos + 1] == '=')
                    {
                        _pos += 2;
                        tokens.Add(new Token(TokenType.Equal, "==", 0, start, 2));
                    }
                    else
                    {
                        _pos++;
                        tokens.Add(new Token(TokenType.Equal, "==", 0, start, 1)); // Accept '=' as '==' in scientific expressions
                    }
                    break;
                case '<':
                    if (_pos + 1 < _text.Length && _text[_pos + 1] == '=')
                    {
                        _pos += 2;
                        tokens.Add(new Token(TokenType.LessOrEqual, "<=", 0, start, 2));
                    }
                    else
                    {
                        _pos++;
                        tokens.Add(new Token(TokenType.Less, "<", 0, start, 1));
                    }
                    break;
                case '>':
                    if (_pos + 1 < _text.Length && _text[_pos + 1] == '=')
                    {
                        _pos += 2;
                        tokens.Add(new Token(TokenType.GreaterOrEqual, ">=", 0, start, 2));
                    }
                    else
                    {
                        _pos++;
                        tokens.Add(new Token(TokenType.Greater, ">", 0, start, 1));
                    }
                    break;
                case '&':
                    if (_pos + 1 < _text.Length && _text[_pos + 1] == '&')
                    {
                        _pos += 2;
                        tokens.Add(new Token(TokenType.And, "&&", 0, start, 2));
                    }
                    else
                    {
                        _pos++;
                        tokens.Add(new Token(TokenType.And, "&", 0, start, 1));
                    }
                    break;
                case '|':
                    if (_pos + 1 < _text.Length && _text[_pos + 1] == '|')
                    {
                        _pos += 2;
                        tokens.Add(new Token(TokenType.Or, "||", 0, start, 2));
                    }
                    else
                    {
                        _pos++;
                        tokens.Add(new Token(TokenType.Or, "|", 0, start, 1));
                    }
                    break;

                default:
                    throw new ExpressionParseException($"Unexpected character '{ch}' at position {start}.", start, 1);
            }
        }

        tokens.Add(new Token(TokenType.EndOfFile, string.Empty, 0, _pos, 0));
        return tokens;
    }

    private Token ReadNumber()
    {
        int start = _pos;
        bool hasDot = false;
        bool hasExp = false;

        while (_pos < _text.Length)
        {
            char c = _text[_pos];
            if (char.IsDigit(c))
            {
                _pos++;
            }
            else if (c == '.' && !hasDot && !hasExp)
            {
                hasDot = true;
                _pos++;
            }
            else if ((c is 'e' or 'E') && !hasExp && _pos > start)
            {
                hasExp = true;
                _pos++;
                if (_pos < _text.Length && _text[_pos] is '+' or '-')
                {
                    _pos++;
                }
            }
            else
            {
                break;
            }
        }

        string raw = _text[start.._pos];
        if (!double.TryParse(raw, CultureInfo.InvariantCulture, out double val))
        {
            throw new ExpressionParseException($"Invalid number format '{raw}' at position {start}.", start, _pos - start);
        }

        return new Token(TokenType.Number, raw, val, start, _pos - start);
    }

    private Token ReadString(char quote)
    {
        int start = _pos++;
        var value = new System.Text.StringBuilder();
        while (_pos < _text.Length)
        {
            char character = _text[_pos++];
            if (character == quote) return new Token(TokenType.TextLiteral, value.ToString(), 0, start, _pos - start);
            if (character != '\\') { value.Append(character); continue; }
            if (_pos >= _text.Length) break;
            char escaped = _text[_pos++];
            if (escaped == 'u')
            {
                if (_pos + 4 > _text.Length || !ushort.TryParse(_text.AsSpan(_pos, 4), NumberStyles.AllowHexSpecifier,
                    CultureInfo.InvariantCulture, out ushort unicode))
                    throw new ExpressionParseException("Invalid Unicode escape.", start, _pos - start);
                value.Append((char)unicode); _pos += 4;
            }
            else value.Append(escaped switch
            {
                'n' => '\n', 'r' => '\r', 't' => '\t', 'b' => '\b', 'f' => '\f',
                '\\' => '\\', '\'' => '\'', '"' => '"', '/' => '/',
                _ => throw new ExpressionParseException("Unsupported string escape.", _pos - 2, 2)
            });
        }
        throw new ExpressionParseException("Unterminated string literal.", start, _pos - start);
    }

    private Token ReadBracketedColumn()
    {
        int start = _pos;
        _pos++; // Skip '['
        int contentStart = _pos;

        while (_pos < _text.Length && _text[_pos] != ']')
        {
            _pos++;
        }

        if (_pos >= _text.Length)
        {
            throw new ExpressionParseException($"Unterminated bracketed column reference starting at position {start}.", start, _pos - start);
        }

        string colName = _text[contentStart.._pos];
        _pos++; // Skip ']'
        return new Token(TokenType.ColumnRef, colName, 0, start, _pos - start);
    }

    private Token ReadIdentifierOrKeyword()
    {
        int start = _pos;
        while (_pos < _text.Length && (char.IsLetterOrDigit(_text[_pos]) || _text[_pos] == '_'))
        {
            _pos++;
        }

        string text = _text[start.._pos];

        if (string.Equals(text, "and", StringComparison.OrdinalIgnoreCase))
            return new Token(TokenType.And, text, 0, start, text.Length);
        if (string.Equals(text, "or", StringComparison.OrdinalIgnoreCase))
            return new Token(TokenType.Or, text, 0, start, text.Length);
        if (string.Equals(text, "not", StringComparison.OrdinalIgnoreCase))
            return new Token(TokenType.Not, text, 0, start, text.Length);

        return new Token(TokenType.Identifier, text, 0, start, text.Length);
    }
}
