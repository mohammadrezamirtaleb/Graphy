using System;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Input;
using AvalonDock.Serializer.Xml;
using AvalonDock.Layout;
using Pf.App.ViewModels;

namespace Pf.App;

public partial class MainWindow : Window
{
    private string? _defaultLayoutXml;
    private readonly System.Windows.Threading.DispatcherTimer _autosaveTimer = new() { Interval = TimeSpan.FromMinutes(2) };

    public MainViewModel ViewModel => (MainViewModel)DataContext;

    public MainWindow()
    {
        InitializeComponent();
        FitStartupBounds(SystemParameters.WorkArea);
        CommandBindings.Add(new CommandBinding(ApplicationCommands.Close, OnCloseWorkspace, CanCloseWorkspace));

        var vm = new MainViewModel();
        DataContext = vm;
        vm.AskAboutUnsavedProject = () => MessageBox.Show(this,
            "Save changes to the current project before continuing?", "Unsaved project",
            MessageBoxButton.YesNoCancel, MessageBoxImage.Warning, MessageBoxResult.Cancel) switch
        {
            MessageBoxResult.Yes => UnsavedProjectDecision.Save,
            MessageBoxResult.No => UnsavedProjectDecision.Discard,
            _ => UnsavedProjectDecision.Cancel
        };
        GraphPlotView.SelectFigureElement = InspectFigureElement;
        SheetViewportControl.EditCell = vm.EditWorksheetCell;
        SheetViewportControl.PasteCells = vm.PasteWorksheetCells;
        CommandBindings.Add(new CommandBinding(NavigationCommands.BrowseHome,
            (_, e) => { ProjectTree.Focus(); e.Handled = true; }));
        vm.Commands.CommandExecuted += (_, _) => SheetViewportControl.InvalidateVisual();
        Views.StudioTheme.SetMode(vm.IsDarkTheme);
        Views.StudioTheme.Apply(Resources, vm.IsDarkTheme);
        vm.RequestResetLayout += (s, e) => ResetToDefaultLayout();
        vm.RequestWorkspace += (_, request) =>
        {
            string workspace = request.Workspace;
            SelectWorkspace(workspace switch
            {
                "Start" => "Doc_Start", "Figure" => "Doc_ActiveGraph", _ => "Doc_ActiveWorksheet"
            });
            if (workspace == "Formula") Dispatcher.InvokeAsync(() =>
            {
                FormulaTextBox.Focus();
                if (FormulaTextBox.Template.FindName("PART_EditableTextBox", FormulaTextBox) is System.Windows.Controls.TextBox editor)
                {
                    editor.Focus(); editor.SelectAll();
                }
            });
        };
        vm.PropertyChanged += (s, e) =>
        {
            if (e.PropertyName == nameof(MainViewModel.IsDarkTheme))
            {
                Views.StudioTheme.SetMode(vm.IsDarkTheme);
                Views.StudioTheme.Apply(Resources, vm.IsDarkTheme);
            }
            if (e.PropertyName == nameof(MainViewModel.ActiveWorksheet) && vm.ActiveWorksheet != null)
                SelectWorkspace("Doc_ActiveWorksheet");
            else if (e.PropertyName == nameof(MainViewModel.ActiveGraph))
            {
                RefreshFigureElements();
                if (vm.ActiveGraph != null) SelectWorkspace("Doc_ActiveGraph");
            }
        };
        vm.Palette.PropertyChanged += (s, e) =>
        {
            if (string.Equals(e.PropertyName, nameof(vm.Palette.IsOpen), StringComparison.Ordinal) && vm.Palette.IsOpen)
            {
                Dispatcher.InvokeAsync(() =>
                {
                    PaletteSearchBox.Focus();
                    PaletteSearchBox.SelectAll();
                });
            }
        };

        Loaded += MainWindow_Loaded;
        Closing += MainWindow_Closing;
        _autosaveTimer.Tick += (_, _) => vm.TriggerAutosave();
        Loaded += (_, _) => _autosaveTimer.Start();
        Closed += (_, _) => _autosaveTimer.Stop();
    }

    private sealed record FigureElement(string Label, object Target);

    private bool _refreshingFigureElements;

    private void OnFigureElementsOpened(object sender, EventArgs e) => RefreshFigureElements();

