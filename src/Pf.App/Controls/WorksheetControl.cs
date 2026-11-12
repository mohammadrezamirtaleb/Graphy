using System;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Pf.Data;

namespace Pf.App.Controls;

public class WorksheetControl : FrameworkElement
{
    private SolidColorBrush BackgroundBrush = CreateFrozenBrush(Color.FromRgb(13, 20, 34));
    private SolidColorBrush HeaderBackgroundBrush = CreateFrozenBrush(Color.FromRgb(27, 41, 64));
    private SolidColorBrush HeaderSelectedBrush = CreateFrozenBrush(Color.FromRgb(40, 90, 102));
    private SolidColorBrush GridLineBrush = CreateFrozenBrush(Color.FromRgb(36, 51, 72));
    private SolidColorBrush SelectionBrush = CreateFrozenBrush(Color.FromArgb(55, 94, 224, 192));
    private SolidColorBrush TextBrush = CreateFrozenBrush(Color.FromRgb(232, 238, 247));
    private SolidColorBrush HeaderTextBrush = CreateFrozenBrush(Color.FromRgb(207, 220, 238));
    private SolidColorBrush HeaderLabelBrush = CreateFrozenBrush(Color.FromRgb(169, 186, 208));
    private SolidColorBrush MaskedTextBrush = CreateFrozenBrush(Color.FromRgb(220, 100, 100));

    private Pen GridPen = CreateFrozenPen(CreateFrozenBrush(Color.FromRgb(36, 51, 72)), 0.5);
    private Pen ActiveCellPen = CreateFrozenPen(CreateFrozenBrush(Color.FromRgb(94, 224, 192)), 2.0);

    private static readonly Typeface CellTypeface = new(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
    private static readonly Typeface HeaderTypeface = new(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);

    private readonly VisualCollection _visuals;
    private readonly ScrollBar _vScrollBar;
    private readonly ScrollBar _hScrollBar;
    private readonly TextBox _editorTextBox;

    private (int Row, int Col)? _selectionAnchor;
    private (int Row, int Col)? _editingCell;
    private bool _isDragging;

    internal Action<NativeColumn<double>, int, double>? EditCell { get; set; }
    internal Action<Worksheet, int, int, string>? PasteCells { get; set; }
    internal static readonly DependencyProperty EditErrorProperty = DependencyProperty.Register(
        "EditError", typeof(string), typeof(WorksheetControl), new PropertyMetadata(string.Empty));
    /// <summary>Actionable feedback for an unsupported or invalid cell edit.</summary>
    public string EditError { get => (string)GetValue(EditErrorProperty); private set => SetValue(EditErrorProperty, value); }

    public Pf.Core.CommandManager? CommandManager { get; set; }

    public static readonly DependencyProperty WorksheetProperty =
        DependencyProperty.Register(
            nameof(Worksheet),
            typeof(Worksheet),
            typeof(WorksheetControl),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender | FrameworkPropertyMetadataOptions.AffectsMeasure, OnWorksheetChanged));

    public Worksheet? Worksheet
    {
        get => (Worksheet?)GetValue(WorksheetProperty);
        set => SetValue(WorksheetProperty, value);
    }

    public VirtualGridViewport Viewport { get; } = new() { ColumnWidth = 124, RowHeight = 28, RowHeaderWidth = 70 };

    public double ScrollX => _hScrollBar.Value;
    public double ScrollY => _vScrollBar.Value;

    // A dynamic resource invalidates custom drawing when the application palette changes.
    internal static readonly DependencyProperty SurfaceBrushProperty = DependencyProperty.Register(
        "SurfaceBrush", typeof(Brush), typeof(WorksheetControl),
        new FrameworkPropertyMetadata(Brushes.White, FrameworkPropertyMetadataOptions.AffectsRender));

