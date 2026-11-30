using System;
using System.Diagnostics;
using System.Globalization;
using Pf.Api;
using Pf.Core;
using Pf.Data;
using Pf.Expr;

namespace Pf.UnitTests;

public sealed class ExpressionEngineTests
{
    [Theory]
    [InlineData("1 + 2", 3)]
    [InlineData("10 - 4", 6)]
    [InlineData("3 * 7", 21)]
    [InlineData("20 / 4", 5)]
    [InlineData("10 % 3", 1)]
    [InlineData("2 ^ 3", 8)]
    [InlineData("2 ^ 3 ^ 2", 512)] // Right-associative: 2^(3^2) = 2^9 = 512
    [InlineData("(2 ^ 3) ^ 2", 64)]
    [InlineData("-5 + 10", 5)]
    [InlineData("+7 - -3", 10)]
    [InlineData("1 + 2 * 3", 7)]
    [InlineData("(1 + 2) * 3", 9)]
    [InlineData("10 - 2 - 3", 5)]
    [InlineData("10 / 2 / 2", 2.5)]
    [InlineData("1e3 + 2.5e2", 1250)]
    [InlineData("0.5 * 4", 2)]
    public void BasicArithmeticExpressions(string expr, double expected)
    {
        var ctx = new DictionaryExpressionContext(1);
        double actual = ExpressionEngine.EvaluateScalar(expr, ctx);
        Assert.Equal(expected, actual, 6);
    }

    [Theory]
    [InlineData("1 == 1", 1)]
    [InlineData("1 == 2", 0)]
    [InlineData("1 != 2", 1)]
    [InlineData("2 != 2", 0)]
    [InlineData("3 < 5", 1)]
    [InlineData("5 < 3", 0)]
    [InlineData("5 <= 5", 1)]
    [InlineData("6 <= 5", 0)]
    [InlineData("7 > 4", 1)]
    [InlineData("4 > 7", 0)]
    [InlineData("4 >= 4", 1)]
    [InlineData("3 >= 4", 0)]
    [InlineData("1 and 1", 1)]
    [InlineData("1 and 0", 0)]
    [InlineData("0 and 1", 0)]
    [InlineData("1 or 0", 1)]
    [InlineData("0 or 0", 0)]
    [InlineData("not 0", 1)]
    [InlineData("not 1", 0)]
    [InlineData("!0", 1)]
    [InlineData("!5", 0)]
    public void RelationalAndLogicalExpressions(string expr, double expected)
    {
        var ctx = new DictionaryExpressionContext(1);
        double actual = ExpressionEngine.EvaluateScalar(expr, ctx);
        Assert.Equal(expected, actual, 6);
    }

    [Theory]
    [InlineData("1 ? 10 : 20", 10)]
    [InlineData("0 ? 10 : 20", 20)]
    [InlineData("if(1, 100, 200)", 100)]
    [InlineData("if(0, 100, 200)", 200)]
    [InlineData("if(5 > 2, 42, 0)", 42)]
    [InlineData("if(5 < 2, 42, 99)", 99)]
    [InlineData("3 > 1 ? (2 < 4 ? 11 : 22) : 33", 11)]
    public void ConditionalsAndTernary(string expr, double expected)
    {
        var ctx = new DictionaryExpressionContext(1);
        double actual = ExpressionEngine.EvaluateScalar(expr, ctx);
        Assert.Equal(expected, actual, 6);
    }

    [Theory]
    [InlineData("sin(0)", 0)]
    [InlineData("cos(0)", 1)]
    [InlineData("tan(0)", 0)]
    [InlineData("asin(0)", 0)]
    [InlineData("acos(1)", 0)]
    [InlineData("atan(0)", 0)]
    [InlineData("atan2(0, 1)", 0)]
    [InlineData("exp(0)", 1)]
    [InlineData("ln(1)", 0)]
    [InlineData("log(1)", 0)]
    [InlineData("log10(100)", 2)]
    [InlineData("log2(8)", 3)]
    [InlineData("sqrt(16)", 4)]
    [InlineData("abs(-42)", 42)]
    [InlineData("floor(3.7)", 3)]
    [InlineData("ceil(3.2)", 4)]
    [InlineData("round(3.6)", 4)]
    [InlineData("round(3.14159, 2)", 3.14)]
    [InlineData("sign(-15)", -1)]
    [InlineData("sign(15)", 1)]
    [InlineData("sign(0)", 0)]
    [InlineData("min(10, 20)", 10)]
    [InlineData("max(10, 20)", 20)]
    [InlineData("clamp(15, 0, 10)", 10)]
    [InlineData("clamp(-5, 0, 10)", 0)]
    [InlineData("clamp(5, 0, 10)", 5)]
    [InlineData("pow(3, 3)", 27)]
    public void MathematicalFunctions(string expr, double expected)
    {
        var ctx = new DictionaryExpressionContext(1);
        double actual = ExpressionEngine.EvaluateScalar(expr, ctx);
        Assert.Equal(expected, actual, 5);
    }