    private void RefreshFigureElements()
    {
        var graph = ViewModel.ActiveGraph;
        var items = new List<FigureElement>();
        if (graph != null)
        {
            items.Add(new("Figure and title", graph));
            foreach (var layer in graph.Layers)
            {
                string prefix = graph.Layers.Count > 1 ? layer.Name + " / " : string.Empty;
                items.Add(new(prefix + "X axis", layer.BottomAxis));
                items.Add(new(prefix + "Y axis", layer.LeftAxis));
                if (layer.TopAxis is { } top) items.Add(new(prefix + "Top axis", top));
                if (layer.RightAxis is { } right) items.Add(new(prefix + "Right axis", right));
                items.Add(new(prefix + "Legend", layer.Legend));
                foreach (var series in layer.Series)
                {
                    string name = string.IsNullOrWhiteSpace(series.Name) ? series.GetType().Name : series.Name;
                    items.Add(new(prefix + name + (series.IsVisible ? string.Empty : " (hidden)"), series));
                }
            }
        }
        _refreshingFigureElements = true;
        try
        {
            FigureElementPicker.ItemsSource = items;
            FigureElementPicker.SelectedItem = items.FirstOrDefault(item =>
                ReferenceEquals(item.Target, GraphPlotView.SelectedFigureElement)) ?? items.FirstOrDefault();
        }
        finally { _refreshingFigureElements = false; }
    }