    private void UpdatePalette()
    {
        SolidColorBrush Resolve(string key, SolidColorBrush fallback) => TryFindResource(key) as SolidColorBrush ?? fallback;
        BackgroundBrush = Resolve("StudioPanel", BackgroundBrush);
        HeaderBackgroundBrush = Resolve("StudioRaised", HeaderBackgroundBrush);
        HeaderSelectedBrush = Resolve("StudioSelection", HeaderSelectedBrush);
        SelectionBrush = Resolve("StudioSelection", SelectionBrush);
        TextBrush = Resolve("StudioText", TextBrush);
        HeaderTextBrush = TextBrush;
        HeaderLabelBrush = Resolve("StudioMuted", HeaderLabelBrush);
        var grid = Resolve("StudioBorder", GridLineBrush);
        if (!ReferenceEquals(grid, GridLineBrush)) { GridLineBrush = grid; GridPen = CreateFrozenPen(grid, 0.5); }
        var accent = Resolve("StudioAccent", (SolidColorBrush)ActiveCellPen.Brush);
        if (!ReferenceEquals(accent, ActiveCellPen.Brush)) ActiveCellPen = CreateFrozenPen(accent, 2);
    }

    public WorksheetControl()
    {
        SetResourceReference(SurfaceBrushProperty, "StudioPanel");
        Focusable = true;
        ClipToBounds = true;
        CommandBindings.Add(new CommandBinding(ApplicationCommands.Copy,
            (_, e) => { CopySelectionToClipboard(); e.Handled = true; },
            (_, e) => { e.CanExecute = !_editingCell.HasValue && Worksheet != null && !Worksheet.Selection.IsEmpty; e.Handled = true; }));
        CommandBindings.Add(new CommandBinding(ApplicationCommands.Paste,
            (_, e) => { PasteFromClipboard(); e.Handled = true; },
            (_, e) => { e.CanExecute = !_editingCell.HasValue && Worksheet != null && HasClipboardText(); e.Handled = true; }));
        CommandBindings.Add(new CommandBinding(ApplicationCommands.SelectAll,
            (_, e) => { SelectAllCells(); e.Handled = true; },
            (_, e) => { e.CanExecute = !_editingCell.HasValue && Worksheet is { RowCount: > 0, ColumnCount: > 0 }; e.Handled = true; }));

        _visuals = new VisualCollection(this);

        _vScrollBar = new ScrollBar
        {
            Orientation = Orientation.Vertical,
            Width = 16.0
        };
        _vScrollBar.ValueChanged += (_, _) => InvalidateVisual();

        _hScrollBar = new ScrollBar
        {
            Orientation = Orientation.Horizontal,
            Height = 16.0
        };
        _hScrollBar.ValueChanged += (_, _) => InvalidateVisual();

        _editorTextBox = new TextBox
        {
            Visibility = Visibility.Collapsed,
            Background = new SolidColorBrush(Color.FromRgb(27, 41, 64)),
            Foreground = new SolidColorBrush(Color.FromRgb(255, 255, 255)),
            BorderBrush = new SolidColorBrush(Color.FromRgb(94, 224, 192)),
            BorderThickness = new Thickness(0),
            Padding = new Thickness(2, 1, 2, 1),
            FontFamily = new FontFamily("Segoe UI"),
            FontSize = 12.0
        };
        _editorTextBox.SetResourceReference(System.Windows.Controls.Control.BackgroundProperty, "StudioRaised");
        _editorTextBox.SetResourceReference(System.Windows.Controls.Control.ForegroundProperty, "StudioText");
        _editorTextBox.SetResourceReference(System.Windows.Controls.Control.BorderBrushProperty, "StudioAccent");
        AutomationProperties.SetName(_editorTextBox, "Worksheet cell value");
        AutomationProperties.SetHelpText(_editorTextBox, "Use a decimal point. Enter commits; Escape cancels.");
        _editorTextBox.KeyDown += OnEditorKeyDown;
        _editorTextBox.LostFocus += (_, _) => CommitEdit();

        _visuals.Add(_vScrollBar);
        _visuals.Add(_hScrollBar);
        _visuals.Add(_editorTextBox);
    }