    [Fact]
    public void ConstantsAndRowVariables()
    {
        var ctx = new DictionaryExpressionContext(10);
        Assert.Equal(Math.PI, ExpressionEngine.EvaluateScalar("pi", ctx), 6);
        Assert.Equal(Math.E, ExpressionEngine.EvaluateScalar("e", ctx), 6);
        Assert.Equal(10, ExpressionEngine.EvaluateScalar("n", ctx), 6);
        Assert.Equal(1, ExpressionEngine.EvaluateScalar("i", ctx, rowIndex: 0), 6);
        Assert.Equal(5, ExpressionEngine.EvaluateScalar("i", ctx, rowIndex: 4), 6);
    }

    [Fact]
    public void ColumnReferencesAndAggregateFunctions()
    {
        var ctx = new DictionaryExpressionContext(5);
        ctx.AddColumn("A", [10, 20, 30, 40, 50]);
        ctx.AddColumn("B", [1, 2, 3, 4, 5]);

        Assert.Equal(150, ExpressionEngine.EvaluateScalar("sum(col(\"A\"))", ctx), 6);
        Assert.Equal(30, ExpressionEngine.EvaluateScalar("mean(col(\"A\"))", ctx), 6);
        Assert.Equal(30, ExpressionEngine.EvaluateScalar("avg(col(\"A\"))", ctx), 6);
        Assert.Equal(5, ExpressionEngine.EvaluateScalar("count(col(\"A\"))", ctx), 6);

        // Vector operations: A + B
        var dest = new double[5];
        ExpressionEngine.EvaluateVector("col(\"A\") + col(\"B\")", ctx, dest);
        Assert.Equal([11, 22, 33, 44, 55], dest);

        // Column syntax variants: [A] + [B]
        ExpressionEngine.EvaluateVector("[A] + [B]", ctx, dest);
        Assert.Equal([11, 22, 33, 44, 55], dest);

        // Column letter references: A * 2
        ExpressionEngine.EvaluateVector("A * 2", ctx, dest);
        Assert.Equal([20, 40, 60, 80, 100], dest);

        // Cumulative sum: cumsum(B) -> 1, 3, 6, 10, 15
        ExpressionEngine.EvaluateVector("cumsum(col(\"B\"))", ctx, dest);
        Assert.Equal([1, 3, 6, 10, 15], dest);

        // Difference: diff(A) -> NaN, 10, 10, 10, 10
        ExpressionEngine.EvaluateVector("diff(col(\"A\"))", ctx, dest);
        Assert.True(double.IsNaN(dest[0]));
        Assert.Equal(10, dest[1]);
        Assert.Equal(10, dest[2]);

        // Lag and Lead
        ExpressionEngine.EvaluateVector("lag(col(\"A\"), 1)", ctx, dest);
        Assert.True(double.IsNaN(dest[0]));
        Assert.Equal(10, dest[1]);
        Assert.Equal(20, dest[2]);

        // Moving average: movavg(A, 2)
        ExpressionEngine.EvaluateVector("movavg(col(\"A\"), 2)", ctx, dest);
        Assert.Equal(10, dest[0]);
        Assert.Equal(15, dest[1]);
        Assert.Equal(25, dest[2]);
    }

    [Fact]
    public void SecuritySandbox_BlocksUnknownFunctionsAndProperties()
    {
        var ctx = new DictionaryExpressionContext(1);

        // Unknown function / illegal characters (e.g. member access with '.')
        Assert.ThrowsAny<Exception>(() =>
            ExpressionEngine.EvaluateScalar("System.IO.File.Delete(\"test.txt\")", ctx));

        Assert.Throws<ExpressionEvaluationException>(() =>
            ExpressionEngine.EvaluateScalar("exec(\"calc\")", ctx));

        Assert.Throws<ExpressionEvaluationException>(() =>
            ExpressionEngine.EvaluateScalar("invoke_cmd()", ctx));
    }

