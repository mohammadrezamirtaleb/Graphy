using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using Pf.App.Views;
using System.Windows.Controls;
using System.Xml.Linq;
using AvalonDock;
using AvalonDock.Controls;
using AvalonDock.Layout;
using AvalonDock.Serializer.Xml;
using Pf.App;

namespace Pf.UiTests;

public sealed class StudioNavigationTests
{
    [Theory]
    [InlineData(800)]
    [InlineData(1500)]
    public void ActivityLog_MessageColumnFillsWidthWithoutDecorativeHeaderBlocks(double width)
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                var window = new MainWindow();
                window.ViewModel.Log.AddInfo(new string('x', 500));
                var log = Assert.IsType<DataGrid>(window.FindName("ActivityLog"));
                Assert.IsAssignableFrom<Panel>(log.Parent).Children.Remove(log);
                var host = new Border { Child = log, Width = width, Height = 160, Resources = window.Resources, DataContext = window.ViewModel };
                host.Measure(new Size(width, 160)); host.Arrange(new Rect(0, 0, width, 160)); host.UpdateLayout();
                System.Windows.Threading.Dispatcher.CurrentDispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.ContextIdle);
                host.UpdateLayout();
                Assert.Equal(3, log.Columns.Count);
                Assert.True(log.Columns[2].Width.IsStar);
                Assert.True(log.Columns[2].ActualWidth > width - 240, string.Create(CultureInfo.InvariantCulture, $"Message width {log.Columns[2].ActualWidth}; table width {log.ActualWidth}"));
                Assert.True(log.Columns.Sum(column => column.ActualWidth) <= width + 1);
                Assert.True(log.IsReadOnly);
                Assert.Equal(ScrollBarVisibility.Disabled, ScrollViewer.GetHorizontalScrollBarVisibility(log));
                Assert.Contains(log.ColumnHeaderStyle.Setters.OfType<Setter>(), setter =>
                    setter.Property == Control.BackgroundProperty && setter.Value is SolidColorBrush brush && brush.Color.A == 0);
            }
            catch (Exception error) when (error is not OutOfMemoryException) { failure = error; }
        });
        thread.SetApartmentState(ApartmentState.STA); thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(20)));
        if (failure != null) throw new AggregateException(failure);
    }

    [Fact]
    public void Shell_UsesGraphyBrandAndRoundedSurfacesWithoutOutlines()
    {
        var shell = XDocument.Load(Path.Combine(AppContext.BaseDirectory, "Shell.xaml"));
        var surfaces = shell.Descendants().Where(element => element.Name.LocalName == "Border").ToArray();
        Assert.NotEmpty(surfaces);
        foreach (var surface in surfaces)
        {
            Assert.Equal("14", (string?)surface.Attribute("CornerRadius"));
            Assert.True(surface.Attribute("BorderThickness") == null ||
                (string?)surface.Attribute("BorderThickness") == "0");
        }
        Assert.Contains(shell.Descendants(), element => (string?)element.Attribute("Text") == "Graphy");
    }

    [Fact]
    public void LegacyLayout_AddsStartOnceAndSampleSelectsItsFigure()
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                var window = new MainWindow();
                Assert.StartsWith("Graphy", window.ViewModel.WindowTitle, StringComparison.Ordinal);
                var dock = Assert.IsType<DockingManager>(window.FindName("DockManager"));
                using var writer = new StringWriter(CultureInfo.InvariantCulture);
                new XmlLayoutSerializer(dock).Serialize(writer);
                var legacy = XDocument.Parse(writer.ToString());
                legacy.Descendants().Where(element => (string?)element.Attribute("ContentId") == "Doc_Start").Remove();
                window.ViewModel.Settings.WindowLayoutXml = legacy.ToString();

                window.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent));

                var start = Assert.Single(dock.Layout.Descendents().OfType<LayoutDocument>(),
                    document => document.ContentId == "Doc_Start");
                Assert.True(start.IsSelected);
                Assert.Equal("Start", start.Title);
                dock.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent));
                dock.Measure(new Size(1440, 900));
                dock.Arrange(new Rect(0, 0, 1440, 900));
                dock.UpdateLayout();
                Assert.Contains(VisualDescendants(dock).OfType<WelcomeView>(), view => view.Visibility == Visibility.Visible);
                Assert.Contains(VisualDescendants(dock).OfType<TextBlock>(), text => text.Text == "Start");
                Assert.Equal(Visibility.Collapsed, Assert.IsType<Grid>(window.FindName("InspectorDetails")).Visibility);
                Assert.Equal(Visibility.Visible, Assert.IsType<StackPanel>(window.FindName("InspectorEmptyState")).Visibility);

                window.ViewModel.LoadSpectroscopySampleCommand.Execute(null);
                var figure = Assert.Single(dock.Layout.Descendents().OfType<LayoutDocument>(),
                    document => document.ContentId == "Doc_ActiveGraph");
                Assert.True(figure.IsSelected);
                Assert.Equal("Figure canvas", figure.Title);
                Assert.False(start.IsSelected);
                dock.UpdateLayout();
                var pane = Assert.Single(VisualDescendants(dock).OfType<LayoutDocumentPaneControl>());
                Assert.Same(figure, pane.SelectedItem);
                Assert.Equal(Visibility.Visible, Assert.IsType<Grid>(window.FindName("InspectorDetails")).Visibility);
                Assert.Equal(Visibility.Collapsed, Assert.IsType<StackPanel>(window.FindName("InspectorEmptyState")).Visibility);
                window.ViewModel.Properties.InspectObject(null);
                dock.UpdateLayout();
                Assert.Equal(Visibility.Collapsed, Assert.IsType<Grid>(window.FindName("InspectorDetails")).Visibility);
                Assert.Equal(Visibility.Visible, Assert.IsType<StackPanel>(window.FindName("InspectorEmptyState")).Visibility);
            }
            catch (Exception error) when (error is not OutOfMemoryException)
            {
                failure = error;
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(20)));
        if (failure != null) throw new AggregateException(failure);
    }
    private static System.Collections.Generic.IEnumerable<DependencyObject> VisualDescendants(DependencyObject parent)
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            yield return child;
            foreach (var descendant in VisualDescendants(child)) yield return descendant;
        }
    }

}
