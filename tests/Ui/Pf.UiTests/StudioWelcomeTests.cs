using System;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Pf.App.ViewModels;
using Pf.App.Views;

namespace Pf.UiTests;

public sealed class StudioWelcomeTests
{
    [Theory]
    [InlineData(460)]
    [InlineData(720)]
    public void Welcome_ProvidesWorkingEntryPointsWithoutHorizontalOverflow(double width)
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                int executed = 0;
                var context = new WelcomeCommands(new RelayCommand(() => executed++));
                var welcome = new WelcomeView { DataContext = context };
                welcome.Resources.MergedDictionaries.Add(new ResourceDictionary
                {
                    Source = new Uri("/Pf.App;component/Views/StudioStyles.xaml", UriKind.Relative)
                });
                welcome.Measure(new Size(width, 560));
                welcome.Arrange(new Rect(0, 0, width, 560));
                welcome.UpdateLayout();

                var background = Assert.IsType<SolidColorBrush>(welcome.Background);
                Assert.Equal(Color.FromRgb(13, 20, 34), background.Color);

                var tab = new AvalonDock.Controls.LayoutDocumentTabItem
                {
                    DataContext = new AvalonDock.Layout.LayoutDocument { Title = "Start" },
                    Style = (Style)welcome.FindResource(typeof(AvalonDock.Controls.LayoutDocumentTabItem))
                };
                tab.Measure(new Size(200, 50));
                tab.Arrange(new Rect(0, 0, 200, 50));
                Assert.Equal("Start", tab.Model.Title);

                var scroll = Assert.IsType<ScrollViewer>(welcome.Content);
                Assert.True(scroll.ExtentWidth <= scroll.ViewportWidth + 1);
                var buttons = FindButtons(welcome).ToArray();
                Assert.Equal(5, buttons.Length);
                foreach (var button in buttons)
                {
                    Assert.NotNull(button.Command);
                    Assert.True(button.Command.CanExecute(null));
                    button.Command.Execute(null);
                }
                Assert.Equal(5, executed);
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

    private static System.Collections.Generic.IEnumerable<Button> FindButtons(DependencyObject parent)
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is Button button) yield return button;
            foreach (var nested in FindButtons(child)) yield return nested;
        }
    }

    internal sealed class WelcomeCommands(RelayCommand command)
    {
        public RelayCommand ImportCsvCommand { get; } = command;
        public RelayCommand OpenProjectCommand { get; } = command;
        public RelayCommand LoadSpectroscopySampleCommand { get; } = command;
        public RelayCommand LoadSensorKineticsSampleCommand { get; } = command;
        public RelayCommand LoadDoseResponseSampleCommand { get; } = command;
    }
}