    private void OnFigureElementChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (!_refreshingFigureElements && FigureElementPicker.SelectedItem is FigureElement item)
            InspectFigureElement(item.Target, false);
    }

    private void InspectFigureElement(object target, bool focusEditor)
    {
        ViewModel.Properties.InspectObject(target);
        GraphPlotView.SelectedFigureElement = target;
        GraphPlotView.InvalidatePlot();
        RefreshFigureElements();
        if (FigureInspectorPane.IsHidden) FigureInspectorPane.Show();
        if (focusEditor)
        {
            FigureInspectorPane.IsActive = true;
            InspectorPropertyGrid.Focus();
            if (InspectorPropertyGrid.Items.Count > 0)
            {
                var first = InspectorPropertyGrid.Items[0];
                InspectorPropertyGrid.ScrollIntoView(first);
                InspectorPropertyGrid.CurrentCell = new System.Windows.Controls.DataGridCellInfo(first, InspectorPropertyGrid.Columns[1]);
                InspectorPropertyGrid.BeginEdit();
            }
        }
    }

    internal void FitStartupBounds(Rect workArea)
    {
        MinWidth = Math.Min(MinWidth, workArea.Width);
        MinHeight = Math.Min(MinHeight, workArea.Height);
        Width = Math.Min(Width, workArea.Width);
        Height = Math.Min(Height, workArea.Height);
        Left = workArea.Left + (workArea.Width - Width) / 2;
        Top = workArea.Top + (workArea.Height - Height) / 2;
    }

    [SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "Layout restore is non-fatal.")]
    private void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
        SheetViewportControl.CommandManager = ViewModel.Commands;
        GraphPlotView.ColumnDropped += (s, e) => ViewModel.HandleColumnDropped(e.Column);

        // Snapshot the default layout for future "Reset Layout" commands
        CaptureDefaultLayout();

        // Restore layout from user settings if available
        if (!string.IsNullOrWhiteSpace(ViewModel.Settings.WindowLayoutXml))
        {
            try
            {
                var serializer = new XmlLayoutSerializer(DockManager);
                using var reader = new StringReader(ViewModel.Settings.WindowLayoutXml);
                serializer.Deserialize(reader);
            }
            catch (Exception ex)
            {
                ViewModel.Log.AddWarning($"Could not restore previous window layout: {ex.Message}");
            }
        }

        // Earlier saved layouts predate the Start document. Add it without losing panel positions.
        var documents = DockManager.Layout.Descendents().OfType<LayoutDocument>().ToArray();
        if (!documents.Any(document => document.ContentId == "Doc_Start"))
        {
            var pane = DockManager.Layout.Descendents().OfType<LayoutDocumentPane>().FirstOrDefault();
            pane?.Children.Insert(0, StartDocument);
        }
        foreach (var document in documents)
        {
            if (document.ContentId == "Doc_ActiveWorksheet") document.Title = "Data workspace";
            else if (document.ContentId == "Doc_ActiveGraph") document.Title = "Figure canvas";
        }
        SelectWorkspace("Doc_Start");
    }

    private void SelectWorkspace(string contentId)
    {
        var document = DockManager.Layout.Descendents().OfType<LayoutDocument>()
            .FirstOrDefault(item => string.Equals(item.ContentId, contentId, StringComparison.Ordinal));
        if (document != null) document.IsSelected = true;
    }

    [SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "Layout save is non-fatal.")]
    private void MainWindow_Closing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        if (!ViewModel.CanLeaveProject())
        {
            e.Cancel = true;
            return;
        }

        // Serialize current layout into AppSettings
        try
        {
            var serializer = new XmlLayoutSerializer(DockManager);
            var sb = new StringBuilder();
            using var writer = new StringWriter(sb, System.Globalization.CultureInfo.InvariantCulture);
            serializer.Serialize(writer);

            ViewModel.Settings.WindowLayoutXml = sb.ToString();
            ViewModel.Settings.Save();
        }
        catch (Exception ex)
        {
            ViewModel.Log.AddWarning($"Could not save window layout: {ex.Message}");
        }
    }

    [SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "Layout capture is non-fatal.")]
    private void CaptureDefaultLayout()
    {
        try
        {
            var serializer = new XmlLayoutSerializer(DockManager);
            var sb = new StringBuilder();
            using var writer = new StringWriter(sb, System.Globalization.CultureInfo.InvariantCulture);
            serializer.Serialize(writer);
            _defaultLayoutXml = sb.ToString();
        }
        catch (Exception)
        {
            // Non-fatal
        }
    }

    [SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "Layout reset is non-fatal.")]
    public void ResetToDefaultLayout()
    {
        if (string.IsNullOrWhiteSpace(_defaultLayoutXml)) return;

        try
        {
            var serializer = new XmlLayoutSerializer(DockManager);
            using var reader = new StringReader(_defaultLayoutXml);
            serializer.Deserialize(reader);
        }
        catch (Exception ex)
        {
            ViewModel.Log.AddError($"Failed to reset window layout: {ex.Message}");
        }
    }

    private void OnTreeViewSelectedItemChanged(object sender, RoutedPropertyChangedEventArgs<object> e)
    {
        if (e.NewValue is ProjectNodeViewModel node)
        {
            ViewModel.Explorer.SelectedNode = node;
        }
    }

    private void OnConsoleTextBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            if (ViewModel.Console.ExecuteCommand.CanExecute(null))
            {
                ViewModel.Console.ExecuteCommand.Execute(null);
            }
            e.Handled = true;
        }
    }

    private void OnPaletteSearchBox_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Down)
        {
            ViewModel.Palette.MoveNext();
            e.Handled = true;
        }
        else if (e.Key == Key.Up)
        {
            ViewModel.Palette.MovePrevious();
            e.Handled = true;
        }
        else if (e.Key == Key.Enter)
        {
            ViewModel.Palette.ExecuteSelected();
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            ViewModel.Palette.IsOpen = false;
            e.Handled = true;
        }
    }

    private void OnPaletteBackdrop_MouseDown(object sender, MouseButtonEventArgs e)
    {
        if (ReferenceEquals(e.OriginalSource, sender))
        {
            ViewModel.Palette.IsOpen = false;
        }
    }

    private void OnPaletteListBox_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        ViewModel.Palette.ExecuteSelected();
    }

    private Point _treeDragStart;

    private void OnTreeViewPreviewMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (sender is System.Windows.Controls.TreeView tree)
        {
            _treeDragStart = e.GetPosition(tree);
        }
    }

    private void OnTreeViewPreviewMouseMove(object sender, MouseEventArgs e)
    {
        if (e.LeftButton == MouseButtonState.Pressed && sender is System.Windows.Controls.TreeView tree && tree.SelectedItem is ProjectNodeViewModel node)
        {
            if (node.Model is Pf.Data.IColumn col)
            {
                var pt = e.GetPosition(tree);
                if (Math.Abs(pt.X - _treeDragStart.X) > 5 || Math.Abs(pt.Y - _treeDragStart.Y) > 5)
                {
                    DragDrop.DoDragDrop(tree, new DataObject(typeof(Pf.Data.IColumn), col), DragDropEffects.Copy);
                }
            }
        }
    }

    private void CanCloseWorkspace(object sender, CanExecuteRoutedEventArgs e)
    {
        string? id = DockManager.Layout.Descendents().OfType<LayoutDocument>().FirstOrDefault(document => document.IsSelected)?.ContentId;
        e.CanExecute = (id == "Doc_ActiveWorksheet" && ViewModel.ActiveWorksheet != null) ||
            (id == "Doc_ActiveGraph" && ViewModel.ActiveGraph != null);
        e.Handled = true;
    }

    private void OnCloseWorkspace(object sender, ExecutedRoutedEventArgs e)
    {
        string? id = DockManager.Layout.Descendents().OfType<LayoutDocument>().FirstOrDefault(document => document.IsSelected)?.ContentId;
        if (id == "Doc_ActiveWorksheet") ViewModel.ActiveWorksheet = null;
        else if (id == "Doc_ActiveGraph") ViewModel.ActiveGraph = null;
        ViewModel.Properties.InspectObject(null);
        SelectWorkspace("Doc_Start");
        ViewModel.StatusText = "View closed. Its data remains in the project explorer.";
        e.Handled = true;
    }

    private void OnFileExit_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }

    private void OnAbout_Click(object sender, RoutedEventArgs e)
    {
        MessageBox.Show(
            "Graphy v0.1.0\nScientific Graphing and Data Analysis\nBuilt with C# 14 / .NET 10 LTS and SkiaSharp.\n\nPermissive Apache-2.0 / MIT Architecture.",
            "About Graphy",
            MessageBoxButton.OK,
            MessageBoxImage.Information);
    }
}
