using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Input;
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
    [Fact]
    public void FigurePicker_SelectsAxisAndInspectorEditsThroughSession()
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                var window = new MainWindow();
                var vm = window.ViewModel;
                vm.LoadSpectroscopySampleCommand.Execute(null);
                var graph = Assert.IsType<Pf.Plot.GraphModel>(vm.ActiveGraph);
                var picker = Assert.IsType<ComboBox>(window.FindName("FigureElementPicker"));
                picker.SelectedIndex = 1;
                Assert.Same(graph.BottomAxis, vm.Properties.CurrentTarget);
                var title = Assert.Single(vm.Properties.AllProperties, item => item.DisplayName == "Axis Title");
                string original = graph.BottomAxis.Title;
                title.Value = "Wavelength";
                Assert.Equal("Wavelength", graph.BottomAxis.Title);
                Assert.Contains(vm.Audit.Entries, entry => entry.ActionDescription == "SetObjectProperty");
                vm.Undo();
                Assert.Equal(original, graph.BottomAxis.Title);
            }
            catch (Exception error) when (error is not OutOfMemoryException) { failure = error; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(20)));
        if (failure != null) throw new AggregateException(failure);
    }

    [Fact]
    public void Shell_OpensEntirelyInsideTheWorkAreaOnAScaledDisplay()
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                var window = new MainWindow();
                var workArea = new Rect(48, 24, 1250, 780);
                window.FitStartupBounds(workArea);
                Assert.True(workArea.Contains(new Rect(window.Left, window.Top, window.Width, window.Height)));
                Assert.True(double.IsPositiveInfinity(window.MaxWidth));
                Assert.True(double.IsPositiveInfinity(window.MaxHeight));
            }
            catch (Exception error) when (error is not OutOfMemoryException) { failure = error; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(20)));
        if (failure != null) throw new AggregateException(failure);
    }

    [Fact]
    public void Shell_LeavesMaximizedBoundsToWindows()
    {
        var shell = XDocument.Load(Path.Combine(AppContext.BaseDirectory, "Shell.xaml"));
        var window = Assert.IsType<XElement>(shell.Root);
        Assert.Null(window.Attribute("MaxWidth"));
        Assert.Null(window.Attribute("MaxHeight"));
    }

    [Fact]
    public void PlotMenu_HistogramCreatesEditableGraphAndUnsupportedPlotIsDisabled()
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                var window = new MainWindow();
                var plot = Assert.IsType<MenuItem>(window.FindName("PlotMenu"));
                var distributions = Assert.Single(plot.Items.OfType<MenuItem>(), item => Equals(item.Header, "Box, Histogram, Violin"));
                var histogram = Assert.Single(distributions.Items.OfType<MenuItem>(), item => Equals(item.Header, "Histogram"));
                var stacked = Assert.Single(distributions.Items.OfType<MenuItem>(), item => Equals(item.Header, "Stacked Histogram"));
                Assert.False(stacked.IsEnabled);
                window.Dispatcher.Invoke(static () => { }, System.Windows.Threading.DispatcherPriority.ContextIdle);
                var command = Assert.IsAssignableFrom<ICommand>(histogram.Command);
                Assert.True(command.CanExecute(histogram.CommandParameter));
                command.Execute(histogram.CommandParameter);
                var graph = Assert.IsType<Pf.Plot.GraphModel>(window.ViewModel.ActiveGraph);
                Assert.IsType<Pf.Plot.HistogramPlotSeries>(Assert.Single(graph.Series));
                Assert.Contains(window.ViewModel.Explorer.RootNodes[0].Children, node => ReferenceEquals(graph, node.Model));
                window.ViewModel.Undo();
                Assert.Null(window.ViewModel.ActiveGraph);
                Assert.DoesNotContain(window.ViewModel.Explorer.RootNodes[0].Children, node => ReferenceEquals(graph, node.Model));
            }
            catch (Exception error) when (error is not OutOfMemoryException) { failure = error; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(20)));
        if (failure != null) throw new AggregateException(failure);
    }

    [Fact]
    public void CapabilityMenus_ExposeExistingCommandsWithoutEmptyPlaceholders()
    {
        var shell = XDocument.Load(Path.Combine(AppContext.BaseDirectory, "Shell.xaml"));
        var menuBar = Assert.Single(shell.Descendants(), element => element.Name.LocalName == "Menu");
        string[] expected = ["_File", "_Edit", "_View", "_Data", "_Plot", "_Column", "_Analysis",
            "_Statistics", "F_ormat", "_Tools", "_Preferences", "_Window", "_Help"];
        Assert.Equal(expected, menuBar.Elements().Select(element => (string?)element.Attribute("Header")));
        (string Menu, string Command)[] routes =
        [
            ("_Column", "OpenSmartFormulaCommand"), ("_Column", "ApplyFormulaCommand"),
            ("_Statistics", "OpenAnalysisOperationCommand"), ("F_ormat", "OpenElementPropertiesCommand"),
            ("F_ormat", "OpenMultiPanelLayoutCommand"), ("_Tools", "OpenPaletteCommand"),
            ("_Tools", "RepeatLastActionCommand"), ("_Preferences", "ToggleThemeCommand"),
            ("_Window", "ResetLayoutCommand")
        ];
        foreach (var (menu, command) in routes)
        {
            var group = Assert.Single(menuBar.Elements(), element => (string?)element.Attribute("Header") == menu);
            Assert.Contains(group.Elements(), element => (string?)element.Attribute("Command") == "{Binding " + command + "}");
        }
        foreach (var group in menuBar.Elements()) Assert.NotEmpty(group.Elements());
    }

    [Fact]
    public void ImportDataToolbarAndShortcut_UseTheCombinedFilePicker()
    {
        var shell = XDocument.Load(Path.Combine(AppContext.BaseDirectory, "Shell.xaml"));
        XNamespace automation = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
        var button = Assert.Single(shell.Descendants(automation + "Button"),
            item => (string?)item.Attribute("AutomationProperties.Name") == "Import data");
        var shortcut = Assert.Single(shell.Descendants(automation + "KeyBinding"),
            item => (string?)item.Attribute("Key") == "I" && (string?)item.Attribute("Modifiers") == "Ctrl");
        Assert.Equal("{Binding ImportDataCommand}", (string?)button.Attribute("Command"));
        Assert.Equal((string?)button.Attribute("Command"), (string?)shortcut.Attribute("Command"));
    }

    [Fact]
    public void DataMenu_MatchesReferenceAndDistinguishesImportsFromConnections()
    {
        var shell = XDocument.Load(Path.Combine(AppContext.BaseDirectory, "Shell.xaml"));
        var menu = Assert.Single(shell.Descendants(), element => (string?)element.Attribute("Header") == "_Data");
        var entries = menu.Elements().Where(element => element.Name.LocalName == "MenuItem").ToArray();
        string[] expected = ["Connect to File", "Connect to Cloud…", "Connect to Web…", "Connect to Database",
            "Connect Multiple Files…", "Clone Import…", "Re-Import Directly", "Re-Import…", "Import All Connected Data",
            "Import From File", "Connector - Excel (File)", "Connector - Text/CSV (File)", "No recent data sources"];
        Assert.Equal(expected, entries.Select(entry => (string?)entry.Attribute("Header")));
        foreach (var entry in entries.Where(entry => (string?)entry.Attribute("IsEnabled") == "False"))
            Assert.False(string.IsNullOrWhiteSpace((string?)entry.Attribute("ToolTip")));
        var database = Assert.Single(entries, entry => (string?)entry.Attribute("Header") == "Connect to Database");
        Assert.Null(database.Attribute("IsEnabled"));
        Assert.Equal("{Binding ImportDatabaseCommand}", (string?)Assert.Single(database.Elements()).Attribute("Command"));
        var imports = Assert.Single(entries, entry => (string?)entry.Attribute("Header") == "Import From File");
        string[] importCommands = ["{Binding ImportCsvCommand}", "{Binding ImportExcelCommand}"];
        Assert.Equal(importCommands, imports.Elements().Select(entry => (string?)entry.Attribute("Command")));
        Assert.DoesNotContain(menu.Descendants(), entry => ((string?)entry.Attribute("Header"))?.Contains(@"D:\", StringComparison.Ordinal) == true);
    }

    [Fact]
    public void EditMenu_MatchesRequestedGroupsAndExplainsUnavailableActions()
    {
        var shell = XDocument.Load(Path.Combine(AppContext.BaseDirectory, "Shell.xaml"));
        var menu = Assert.Single(shell.Descendants(), element => (string?)element.Attribute("Header") == "_Edit");
        var entries = menu.Elements().Where(element => element.Name.LocalName == "MenuItem").ToArray();
        string[] expected = ["{Binding UndoMenuHeader}", "Redo", "Cut", "Copy", "Paste", "Paste (Insert)",
            "Paste Transpose", "Paste Link", "Paste Link Transpose", "Paste Special", "Select…", "Insert", "Delete",
            "Clear", "Remove Links…", "Remove Operations for", "Project Browser…", "Find in Sheets…", "Replace…", "Go to…"];
        Assert.Equal(expected, entries.Select(entry => ((string?)entry.Attribute("Header") ?? string.Empty).Replace("_", string.Empty, StringComparison.Ordinal)));
        foreach (var entry in entries.Where(entry => (string?)entry.Attribute("IsEnabled") == "False"))
            Assert.False(string.IsNullOrWhiteSpace((string?)entry.Attribute("ToolTip")));
        Assert.NotEmpty(Assert.Single(entries, entry => (string?)entry.Attribute("Header") == "_Copy").Elements());
    }

    [Fact]
    public void FileMenu_MatchesRequestedGroupsAndExplainsUnavailableActions()
    {
        var shell = XDocument.Load(Path.Combine(AppContext.BaseDirectory, "Shell.xaml"));
        var menu = Assert.Single(shell.Descendants(), element => (string?)element.Attribute("Header") == "_File");
        var entries = menu.Elements().Where(element => element.Name.LocalName == "MenuItem").ToArray();
        string[] expected = ["New", "Sample Projects…", "Open…", "Open From Cloud…", "Append…", "Close",
            "Save Project", "Save Project As…", "Save Project to Cloud…", "Save Window As…", "Save Template As…",
            "Save Workbook As Analysis Template…", "Batch Processing…", "Print…", "Print Preview", "Page Setup…",
            "Export", "Recent Exports", "Recent Books", "Recent Graphs", "Recent Projects", "Recover Project", "Properties…", "Exit"];
        Assert.Equal(expected, entries.Select(entry => ((string?)entry.Attribute("Header") ?? string.Empty).Replace("_", string.Empty, StringComparison.Ordinal)));
        foreach (var entry in entries.Where(entry => (string?)entry.Attribute("IsEnabled") == "False"))
            Assert.False(string.IsNullOrWhiteSpace((string?)entry.Attribute("ToolTip")));
        var recent = Assert.Single(entries, entry => (string?)entry.Attribute("Header") == "Recent Projects");
        Assert.Contains(recent.Descendants(), element => ((string?)element.Attribute("Value"))?.Contains("OpenRecentProjectCommand", StringComparison.Ordinal) == true);
    }

    [Fact]
    public void FileClose_DismissesWorkspaceWithoutDeletingProjectData()
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                var window = new MainWindow();
                var dock = Assert.IsType<DockingManager>(window.FindName("DockManager"));
                var sheet = Assert.IsType<Pf.Data.Worksheet>(window.ViewModel.ActiveWorksheet);
                window.ViewModel.NavigateWorkspaceCommand.Execute("Start");
                Assert.True(Assert.Single(dock.Layout.Descendents().OfType<LayoutDocument>(), document => document.ContentId == "Doc_Start").IsSelected);
                window.ViewModel.NavigateWorkspaceCommand.Execute("Data");
                Assert.True(Assert.Single(dock.Layout.Descendents().OfType<LayoutDocument>(), document => document.ContentId == "Doc_ActiveWorksheet").IsSelected);
                var parent = sheet.Parent;
                Assert.Single(dock.Layout.Descendents().OfType<LayoutDocument>(), document => document.ContentId == "Doc_ActiveWorksheet").IsSelected = true;
                Assert.True(ApplicationCommands.Close.CanExecute(null, window));
                ApplicationCommands.Close.Execute(null, window);
                Assert.Null(window.ViewModel.ActiveWorksheet);
                Assert.Same(parent, sheet.Parent);
                Assert.Equal(2, sheet.ColumnCount);
                Assert.True(Assert.Single(dock.Layout.Descendents().OfType<LayoutDocument>(), document => document.ContentId == "Doc_Start").IsSelected);
                window.ViewModel.OpenDocument(sheet);
                Assert.Same(sheet, window.ViewModel.ActiveWorksheet);
                window.ViewModel.ShowProjectPropertiesCommand.Execute(null);
                Assert.Same(window.ViewModel.CurrentProject, window.ViewModel.Properties.CurrentTarget);
                Assert.False(window.ViewModel.OpenRecentProjectCommand.CanExecute("missing-project.pfp"));
            }
            catch (Exception error) when (error is not OutOfMemoryException) { failure = error; }
        });
        thread.SetApartmentState(ApartmentState.STA); thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(20)));
        if (failure != null) throw new AggregateException(failure);
    }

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