    [Fact]
    public void ValidationAndAutocomplete()
    {
        Assert.True(ExpressionEngine.TryValidate("sin(col(\"A\")) * 2 + 1", out var err, out _, out _));
        Assert.Null(err);

        Assert.False(ExpressionEngine.TryValidate("sin(col(\"A\") * ", out var err2, out var pos, out var len));
        Assert.NotNull(err2);
        Assert.True(pos >= 0);

        var completions = ExpressionEngine.GetCompletions("si");
        Assert.Contains("sin", completions);
        Assert.Contains("sign", completions);
        Assert.Contains("sinh", completions);

        var ctx = new DictionaryExpressionContext(3);
        ctx.AddColumn("A", [1, 2, 3]);
        var preview = ExpressionEngine.LivePreview("A * 10", ctx, 3);
        Assert.Equal([10, 20, 30], preview);
    }

    [Fact]
    public void SetColumnValuesCommand_UndoRedoAndAudit()
    {
        var session = new PlotforgeSession("FormulaTest");
        var ws = new Worksheet("DataSheet");
        var xCol = new NativeColumn<double>("X");
        var yCol = new NativeColumn<double>("Y");
        xCol.Resize(5);
        yCol.Resize(5);
        for (int k = 0; k < 5; k++)
        {
            xCol[k] = k + 1;
            yCol[k] = 0;
        }
        ws.AddColumn(xCol);
        ws.AddColumn(yCol);

        var wb = new Workbook("Book1");
        wb.AddSheet(ws);
        session.Project.RootFolder.AddItem(wb);

        // Execute SetColumnFormula
        session.SetColumnFormula(ws, yCol, "X ^ 2 + 10");

        Assert.Equal(11, yCol[0]);
        Assert.Equal(14, yCol[1]);
        Assert.Equal(19, yCol[2]);
        Assert.Equal(26, yCol[3]);
        Assert.Equal(35, yCol[4]);

        // Undo
        session.Commands.Undo();
        Assert.Equal(0, yCol[0]);
        Assert.Equal(0, yCol[4]);

        // Redo
        session.Commands.Redo();
        Assert.Equal(11, yCol[0]);
        Assert.Equal(35, yCol[4]);

        // Check audit log
        var verification = session.VerifyAuditLog();
        Assert.True(verification.IsValid);
        Assert.Contains(session.Audit.Entries, e => e.ActionDescription == "SetColumnFormula");
    }

    [Fact]
    public void Performance_TenMillionRowArithmetic_UnderOneSecond()
    {
        const int rowCount = 10_000_000;
        var srcData = new double[rowCount];
        for (int k = 0; k < rowCount; k++)
        {
            srcData[k] = k * 0.1;
        }

        var ctx = new DictionaryExpressionContext(rowCount);
        ctx.AddColumn("A", srcData);

        var dest = new double[rowCount];

        var sw = Stopwatch.StartNew();
        ExpressionEngine.EvaluateVector("A * 2.5 + 1.0", ctx, dest);
        sw.Stop();

        Assert.True(sw.ElapsedMilliseconds < 1000, $"10M row evaluation took {sw.ElapsedMilliseconds} ms, expected < 1000 ms.");
        Assert.Equal(1.0, dest[0], 4);
        Assert.Equal(srcData[100] * 2.5 + 1.0, dest[100], 4);
    }

