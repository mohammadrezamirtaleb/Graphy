using System.Globalization;

namespace Pf.UnitTests;

public sealed class CultureHarnessTests
{
    [Fact]
    public void RequestedCulture_IsActiveInTheTestWorker()
    {
        string? requested = Environment.GetEnvironmentVariable("PLOTFORGE_TEST_CULTURE");
        if (!string.IsNullOrEmpty(requested)) Assert.Equal(requested, CultureInfo.CurrentCulture.Name);
    }
}
