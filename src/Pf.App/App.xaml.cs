using System.Windows;

namespace Pf.App;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        CrashReporter.Initialize();
        EventManager.RegisterClassHandler(typeof(Window), FrameworkElement.LoadedEvent,
            new RoutedEventHandler((sender, _) => Views.StudioTheme.Apply(((Window)sender).Resources, Views.StudioTheme.IsDark)));
    }
}
