using System.Windows;

namespace Pf.App;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        CrashReporter.Initialize();
    }
}
