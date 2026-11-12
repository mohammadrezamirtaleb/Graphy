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
    [InlineData(460, 560)]
    [InlineData(720, 430)]
    public void Welcome_ProvidesWorkingEntryPointsWithoutHorizontalOverflow(double width, double height)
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
                welcome.Measure(new Size(width, height));
                welcome.Arrange(new Rect(0, 0, width, height));
                welcome.UpdateLayout();

                var background = Assert.IsType<SolidColorBrush>(welcome.Background);
                Assert.Equal(Color.FromRgb(73, 80, 87), background.Color);

                var scroll = Assert.IsType<ScrollViewer>(welcome.Content);
                Assert.True(scroll.ExtentWidth <= scroll.ViewportWidth + 1);
                if (width >= 720) Assert.True(scroll.ExtentHeight <= scroll.ViewportHeight + 1);
                var buttons = FindButtons(welcome).ToArray();
                Assert.Equal(7, buttons.Length);
                foreach (var button in buttons)
                {
                    var content = Assert.IsType<StackPanel>(button.Content);
                    Assert.Single(content.Children.OfType<System.Windows.Shapes.Path>());
                    Assert.All(content.Children.OfType<TextBlock>(), label => Assert.DoesNotContain(".", label.Text, StringComparison.Ordinal));
                    button.ApplyTemplate();
                    var surface = Assert.IsType<Border>(button.Template.FindName("Chrome", button));
                    Assert.Equal(new Thickness(0), surface.BorderThickness);
                    Assert.True(surface.CornerRadius.TopLeft >= 10);
                    Assert.NotNull(button.Command);
                    Assert.True(button.Command.CanExecute(null));
                    button.Command.Execute(null);
                }
                Assert.Equal(7, executed);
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
        public RelayCommand ImportExcelCommand { get; } = command;
        public RelayCommand OpenTourCommand { get; } = command;
        public RelayCommand OpenProjectCommand { get; } = command;
        public RelayCommand LoadSpectroscopySampleCommand { get; } = command;
        public RelayCommand LoadSensorKineticsSampleCommand { get; } = command;
        public RelayCommand LoadDoseResponseSampleCommand { get; } = command;
    }
}
