using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Xml.Linq;
using AvalonDock;
using AvalonDock.Layout;
using AvalonDock.Serializer.Xml;
using Pf.App;

namespace Pf.UiTests;

public sealed class StudioNavigationTests
{
    [Fact]
    public void LegacyLayout_AddsStartOnceAndSampleSelectsItsFigure()
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                var window = new MainWindow();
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

                window.ViewModel.LoadSpectroscopySampleCommand.Execute(null);
                var figure = Assert.Single(dock.Layout.Descendents().OfType<LayoutDocument>(),
                    document => document.ContentId == "Doc_ActiveGraph");
                Assert.True(figure.IsSelected);
                Assert.Equal("Figure canvas", figure.Title);
                Assert.False(start.IsSelected);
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
}
