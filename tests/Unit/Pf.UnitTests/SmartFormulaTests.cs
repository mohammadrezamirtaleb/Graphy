using Pf.Api;
using Pf.Data;
using Pf.Expr;

namespace Pf.UnitTests;

public sealed class SmartFormulaTests
{
    [Theory]
    [InlineData("sample-001", "sample", "control-002", "control", "variable-length-9", "variable")]
    [InlineData("AB_23", "23", "XYZ_987", "987", "control_1234", "1234")]
    [InlineData(" hello ", "hello", " world ", "world", " test ", "test")]
    public void Inference_GeneralizesAndEditableRuleRoundTrips(string first, string a, string second, string b, string query, string expected)
    {
        var rule = SmartTextRule.Infer([new(first, a), new(second, b)]);
        Assert.Equal(expected, SmartTextRule.Parse(rule.ToExpression()).Apply(query));
    }

    [Fact]
    public void LiveTextLink_UpdatesAndUndoDetachesIt()
    {
        var session = PlotforgeSession.Create(); var sheet = session.CreateWorksheet();
        var source = new TextColumn("Source", ["first-1", "second-2"]); sheet.AddColumn(source);
        var target = new TextColumn("Output", ["old", "values"]); sheet.AddColumn(target);
        session.SetSmartFormula(sheet, source, target, "before(\"-\")");
        Assert.Equal("first", target[0]);
        source[0] = "third-3"; Assert.Equal("third", target[0]);
        session.Undo(); Assert.Equal("old", target[0]);
        source[0] = "fourth-4"; Assert.Equal("old", target[0]);
        session.Redo(); Assert.Equal("fourth", target[0]);
        Assert.Throws<InvalidOperationException>(() => session.SetSmartFormula(sheet, target, source, "trim()"));
    }

    [Fact]
    public void UnsupportedCodeAndInconsistentExamples_AreRejected()
    {
        Assert.Throws<ExpressionEvaluationException>(() => SmartTextRule.Parse("launch(\"cmd\")"));
        Assert.Throws<InvalidOperationException>(() => SmartTextRule.Infer([new("a1", "xyz"), new("b2", "uvw")]));
    }

    [Theory]
    [InlineData("—")]
    [InlineData("\"")]
    [InlineData("\\")]
    [InlineData("\t")]
    public void RuleRoundTrip_DecodesEscapedAndUnicodeDelimiters(string delimiter)
    {
        var rule = new SmartTextRule(TextRuleKind.Before, delimiter);
        Assert.Equal("alpha", SmartTextRule.Parse(rule.ToExpression()).Apply("alpha" + delimiter + "beta"));
    }
}