    private static void OnWorksheetChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is WorksheetControl ctrl)
        {
            ctrl.CancelEdit();
            if (e.OldValue is Worksheet oldSheet)
            {
                oldSheet.Selection.SelectionChanged -= ctrl.OnSelectionChanged;
            }
            if (e.NewValue is Worksheet newSheet)
            {
                newSheet.Selection.SelectionChanged += ctrl.OnSelectionChanged;
            }
            ctrl.UpdateScrollBars();
            ctrl.InvalidateVisual();
        }
    }

    private void OnSelectionChanged(object? sender, EventArgs e)
    {
        InvalidateVisual();
    }

    protected override int VisualChildrenCount => _visuals.Count;

    protected override Visual GetVisualChild(int index) => _visuals[index];

    protected override Size MeasureOverride(Size availableSize)
    {
        _vScrollBar.Measure(new Size(16.0, Math.Max(0, availableSize.Height - 16.0)));
        _hScrollBar.Measure(new Size(Math.Max(0, availableSize.Width - 16.0), 16.0));
        _editorTextBox.Measure(availableSize);
        return availableSize;
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        double vWidth = 16.0;
        double hHeight = 16.0;

        _vScrollBar.Arrange(new Rect(Math.Max(0, finalSize.Width - vWidth), 0, vWidth, Math.Max(0, finalSize.Height - hHeight)));
        _hScrollBar.Arrange(new Rect(0, Math.Max(0, finalSize.Height - hHeight), Math.Max(0, finalSize.Width - vWidth), hHeight));

        if (_editorTextBox.Visibility == Visibility.Visible && _editingCell.HasValue && Worksheet != null)
        {
            var (r, c) = _editingCell.Value;
            double totalHeaderHeight = Viewport.GetTotalHeaderHeight(Worksheet.UserParameterRows.Count);
            double cellX = Viewport.RowHeaderWidth + (c * Viewport.ColumnWidth) - ScrollX;
            double cellY = totalHeaderHeight + (r * Viewport.RowHeight) - ScrollY;
            _editorTextBox.Arrange(new Rect(cellX, cellY, Viewport.ColumnWidth, Viewport.RowHeight));
        }
        else
        {
            _editorTextBox.Arrange(new Rect(0, 0, 0, 0));
        }

        UpdateScrollBars();
        return finalSize;
    }

    public void UpdateScrollBars()
    {
        if (Worksheet == null)
        {
            _vScrollBar.Maximum = 0;
            _hScrollBar.Maximum = 0;
            return;
        }

        int userParamCount = Worksheet.UserParameterRows.Count;
        double totalHeaderHeight = Viewport.GetTotalHeaderHeight(userParamCount);

        double viewportHeight = Math.Max(0, ActualHeight - 16.0 - totalHeaderHeight);
        double viewportWidth = Math.Max(0, ActualWidth - 16.0 - Viewport.RowHeaderWidth);

        double totalContentHeight = Worksheet.RowCount * Viewport.RowHeight;
        double totalContentWidth = Worksheet.ColumnCount * Viewport.ColumnWidth;

        _vScrollBar.ViewportSize = viewportHeight;
        _vScrollBar.Maximum = Math.Max(0, totalContentHeight - viewportHeight);

        _hScrollBar.ViewportSize = viewportWidth;
        _hScrollBar.Maximum = Math.Max(0, totalContentWidth - viewportWidth);
    }

    internal static string FormatDisplayValue(ColumnBase column, int row)
    {
        if ((uint)row >= (uint)column.RowCount) return string.Empty;
        double? number = column switch
        {
            NativeColumn<double> values => values[row],
            FormulaColumn<double> values => values[row],
            MirrorColumn<double> values => values[row],
            MemoryMappedColumn<double> values => values[row],
            _ => null
        };
        return number.HasValue ? number.Value.ToString("G8", CultureInfo.InvariantCulture) : column.GetFormattedValue(row);
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        base.OnRender(drawingContext);
        ArgumentNullException.ThrowIfNull(drawingContext);

        double width = ActualWidth;
        double height = ActualHeight;
        if (width <= 0 || height <= 0) return;

        UpdatePalette();
        // 1. Draw entire background
        drawingContext.DrawRectangle(BackgroundBrush, null, new Rect(0, 0, width, height));

        var sheet = Worksheet;
        if (sheet == null) return;

        double dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        int userParamCount = sheet.UserParameterRows.Count;
        int headerRowCount = VirtualGridViewport.GetHeaderRowCount(userParamCount);
        double totalHeaderHeight = Viewport.GetTotalHeaderHeight(userParamCount);
        double rowHeaderWidth = Viewport.RowHeaderWidth;
        double colWidth = Viewport.ColumnWidth;
        double rowHeight = Viewport.RowHeight;
        double headerRowHeight = Viewport.HeaderRowHeight;

        double clientWidth = Math.Max(0, width - 16.0 - rowHeaderWidth);
        double clientHeight = Math.Max(0, height - 16.0 - totalHeaderHeight);

        var (startCol, endCol) = VirtualGridViewport.CalculateVisibleRange(ScrollX, clientWidth, colWidth, sheet.ColumnCount);
        var (startRow, endRow) = VirtualGridViewport.CalculateVisibleRange(ScrollY, clientHeight, rowHeight, sheet.RowCount);

        // 2. Draw Data Cells
        for (int r = startRow; r <= endRow && r < sheet.RowCount; r++)
        {
            double cellY = totalHeaderHeight + (r * rowHeight) - ScrollY;
            if (cellY + rowHeight < totalHeaderHeight || cellY > height - 16.0) continue;

            for (int c = startCol; c <= endCol && c < sheet.ColumnCount; c++)
            {
                double cellX = rowHeaderWidth + (c * colWidth) - ScrollX;
                if (cellX + colWidth < rowHeaderWidth || cellX > width - 16.0) continue;

                var cellRect = new Rect(cellX, cellY, colWidth, rowHeight);

                // Check selection
                if (sheet.Selection.Contains(r, c))
                {
                    drawingContext.DrawRectangle(SelectionBrush, null, cellRect);
                }

                // Grid line
                drawingContext.DrawRectangle(null, GridPen, cellRect);

                // Cell value
                var col = sheet.Columns[c];
                string val = FormatDisplayValue(col, r);
                if (!string.IsNullOrEmpty(val))
                {
                    bool isMasked = col.Mask.IsMasked(r);
                    Brush textBrush = isMasked ? MaskedTextBrush : TextBrush;
                    var ft = new FormattedText(
                        val,
                        CultureInfo.InvariantCulture,
                        FlowDirection.LeftToRight,
                        CellTypeface,
                        12.0,
                        textBrush,
                        dpi);
                    ft.MaxTextWidth = Math.Max(1.0, colWidth - 8.0);
                    ft.MaxTextHeight = Math.Max(1.0, rowHeight - 4.0);

                    drawingContext.DrawText(ft, new Point(cellX + 4.0, cellY + 3.0));
                }

                // Active cell highlight
                if (sheet.Selection.ActiveCell is { } active && active.Row == r && active.Column == c)
                {
                    drawingContext.DrawRectangle(null, ActiveCellPen, cellRect);
                }
            }
        }

        // 3. Draw Frozen Row Headers (Left column)
        drawingContext.DrawRectangle(HeaderBackgroundBrush, null, new Rect(0, totalHeaderHeight, rowHeaderWidth, clientHeight));
        for (int r = startRow; r <= endRow && r < sheet.RowCount; r++)
        {
            double rowY = totalHeaderHeight + (r * rowHeight) - ScrollY;
            var headerRect = new Rect(0, rowY, rowHeaderWidth, rowHeight);

            bool isRowSelected = false;
            for (int i = 0; i < sheet.Selection.Ranges.Count; i++)
            {
                var rng = sheet.Selection.Ranges[i];
                if (rng.MinRow <= r && r <= rng.MaxRow)
                {
                    isRowSelected = true;
                    break;
                }
            }

            var rowBg = isRowSelected ? HeaderSelectedBrush : HeaderBackgroundBrush;
            drawingContext.DrawRectangle(rowBg, GridPen, headerRect);

            var ft = new FormattedText(
                (r + 1).ToString(CultureInfo.InvariantCulture),
                CultureInfo.InvariantCulture,
                FlowDirection.LeftToRight,
                CellTypeface,
                11.0,
                isRowSelected ? TextBrush : HeaderLabelBrush,
                dpi);
            drawingContext.DrawText(ft, new Point(8.0, rowY + 4.0));
        }

        // 4. Draw Frozen Column Headers (Top rows)
        drawingContext.DrawRectangle(HeaderBackgroundBrush, null, new Rect(0, 0, width, totalHeaderHeight));

        // Header row labels on left
        string[] standardHeaderLabels = ["Name", "Type", "Long Name", "Units", "Comments"];
        for (int hr = 0; hr < headerRowCount; hr++)
        {
            double hy = hr * headerRowHeight;
            string label = hr < standardHeaderLabels.Length
                ? standardHeaderLabels[hr]
                : sheet.UserParameterRows[hr - standardHeaderLabels.Length];

            var labelRect = new Rect(0, hy, rowHeaderWidth, headerRowHeight);
            drawingContext.DrawRectangle(null, GridPen, labelRect);

            var ft = new FormattedText(
                label,
                CultureInfo.InvariantCulture,
                FlowDirection.LeftToRight,
                HeaderTypeface,
                10.0,
                HeaderLabelBrush,
                dpi);
            ft.MaxTextWidth = Math.Max(1.0, rowHeaderWidth - 4.0);
            drawingContext.DrawText(ft, new Point(4.0, hy + 5.0));
        }

        // Column headers for visible columns
        for (int c = startCol; c <= endCol && c < sheet.ColumnCount; c++)
        {
            double colX = rowHeaderWidth + (c * colWidth) - ScrollX;
            if (colX + colWidth < rowHeaderWidth || colX > width - 16.0) continue;

            bool isColSelected = false;
            for (int i = 0; i < sheet.Selection.Ranges.Count; i++)
            {
                var rng = sheet.Selection.Ranges[i];
                if (rng.MinColumn <= c && c <= rng.MaxColumn)
                {
                    isColSelected = true;
                    break;
                }
            }

            for (int hr = 0; hr < headerRowCount; hr++)
            {
                double hy = hr * headerRowHeight;
                var hRect = new Rect(colX, hy, colWidth, headerRowHeight);

                HeaderRowType rowType = hr switch
                {
                    0 => HeaderRowType.ShortName,
                    1 => HeaderRowType.Designation,
                    2 => HeaderRowType.LongName,
                    3 => HeaderRowType.Units,
                    4 => HeaderRowType.Comments,
                    _ => HeaderRowType.UserParameter
                };

                string? userParam = rowType == HeaderRowType.UserParameter
                    ? sheet.UserParameterRows[hr - 5]
                    : null;

                string val = sheet.GetHeaderValue(rowType, c, userParam);

                var headerBg = isColSelected ? HeaderSelectedBrush : HeaderBackgroundBrush;
                drawingContext.DrawRectangle(headerBg, GridPen, hRect);

                if (!string.IsNullOrEmpty(val))
                {
                    var ft = new FormattedText(
                        val,
                        CultureInfo.InvariantCulture,
                        FlowDirection.LeftToRight,
                        hr == 0 ? HeaderTypeface : CellTypeface,
                        hr == 0 ? 12.0 : 11.0,
                        isColSelected ? TextBrush : HeaderTextBrush,
                        dpi);
                    ft.MaxTextWidth = Math.Max(1.0, colWidth - 6.0);
                    ft.MaxTextHeight = Math.Max(1.0, headerRowHeight - 4.0);

                    drawingContext.DrawText(ft, new Point(colX + 4.0, hy + 4.0));
                }
            }
        }

        // 5. Draw Top-Left Corner Box
        var cornerRect = new Rect(0, 0, rowHeaderWidth, totalHeaderHeight);
        drawingContext.DrawRectangle(HeaderBackgroundBrush, GridPen, cornerRect);
        var cornerFt = new FormattedText(
            "Sheet",
            CultureInfo.InvariantCulture,
            FlowDirection.LeftToRight,
            HeaderTypeface,
            11.0,
            HeaderLabelBrush,
            dpi);
        drawingContext.DrawText(cornerFt, new Point(8.0, totalHeaderHeight / 2.0 - 8.0));
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        ArgumentNullException.ThrowIfNull(e);

        Focus();
        var pt = e.GetPosition(this);
        var sheet = Worksheet;
        if (sheet == null) return;

        int userParamCount = sheet.UserParameterRows.Count;
        var hit = Viewport.HitTest(pt.X, pt.Y, ScrollX, ScrollY, sheet.RowCount, sheet.ColumnCount, userParamCount);

        if (e.ClickCount == 2 && hit.HitArea == ViewportHitArea.DataCell)
        {
            BeginEdit(hit.Row, hit.Column);
            e.Handled = true;
            return;
        }

        if (_editingCell.HasValue)
        {
            CommitEdit();
            if (_editingCell.HasValue) return;
        }

        bool ctrl = Keyboard.Modifiers.HasFlag(ModifierKeys.Control);
        bool shift = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift);

        switch (hit.HitArea)
        {
            case ViewportHitArea.TopLeftCorner:
                sheet.Selection.SetRange(new CellRange(0, 0, Math.Max(0, sheet.RowCount - 1), Math.Max(0, sheet.ColumnCount - 1)));
                break;

            case ViewportHitArea.ColumnHeader:
                var colRange = CellRange.FromColumns(hit.Column, hit.Column, sheet.RowCount);
                if (ctrl)
                {
                    sheet.Selection.AddRange(colRange);
                }
                else if (shift && _selectionAnchor.HasValue)
                {
                    sheet.Selection.SetRange(CellRange.FromColumns(_selectionAnchor.Value.Col, hit.Column, sheet.RowCount));
                }
                else
                {
                    sheet.Selection.SetRange(colRange);
                    _selectionAnchor = (0, hit.Column);
                }
                break;

            case ViewportHitArea.RowHeader:
                var rowRange = CellRange.FromRows(hit.Row, hit.Row, sheet.ColumnCount);
                if (ctrl)
                {
                    sheet.Selection.AddRange(rowRange);
                }
                else if (shift && _selectionAnchor.HasValue)
                {
                    sheet.Selection.SetRange(CellRange.FromRows(_selectionAnchor.Value.Row, hit.Row, sheet.ColumnCount));
                }
                else
                {
                    sheet.Selection.SetRange(rowRange);
                    _selectionAnchor = (hit.Row, 0);
                }
                break;

            case ViewportHitArea.DataCell:
                if (shift && _selectionAnchor.HasValue)
                {
                    var range = new CellRange(_selectionAnchor.Value.Row, _selectionAnchor.Value.Col, hit.Row, hit.Column);
                    sheet.Selection.SetRange(range);
                }
                else if (ctrl)
                {
                    var range = CellRange.FromSingleCell(hit.Row, hit.Column);
                    sheet.Selection.AddRange(range);
                    _selectionAnchor = (hit.Row, hit.Column);
                }
                else
                {
                    var range = CellRange.FromSingleCell(hit.Row, hit.Column);
                    sheet.Selection.SetRange(range);
                    _selectionAnchor = (hit.Row, hit.Column);
                }
                break;
        }

        _isDragging = true;
        CaptureMouse();
        InvalidateVisual();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        ArgumentNullException.ThrowIfNull(e);

        if (!_isDragging || !_selectionAnchor.HasValue || Worksheet == null) return;

        var pt = e.GetPosition(this);
        var hit = Viewport.HitTest(pt.X, pt.Y, ScrollX, ScrollY, Worksheet.RowCount, Worksheet.ColumnCount, Worksheet.UserParameterRows.Count);

        if (hit.HitArea == ViewportHitArea.DataCell)
        {
            var range = new CellRange(_selectionAnchor.Value.Row, _selectionAnchor.Value.Col, hit.Row, hit.Column);
            Worksheet.Selection.SetRange(range);
            InvalidateVisual();
        }
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        _isDragging = false;
        ReleaseMouseCapture();
    }

    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        base.OnMouseWheel(e);
        ArgumentNullException.ThrowIfNull(e);

        if (Keyboard.Modifiers.HasFlag(ModifierKeys.Shift))
        {
            _hScrollBar.Value = Math.Clamp(_hScrollBar.Value - (e.Delta / 2.0), 0, _hScrollBar.Maximum);
        }
        else
        {
            _vScrollBar.Value = Math.Clamp(_vScrollBar.Value - (e.Delta / 2.0), 0, _vScrollBar.Maximum);
        }

        InvalidateVisual();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        ArgumentNullException.ThrowIfNull(e);
        if (Worksheet == null) return;

        if (e.Key == Key.A && Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
        {
            SelectAllCells();
            e.Handled = true;
            return;
        }

        if (e.Key == Key.C && Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
        {
            CopySelectionToClipboard();
            e.Handled = true;
            return;
        }

        if (e.Key == Key.V && Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
        {
            PasteFromClipboard();
            e.Handled = true;
            return;
        }

        if (e.Key == Key.Delete)
        {
            ClearSelectedCells();
            e.Handled = true;
            return;
        }

        if (e.Key == Key.F2 || (e.Key == Key.Enter && !Keyboard.Modifiers.HasFlag(ModifierKeys.Control)))
        {
            if (Worksheet.Selection.ActiveCell is { } activeCell)
            {
                BeginEdit(activeCell.Row, activeCell.Column);
                e.Handled = true;
                return;
            }
        }

        if (Worksheet.Selection.ActiveCell is { } active)
        {
            int r = active.Row;
            int c = active.Column;

            switch (e.Key)
            {
                case Key.Up:
                    r = Math.Max(0, r - 1);
                    break;
                case Key.Down:
                    r = Math.Min(Math.Max(0, Worksheet.RowCount - 1), r + 1);
                    break;
                case Key.Left:
                    c = Math.Max(0, c - 1);
                    break;
                case Key.Right:
                    c = Math.Min(Math.Max(0, Worksheet.ColumnCount - 1), c + 1);
                    break;
                default:
                    return;
            }

            if (Keyboard.Modifiers.HasFlag(ModifierKeys.Shift) && _selectionAnchor.HasValue)
            {
                Worksheet.Selection.SetRange(new CellRange(_selectionAnchor.Value.Row, _selectionAnchor.Value.Col, r, c));
                Worksheet.Selection.ActiveCell = (r, c);
            }
            else
            {
                Worksheet.Selection.SetRange(CellRange.FromSingleCell(r, c));
                _selectionAnchor = (r, c);
            }

            EnsureCellVisible(r, c);
            InvalidateVisual();
            e.Handled = true;
        }
    }

    public void EnsureCellVisible(int row, int col)
    {
        double cellY = row * Viewport.RowHeight;
        double cellX = col * Viewport.ColumnWidth;

        if (cellY < _vScrollBar.Value)
        {
            _vScrollBar.Value = cellY;
        }
        else if (cellY + Viewport.RowHeight > _vScrollBar.Value + _vScrollBar.ViewportSize)
        {
            _vScrollBar.Value = cellY + Viewport.RowHeight - _vScrollBar.ViewportSize;
        }

        if (cellX < _hScrollBar.Value)
        {
            _hScrollBar.Value = cellX;
        }
        else if (cellX + Viewport.ColumnWidth > _hScrollBar.Value + _hScrollBar.ViewportSize)
        {
            _hScrollBar.Value = cellX + Viewport.ColumnWidth - _hScrollBar.ViewportSize;
        }
    }

    public void BeginEdit(int row, int col)
    {
        if (Worksheet == null || row < 0 || col < 0 || col >= Worksheet.ColumnCount) return;
        if (_editingCell.HasValue) { CommitEdit(); if (_editingCell.HasValue) return; }
        var column = Worksheet.Columns[col];
        if (column is not NativeColumn<double> || row >= column.RowCount)
        {
            EditError = "Cell editing currently supports existing native numeric cells. Formula and mirror columns are read-only here.";
            return;
        }
        EditError = string.Empty;
        _editingCell = (row, col);
        _editorTextBox.Text = column.GetFormattedValue(row);
        _editorTextBox.Visibility = Visibility.Visible;
        InvalidateArrange();
        _editorTextBox.Focus();
        _editorTextBox.SelectAll();
    }

    public void CommitEdit()
    {
        if (_editingCell == null || Worksheet == null) return;
        var (row, col) = _editingCell.Value;
        string text = _editorTextBox.Text.Trim();
        if (!double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double parsedVal))
        {
            EditError = "Enter a number using a decimal point, such as 1.5. Your original value has not changed. Press Escape to cancel.";
            return;
        }
        if (Worksheet.Columns[col] is NativeColumn<double> column && !column[row].Equals(parsedVal))
        {
            if (EditCell != null) EditCell(column, row, parsedVal);
            else
            {
                var cmd = new SetCellValueCommand<double>(column, row, parsedVal);
                if (CommandManager != null) CommandManager.Execute(cmd); else cmd.Do();
            }
        }
        _editingCell = null;
        EditError = string.Empty;
        _editorTextBox.Visibility = Visibility.Collapsed;
        InvalidateArrange();
        InvalidateVisual();
    }

    public void CancelEdit()
    {
        EditError = string.Empty;
        _editingCell = null;
        _editorTextBox.Visibility = Visibility.Collapsed;
        InvalidateArrange();
        Focus();
    }

    private void OnEditorKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            CommitEdit();
            if (_editingCell.HasValue) { e.Handled = true; return; }
            if (Worksheet != null && Worksheet.Selection.ActiveCell is { } active)
            {
                int nextRow = Math.Min(Worksheet.RowCount - 1, active.Row + 1);
                Worksheet.Selection.SetRange(CellRange.FromSingleCell(nextRow, active.Column));
                EnsureCellVisible(nextRow, active.Column);
            }
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            CancelEdit();
            e.Handled = true;
        }
    }

    private static bool HasClipboardText()
    {
        try { return Clipboard.ContainsText(); }
        catch (System.Runtime.InteropServices.ExternalException) { return false; }
    }

    private void SelectAllCells()
    {
        if (Worksheet is not { RowCount: > 0, ColumnCount: > 0 }) return;
        Worksheet.Selection.SetRange(new CellRange(0, 0, Worksheet.RowCount - 1, Worksheet.ColumnCount - 1));
        InvalidateVisual();
    }

    public void CopySelectionToClipboard()
    {
        if (Worksheet == null || Worksheet.Selection.IsEmpty) return;
        var sb = new System.Text.StringBuilder();
        foreach (var range in Worksheet.Selection.Ranges)
        {
            for (int r = range.MinRow; r <= range.MaxRow && r < Worksheet.RowCount; r++)
            {
                for (int c = range.MinColumn; c <= range.MaxColumn && c < Worksheet.ColumnCount; c++)
                {
                    if (c > range.MinColumn) sb.Append('\t');
                    sb.Append(Worksheet.Columns[c].GetFormattedValue(r));
                }
                sb.AppendLine();
            }
        }
        try
        {
            Clipboard.SetText(sb.ToString());
            EditError = string.Empty;
        }
        catch (System.Runtime.InteropServices.ExternalException)
        {
            EditError = "The clipboard is busy. Try copying again.";
        }
    }

    public void PasteFromClipboard()
    {
        if (Worksheet == null) return;
        try
        {
            string tsv = Clipboard.GetText();
            if (tsv.Length == 0) return;
            int targetRow = Worksheet.Selection.ActiveCell?.Row ?? 0;
            int targetCol = Worksheet.Selection.ActiveCell?.Column ?? 0;
            if (PasteCells != null)
                PasteCells(Worksheet, targetRow, targetCol, tsv);
            else
            {
                var command = new PasteClipboardCommand(Worksheet, targetRow, targetCol, tsv);
                if (CommandManager != null) CommandManager.Execute(command);
                else command.Do();
            }
            EditError = string.Empty;
            InvalidateVisual();
        }
        catch (Exception error) when (error is ArgumentException or InvalidOperationException or OverflowException)
        {
            EditError = error.Message;
        }
        catch (System.Runtime.InteropServices.ExternalException)
        {
            EditError = "The clipboard is busy. Try pasting again.";
        }
    }

    public void ClearSelectedCells()
    {
        if (Worksheet == null || Worksheet.Selection.IsEmpty) return;
        foreach (var range in Worksheet.Selection.Ranges)
        {
            for (int r = range.MinRow; r <= range.MaxRow && r < Worksheet.RowCount; r++)
            {
                for (int c = range.MinColumn; c <= range.MaxColumn && c < Worksheet.ColumnCount; c++)
                {
                    if (Worksheet.Columns[c] is NativeColumn<double> nd && r < nd.RowCount)
                    {
                        var cmd = new SetCellValueCommand<double>(nd, r, 0.0);
                        if (CommandManager != null) CommandManager.Execute(cmd);
                        else cmd.Do();
                    }
                }
            }
        }
        InvalidateVisual();
    }

    private static SolidColorBrush CreateFrozenBrush(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }

    private static Pen CreateFrozenPen(Brush brush, double thickness)
    {
        var pen = new Pen(brush, thickness);
        pen.Freeze();
        return pen;
    }
}
