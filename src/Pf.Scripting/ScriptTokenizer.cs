using System;
using System.Collections.Generic;

namespace Pf.Scripting;

public enum ScriptTokenType
{
    Keyword,
    Identifier,
    StringLiteral,
    NumberLiteral,
    Comment,
    Operator,
    Punctuation,
    Whitespace
}

public record ScriptToken(ScriptTokenType Type, string Text, int StartIndex, int Line, int Column);

/// <summary>
/// Lexer for C# / Plotforge scripts providing syntax highlighting tokens and token stream analysis.
/// </summary>
public static class ScriptTokenizer
{
    private static readonly HashSet<string> Keywords = new(StringComparer.Ordinal)
    {
        "abstract", "as", "base", "bool", "break", "byte", "case", "catch", "char", "checked",
        "class", "const", "continue", "decimal", "default", "delegate", "do", "double", "else",
        "enum", "event", "explicit", "extern", "false", "finally", "fixed", "float", "for",
        "foreach", "goto", "if", "implicit", "in", "int", "interface", "internal", "is", "lock",
        "long", "namespace", "new", "null", "object", "operator", "out", "override", "params",
        "private", "protected", "public", "readonly", "ref", "return", "sbyte", "sealed",
        "short", "sizeof", "stackalloc", "static", "string", "struct", "switch", "this",
        "throw", "true", "try", "typeof", "uint", "ulong", "unchecked", "unsafe", "ushort",
        "using", "virtual", "void", "volatile", "while", "var", "record"
    };

    public static IReadOnlyList<ScriptToken> Tokenize(string source)
    {
        var tokens = new List<ScriptToken>();
        if (string.IsNullOrEmpty(source)) return tokens;

        int index = 0;
        int line = 1;
        int col = 1;
        int len = source.Length;

        while (index < len)
        {
            char c = source[index];

            // Whitespace
            if (char.IsWhiteSpace(c))
            {
                int start = index;
                int startCol = col;
                while (index < len && char.IsWhiteSpace(source[index]))
                {
                    if (source[index] == '\n') { line++; col = 1; }
                    else { col++; }
                    index++;
                }
                tokens.Add(new ScriptToken(ScriptTokenType.Whitespace, source[start..index], start, line, startCol));
                continue;
            }

            // Single line comment
            if (c == '/' && index + 1 < len && source[index + 1] == '/')
            {
                int start = index;
                int startCol = col;
                while (index < len && source[index] != '\n')
                {
                    index++;
                    col++;
                }
                tokens.Add(new ScriptToken(ScriptTokenType.Comment, source[start..index], start, line, startCol));
                continue;
            }

            // Multi line comment
            if (c == '/' && index + 1 < len && source[index + 1] == '*')
            {
                int start = index;
                int startCol = col;
                index += 2;
                col += 2;
                while (index + 1 < len && !(source[index] == '*' && source[index + 1] == '/'))
                {
                    if (source[index] == '\n') { line++; col = 1; }
                    else { col++; }
                    index++;
                }
                if (index + 1 < len) { index += 2; col += 2; }
                tokens.Add(new ScriptToken(ScriptTokenType.Comment, source[start..index], start, line, startCol));
                continue;
            }

            // String literal
            if (c == '"')
            {
                int start = index;
                int startCol = col;
                index++;
                col++;
                while (index < len && source[index] != '"')
                {
                    if (source[index] == '\\' && index + 1 < len)
                    {
                        index += 2;
                        col += 2;
                    }
                    else
                    {
                        if (source[index] == '\n') { line++; col = 1; }
                        else { col++; }
                        index++;
                    }
                }
                if (index < len) { index++; col++; }
                tokens.Add(new ScriptToken(ScriptTokenType.StringLiteral, source[start..index], start, line, startCol));
                continue;
            }

            // Number literal
            if (char.IsDigit(c) || (c == '.' && index + 1 < len && char.IsDigit(source[index + 1])))
            {
                int start = index;
                int startCol = col;
                while (index < len && (char.IsLetterOrDigit(source[index]) || source[index] == '.' || source[index] == '_'))
                {
                    index++;
                    col++;
                }
                tokens.Add(new ScriptToken(ScriptTokenType.NumberLiteral, source[start..index], start, line, startCol));
                continue;
            }

            // Identifiers or Keywords
            if (char.IsLetter(c) || c == '_')
            {
                int start = index;
                int startCol = col;
                while (index < len && (char.IsLetterOrDigit(source[index]) || source[index] == '_'))
                {
                    index++;
                    col++;
                }
                string text = source[start..index];
                var type = Keywords.Contains(text) ? ScriptTokenType.Keyword : ScriptTokenType.Identifier;
                tokens.Add(new ScriptToken(type, text, start, line, startCol));
                continue;
            }

            // Punctuation
            if (c is ';' or ',' or '.' or '(' or ')' or '{' or '}' or '[' or ']')
            {
                tokens.Add(new ScriptToken(ScriptTokenType.Punctuation, c.ToString(), index, line, col));
                index++;
                col++;
                continue;
            }

            // Operators
            tokens.Add(new ScriptToken(ScriptTokenType.Operator, c.ToString(), index, line, col));
            index++;
            col++;
        }

        return tokens;
    }
}
