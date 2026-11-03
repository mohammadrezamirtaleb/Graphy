using System;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace Pf.UiTests;

public sealed class MenuSurfaceTests
{
    [Fact]
    public void MenuTemplates_RemoveNativeFramesAndPlaceSubmenusCorrectly()
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                var menu = new Menu();
                menu.Resources.MergedDictionaries.Add(new ResourceDictionary
                { Source = new Uri("/Pf.App;component/Views/StudioStyles.xaml", UriKind.Relative) });
                var file = new MenuItem { Header = "File" };
                var group = new MenuItem { Header = "New" };
                var leaf = new MenuItem { Header = "Project", InputGestureText = "Ctrl+N" };
                var separator = new Separator();
                group.Items.Add(leaf); file.Items.Add(group); file.Items.Add(separator); menu.Items.Add(file);
                menu.Measure(new Size(400, 60)); menu.Arrange(new Rect(0, 0, 400, 60)); menu.UpdateLayout();
                file.ApplyTemplate(); group.ApplyTemplate(); leaf.ApplyTemplate(); separator.ApplyTemplate();
                foreach (var item in new[] { file, group, leaf })
                {
                    var row = Assert.IsType<Border>(item.Template.FindName("MenuSurface", item));
                    var popup = Assert.IsType<Border>(item.Template.FindName("MenuPopupSurface", item));
                    Assert.Equal(new Thickness(0), row.BorderThickness);
                    Assert.Equal(new Thickness(0), popup.BorderThickness);
                    Assert.True(row.CornerRadius.TopLeft >= 8);
                    Assert.True(popup.CornerRadius.TopLeft >= 10);
                }
                Assert.Equal(PlacementMode.Bottom, Assert.IsType<Popup>(file.Template.FindName("PART_Popup", file)).Placement);
                Assert.Equal(PlacementMode.Right, Assert.IsType<Popup>(group.Template.FindName("PART_Popup", group)).Placement);
                Assert.Equal("Ctrl+N", Assert.IsType<TextBlock>(leaf.Template.FindName("Gesture", leaf)).Text);
                separator.Style = Assert.IsType<Style>(menu.FindResource(MenuItem.SeparatorStyleKey));
                separator.ApplyTemplate();
                var spacer = Assert.IsType<Border>(VisualTreeHelper.GetChild(separator, 0));
                Assert.Equal(0, Assert.IsType<SolidColorBrush>(spacer.Background).Color.A);
            }
            catch (Exception error) when (error is not OutOfMemoryException) { failure = error; }
        });
        thread.SetApartmentState(ApartmentState.STA); thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(20)));
        if (failure != null) throw new AggregateException(failure);
    }
}
