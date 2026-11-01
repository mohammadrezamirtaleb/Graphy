using System.Globalization;
using System.Runtime.CompilerServices;

namespace Pf.UnitTests;

internal static class CultureTestBootstrap
{
    [ModuleInitializer]
    internal static void Initialize()
    {
        string? name = Environment.GetEnvironmentVariable("PLOTFORGE_TEST_CULTURE");
        if (string.IsNullOrEmpty(name)) return;
        var culture = CultureInfo.GetCultureInfo(name);
        CultureInfo.DefaultThreadCurrentCulture = culture;
        CultureInfo.DefaultThreadCurrentUICulture = culture;
    }
}