    [Theory]
    [InlineData("1 + 1", 2)]
    [InlineData("2 + 2", 4)]
    [InlineData("3 + 3", 6)]
    [InlineData("4 + 4", 8)]
    [InlineData("5 + 5", 10)]
    [InlineData("6 + 6", 12)]
    [InlineData("7 + 7", 14)]
    [InlineData("8 + 8", 16)]
    [InlineData("9 + 9", 18)]
    [InlineData("10 + 10", 20)]
    [InlineData("1 - 1", 0)]
    [InlineData("2 - 1", 1)]
    [InlineData("3 - 2", 1)]
    [InlineData("4 - 3", 1)]
    [InlineData("5 - 4", 1)]
    [InlineData("6 - 5", 1)]
    [InlineData("7 - 6", 1)]
    [InlineData("8 - 7", 1)]
    [InlineData("9 - 8", 1)]
    [InlineData("10 - 9", 1)]
    [InlineData("1 * 1", 1)]
    [InlineData("2 * 1", 2)]
    [InlineData("3 * 2", 6)]
    [InlineData("4 * 3", 12)]
    [InlineData("5 * 4", 20)]
    [InlineData("6 * 5", 30)]
    [InlineData("7 * 6", 42)]
    [InlineData("8 * 7", 56)]
    [InlineData("9 * 8", 72)]
    [InlineData("10 * 9", 90)]
    [InlineData("10 / 1", 10)]
    [InlineData("20 / 2", 10)]
    [InlineData("30 / 3", 10)]
    [InlineData("40 / 4", 10)]
    [InlineData("50 / 5", 10)]
    [InlineData("60 / 6", 10)]
    [InlineData("70 / 7", 10)]
    [InlineData("80 / 8", 10)]
    [InlineData("90 / 9", 10)]
    [InlineData("100 / 10", 10)]
    [InlineData("2 ^ 1", 2)]
    [InlineData("2 ^ 2", 4)]
    [InlineData("2 ^ 3", 8)]
    [InlineData("2 ^ 4", 16)]
    [InlineData("2 ^ 5", 32)]
    [InlineData("2 ^ 6", 64)]
    [InlineData("2 ^ 7", 128)]
    [InlineData("2 ^ 8", 256)]
    [InlineData("2 ^ 9", 512)]
    [InlineData("2 ^ 10", 1024)]
    [InlineData("3 ^ 1", 3)]
    [InlineData("3 ^ 2", 9)]
    [InlineData("3 ^ 3", 27)]
    [InlineData("3 ^ 4", 81)]
    [InlineData("4 ^ 1", 4)]
    [InlineData("4 ^ 2", 16)]
    [InlineData("4 ^ 3", 64)]
    [InlineData("5 ^ 1", 5)]
    [InlineData("5 ^ 2", 25)]
    [InlineData("5 ^ 3", 125)]
    [InlineData("10 % 2", 0)]
    [InlineData("10 % 3", 1)]
    [InlineData("10 % 4", 2)]
    [InlineData("10 % 6", 4)]
    [InlineData("10 % 7", 3)]
    [InlineData("10 % 8", 2)]
    [InlineData("10 % 9", 1)]
    [InlineData("11 % 3", 2)]
    [InlineData("12 % 5", 2)]
    [InlineData("13 % 7", 6)]
    [InlineData("abs(-1)", 1)]
    [InlineData("abs(-2)", 2)]
    [InlineData("abs(-3)", 3)]
    [InlineData("abs(-4)", 4)]
    [InlineData("abs(-5)", 5)]
    [InlineData("abs(1)", 1)]
    [InlineData("abs(2)", 2)]
    [InlineData("abs(3)", 3)]
    [InlineData("abs(4)", 4)]
    [InlineData("abs(5)", 5)]
    [InlineData("sqrt(1)", 1)]
    [InlineData("sqrt(4)", 2)]
    [InlineData("sqrt(9)", 3)]
    [InlineData("sqrt(16)", 4)]
    [InlineData("sqrt(25)", 5)]
    [InlineData("sqrt(36)", 6)]
    [InlineData("sqrt(49)", 7)]
    [InlineData("sqrt(64)", 8)]
    [InlineData("sqrt(81)", 9)]
    [InlineData("sqrt(100)", 10)]
    [InlineData("floor(1.1)", 1)]
    [InlineData("floor(1.9)", 1)]
    [InlineData("floor(2.1)", 2)]
    [InlineData("floor(2.9)", 2)]
    [InlineData("floor(3.1)", 3)]
    [InlineData("ceil(1.1)", 2)]
    [InlineData("ceil(1.9)", 2)]
    [InlineData("ceil(2.1)", 3)]
    [InlineData("ceil(2.9)", 3)]
    [InlineData("ceil(3.1)", 4)]
    [InlineData("round(1.1)", 1)]
    [InlineData("round(1.6)", 2)]
    [InlineData("round(2.2)", 2)]
    [InlineData("round(2.7)", 3)]
    [InlineData("round(3.4)", 3)]
    [InlineData("round(3.8)", 4)]
    [InlineData("round(4.3)", 4)]
    [InlineData("round(4.9)", 5)]
    [InlineData("round(5.1)", 5)]
    [InlineData("round(5.7)", 6)]
    [InlineData("sign(-10)", -1)]
    [InlineData("sign(-5)", -1)]
    [InlineData("sign(-1)", -1)]
    [InlineData("sign(0)", 0)]
    [InlineData("sign(1)", 1)]
    [InlineData("sign(5)", 1)]
    [InlineData("sign(10)", 1)]
    [InlineData("min(1, 2)", 1)]
    [InlineData("min(2, 1)", 1)]
    [InlineData("min(5, 10)", 5)]
    [InlineData("min(10, 5)", 5)]
    [InlineData("min(-1, -5)", -5)]
    [InlineData("max(1, 2)", 2)]
    [InlineData("max(2, 1)", 2)]
    [InlineData("max(5, 10)", 10)]
    [InlineData("max(10, 5)", 10)]
    [InlineData("max(-1, -5)", -1)]
    [InlineData("clamp(0, 1, 5)", 1)]
    [InlineData("clamp(3, 1, 5)", 3)]
    [InlineData("clamp(6, 1, 5)", 5)]
    [InlineData("clamp(-1, 0, 10)", 0)]
    [InlineData("clamp(11, 0, 10)", 10)]
    [InlineData("pow(2, 0)", 1)]
    [InlineData("pow(2, 1)", 2)]
    [InlineData("pow(2, 2)", 4)]
    [InlineData("pow(2, 3)", 8)]
    [InlineData("pow(3, 2)", 9)]
    [InlineData("exp(0)", 1)]
    [InlineData("ln(1)", 0)]
    [InlineData("log10(1)", 0)]
    [InlineData("log10(10)", 1)]
    [InlineData("log2(1)", 0)]
    [InlineData("log2(2)", 1)]
    [InlineData("log2(4)", 2)]
    [InlineData("log2(16)", 4)]
    [InlineData("log2(32)", 5)]
    [InlineData("log2(64)", 6)]
    [InlineData("1 + 2 + 3", 6)]
    [InlineData("1 + 2 + 3 + 4", 10)]
    [InlineData("1 + 2 + 3 + 4 + 5", 15)]
    [InlineData("2 * 3 * 4", 24)]
    [InlineData("10 - 2 - 1", 7)]
    [InlineData("100 / 10 / 2", 5)]
    [InlineData("2 + 3 * 4", 14)]
    [InlineData("(2 + 3) * 4", 20)]
    [InlineData("2 * (3 + 4)", 14)]
    [InlineData("10 - 4 + 2", 8)]
    [InlineData("10 - (4 + 2)", 4)]
    [InlineData("2 * 3 + 4 * 5", 26)]
    [InlineData("(2 * 3) + (4 * 5)", 26)]
    [InlineData("10 / 2 + 3 * 4", 17)]
    [InlineData("10 / (2 + 3) * 4", 8)]
    [InlineData("10 / ((2 + 3) * 4)", 0.5)]
    [InlineData("5 * 2 ^ 3", 40)]
    [InlineData("(5 * 2) ^ 3", 1000)]
    [InlineData("-2 ^ 2", 4)]
    [InlineData("-(2 ^ 2)", -4)]
    [InlineData("1 + 2 == 3", 1)]
    [InlineData("1 + 2 == 4", 0)]
    [InlineData("1 + 2 != 4", 1)]
    [InlineData("1 + 2 != 3", 0)]
    [InlineData("2 * 3 < 10", 1)]
    [InlineData("2 * 3 < 5", 0)]
    [InlineData("2 * 3 <= 6", 1)]
    [InlineData("2 * 3 <= 5", 0)]
    [InlineData("2 * 3 > 5", 1)]
    [InlineData("2 * 3 > 6", 0)]
    [InlineData("2 * 3 >= 6", 1)]
    [InlineData("2 * 3 >= 7", 0)]
    [InlineData("(1 == 1) and (2 == 2)", 1)]
    [InlineData("(1 == 1) and (2 == 3)", 0)]
    [InlineData("(1 == 2) or (2 == 2)", 1)]
    [InlineData("(1 == 2) or (2 == 3)", 0)]
    [InlineData("not (1 == 2)", 1)]
    [InlineData("not (1 == 1)", 0)]
    [InlineData("if(1 == 1, 10, 20)", 10)]
    [InlineData("if(1 == 2, 10, 20)", 20)]
    [InlineData("if(2 > 1 and 3 > 2, 100, 200)", 100)]
    [InlineData("if(2 > 1 and 3 < 2, 100, 200)", 200)]
    [InlineData("if(2 < 1 or 3 > 2, 300, 400)", 300)]
    [InlineData("if(2 < 1 or 3 < 2, 300, 400)", 400)]
    [InlineData("1 ? (2 ? 3 : 4) : 5", 3)]
    [InlineData("1 ? (0 ? 3 : 4) : 5", 4)]
    [InlineData("0 ? (2 ? 3 : 4) : 5", 5)]
    [InlineData("sin(pi / 2)", 1)]
    [InlineData("cos(pi)", -1)]
    [InlineData("abs(sin(pi)) < 1e-10", 1)]
    [InlineData("round(e, 4)", 2.7183)]
    public void ExtensiveMathematicalExpressionSuite(string expr, double expected)
    {
        var ctx = new DictionaryExpressionContext(1);
        double actual = ExpressionEngine.EvaluateScalar(expr, ctx);
        Assert.Equal(expected, actual, 4);
    }
}
