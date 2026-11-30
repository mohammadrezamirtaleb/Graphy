using Pf.Analysis;

namespace Pf.UnitTests;

public sealed class ReportFormatterTests
{
    [Fact]
    public void UserStrings_CannotCreateHtmlElementsOrExtraTableColumns()
    {
        var report = new AnalysisReport("<script>title</script>", [new("a|b", 1.25, "<unit>")], ["<img src=x>"]);
        string html = ReportFormatter.ToHtml(report);
        Assert.DoesNotContain("<script>", html, StringComparison.Ordinal);
        Assert.DoesNotContain("<img", html, StringComparison.Ordinal);
        Assert.Contains("&lt;unit&gt;", html, StringComparison.Ordinal);
        Assert.Contains("a&#124;b", ReportFormatter.ToMarkdown(report), StringComparison.Ordinal);
        Assert.Contains("1.25", html, StringComparison.Ordinal);
    }
}
