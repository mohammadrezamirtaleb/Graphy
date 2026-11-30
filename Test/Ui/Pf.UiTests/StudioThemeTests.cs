using System;
using System.Globalization;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Pf.App.Views;

namespace Pf.UiTests;

public sealed class StudioThemeTests
{
    [Fact]
    public void PaletteSwitch_UpdatesExistingControlsAndPreservesExactBrandColors()
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                var host = new Border();
                host.Resources.MergedDictionaries.Add(new ResourceDictionary
                { Source = new Uri("/Pf.App;component/Views/StudioStyles.xaml", UriKind.Relative) });
                var button = new Button { Style = (Style)host.FindResource("PrimaryAction") };
                host.Child = button;
                host.SetResourceReference(Border.BackgroundProperty, "StudioBase");
                ReadOnlySpan<bool> modes = [true, false, true];
                foreach (bool dark in modes)
                {
                    StudioTheme.Apply(host.Resources, dark);
                    Assert.Equal(dark ? "#FF495057" : "#FFF8F9FA", ((SolidColorBrush)host.Background).Color.ToString(CultureInfo.InvariantCulture));
                    Assert.Equal("#FFFB8500", ((SolidColorBrush)button.Background).Color.ToString(CultureInfo.InvariantCulture));
                    Assert.Equal("#FF212529", ((SolidColorBrush)button.Foreground).Color.ToString(CultureInfo.InvariantCulture));
                    button.ApplyTemplate();
                    var surface = Assert.IsType<Border>(button.Template.FindName("Chrome", button));
                    Assert.Equal(new Thickness(0), surface.BorderThickness);
                    Assert.True(surface.CornerRadius.TopLeft >= 10);
                }
            }
            catch (Exception error) when (error is not OutOfMemoryException) { failure = error; }
        });
        thread.SetApartmentState(ApartmentState.STA); thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(20)));
        if (failure != null) throw new AggregateException(failure);
    }
}
