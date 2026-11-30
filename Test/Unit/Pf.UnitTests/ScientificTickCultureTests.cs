using System.Globalization;
using Pf.Plot;

namespace Pf.UnitTests;

public sealed class ScientificTickCultureTests
{
    [Theory]
    [InlineData("fa-IR")]
    [InlineData("ar-SA")]
    [InlineData("tr-TR")]
    [InlineData("de-DE")]
    public void ScientificAndEngineeringExponents_AlwaysUseInvariantSigns(string name)
    {
        var before = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(name);
            Assert.Equal("4.56 \\times 10^{-5}", new TickFormatter { Style = TickFormatStyle.Scientific }.Format(4.56e-5));
            Assert.Equal("45.60e-6", new TickFormatter { Style = TickFormatStyle.Engineering }.Format(4.56e-5));
        }
        finally { CultureInfo.CurrentCulture = before; }
    }
}
