using Pf.Core;
using Pf.Data;
using Pf.Expr;

namespace Pf.UnitTests;

public sealed class ExpressionSafetyTests
{
    [Theory]
    [InlineData("1e-15 ? 1 : 0", 1)]
    [InlineData("sqrt(-1) ? 1 : 0", 0)]
    [InlineData("not 1e-15", 0)]
    [InlineData("sqrt(-1) or 0", 0)]
    public void ScalarAndVectorTruthSemantics_Agree(string expression, double expected)
    {
        var context = new DictionaryExpressionContext(1);
        Assert.Equal(expected, ExpressionEngine.EvaluateScalar(expression, context));
        double[] output = new double[1]; ExpressionEngine.EvaluateVector(expression, context, output);
        Assert.Equal(expected, output[0]);
    }
    [Fact]
    public void SessionFormula_ResolvesOtherSheetsAndInvariantVariables()
    {
        var session = Pf.Api.PlotforgeSession.Create();
        var first = session.CreateWorksheet("One"); var second = session.CreateWorksheet("Two");
        var target = session.AddNativeColumn(first, "A", new[] { 0.0, 0 });
        session.AddNativeColumn(second, "A", new[] { 2.0, 4 });
        session.Project.Variables["gain"] = "1.25";
        session.SetColumnFormula(first, target, "Two!A * gain");
        Assert.Equal([2.5, 5], target.AsReadOnlySpan().ToArray());
        Assert.NotNull(session.Commands.RepeatLastAction(first));
        Assert.Equal([2.5, 5], target.AsReadOnlySpan().ToArray());
    }
    [Fact]
    public void CompiledPreview_UsesFullSheetRowCount()
    {
        var context = new DictionaryExpressionContext(100);
        Assert.Equal([100.0, 100, 100], ExpressionEngine.LivePreview("n", context, 3));
        double[] output = new double[2];
        ExpressionEngine.EvaluateVector("1 / 0", context, output);
        Assert.All(output, value => Assert.True(double.IsNaN(value)));
    }

    [Fact]
    public void QualifiedColumns_DoNotAliasInCompiledKernel()
    {
        var a = new Worksheet("One"); a.AddColumn(new NativeColumn<double>("A", [1, 2]));
        var b = new Worksheet("Two"); b.AddColumn(new NativeColumn<double>("A", [10, 20]));
        var context = new WorksheetExpressionContext(a, name => name == "One" ? a : name == "Two" ? b : null);
        double[] output = new double[2];
        ExpressionEngine.EvaluateVector("One!A + Two!A", context, output);
        Assert.Equal([11.0, 22], output);
        Assert.Throws<ExpressionEvaluationException>(() => ExpressionEngine.EvaluateScalar("Unknown!A", context));
    }

    [Fact]
    public void Undo_RestoresFormulaAndDataAndRejectsMirrors()
    {
        var sheet = new Worksheet("Data");
        var source = new NativeColumn<double>("A", [1, 2, 3]); sheet.AddColumn(source);
        var column = new FormulaColumn<double>("B", "A + 1"); column.SetEvaluatedData([2, 3, 4]); sheet.AddColumn(column);
        var manager = new CommandManager();
        manager.Execute(new SetColumnValuesCommand(sheet, column, "A * 2"));
        manager.Undo();
        Assert.Equal("A + 1", column.Formula);
        Assert.Equal([2.0, 3, 4], column.AsReadOnlySpan().ToArray());
        manager.Redo();
        Assert.Equal("A * 2", column.Formula);
        var mirror = new MirrorColumn<double>("C", source); sheet.AddColumn(mirror);
        Assert.Throws<ArgumentException>(() => new SetColumnValuesCommand(sheet, mirror, "0"));
    }

    [Fact]
    public void RangesLookupAndShortCircuit_HaveDefinedSemantics()
    {
        var context = new DictionaryExpressionContext(4);
        context.AddColumn("A", [1, 2, 3, 4]); context.AddColumn("B", [10, 20, 30, 40]);
        Assert.Equal(5, ExpressionEngine.EvaluateScalar("sum(range(A, 2, 3))", context));
        Assert.Equal(30, ExpressionEngine.EvaluateScalar("lookup(3, A, B)", context));
        Assert.Equal(0, ExpressionEngine.EvaluateScalar("0 and unknown(1)", context));
        Assert.Equal(1, ExpressionEngine.EvaluateScalar("1 or unknown(1)", context));
        Assert.False(ExpressionEngine.TryValidate(new string('(', 600) + "1" + new string(')', 600), out _, out _, out _));
    }
}
