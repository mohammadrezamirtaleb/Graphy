using Pf.Expr;

namespace Pf.UnitTests;

public sealed class ExpressionParserRegressionTests
{
    [Fact]
    public void IncompleteSheetReference_ReportsSourceSpan()
    {
        var parser = new Parser(new Tokenizer("Sheet1!").Tokenize());
        var error = Assert.Throws<ExpressionParseException>(() => parser.Parse());
        Assert.Equal(0, error.Position);
        Assert.Equal(7, error.Length);
    }

    [Fact]
    public void TextLiteral_PreservesQuotedValue()
    {
        var parser = new Parser(new Tokenizer("\"Voltage\"").Tokenize());
        var value = Assert.IsType<StringAst>(parser.Parse());
        Assert.Equal("Voltage", value.Value);
    }
}
