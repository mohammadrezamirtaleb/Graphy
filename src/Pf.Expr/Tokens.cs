using System;

namespace Pf.Expr;

public enum TokenType
{
    EndOfFile,
    Number,
    TextLiteral,
    Identifier,
    ColumnRef, // e.g. col("Voltage") or [Voltage] or Sheet1!A

    // Operators
    Plus,             // +
    Minus,            // -
    Multiply,         // *
    Divide,           // /
    Modulo,           // %
    Power,            // ^
    Equal,            // ==
    NotEqual,         // !=
    Less,             // <
    LessOrEqual,      // <=
    Greater,          // >
    GreaterOrEqual,   // >=
    And,              // && or and
    Or,               // || or or
    Not,              // ! or not
    Question,         // ?
    Colon,            // :

    // Delimiters
    OpenParen,        // (
    CloseParen,       // )
    OpenBracket,      // [
    CloseBracket,     // ]
    Comma,            // ,
    Exclamation       // !
}

public readonly record struct Token(
    TokenType Type,
    string Text,
    double NumberValue,
    int StartPosition,
    int Length)
{
    public override string ToString() => $"{Type}('{Text}') @ {StartPosition}:{Length}";
}
