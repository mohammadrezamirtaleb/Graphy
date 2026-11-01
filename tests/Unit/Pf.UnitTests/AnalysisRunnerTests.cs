using Pf.Analysis;

namespace Pf.UnitTests;

public sealed class AnalysisRunnerTests
{
    public static IEnumerable<object[]> Operations() => Enum.GetValues<AnalysisOperation>().Select(operation => new object[] { operation });

    [Theory]
    [MemberData(nameof(Operations))]
    public void SupportedOperation_ProducesStructuredReportWithoutMutatingInputs(AnalysisOperation operation)
    {
        double[] x = [1, 2, 3, 4, 5, 6, 7, 8], y = [1, 3, 2, 5, 4, 6, 8, 7];
        var before = (double[])y.Clone();
        var report = AnalysisRunner.Run(operation, x, y, 3);
        Assert.NotEmpty(report.Metrics);
        Assert.NotEmpty(report.Notes);
        Assert.Equal(report.X.Length, report.Output.Length);
        Assert.Equal(before, y);
    }

    [Fact]
    public void CanceledAnalysis_CannotProduceAnApplicableReport()
    {
        Assert.Throws<OperationCanceledException>(() => AnalysisRunner.Run(AnalysisOperation.Summary, [1, 2], [3, 4], cancellationToken: new CancellationToken(true)));
    }
}
