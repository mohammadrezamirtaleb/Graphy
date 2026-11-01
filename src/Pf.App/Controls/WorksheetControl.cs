using System;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Pf.Data;

namespace Pf.App.Controls;

public class WorksheetControl : FrameworkElement
{
    private static readonly SolidColorBrush BackgroundBrush = CreateFrozenBrush(Color.FromRgb(30, 30, 30));
    private static readonly SolidColorBrush HeaderBackgroundBrush = CreateFrozenBrush(Color.FromRgb(40, 40, 42));
    private static readonly SolidColorBrush HeaderSelectedBrush = CreateFrozenBrush(Color.FromRgb(14, 76, 117));
    private static readonly SolidColorBrush GridLineBrush = CreateFrozenBrush(Color.FromRgb(55, 55, 58));
    private static readonly SolidColorBrush SelectionBrush = CreateFrozenBrush(Color.FromArgb(70, 0, 122, 204));
    private static readonly SolidColorBrush TextBrush = CreateFrozenBrush(Color.FromRgb(230, 230, 230));
    private static readonly SolidColorBrush HeaderTextBrush = CreateFrozenBrush(Color.FromRgb(215, 215, 215));
    private static readonly SolidColorBrush HeaderLabelBrush = CreateFrozenBrush(Color.FromRgb(150, 150, 150));
    private static readonly SolidColorBrush MaskedTextBrush = CreateFrozenBrush(Color.FromRgb(220, 100, 100));

    private static readonly Pen GridPen = CreateFrozenPen(GridLineBrush, 1.0);
    private static readonly Pen ActiveCellPen = CreateFrozenPen(CreateFrozenBrush(Color.FromRgb(0, 122, 204)), 2.0);

    private static readonly Typeface CellTypeface = new(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
    private static readonly Typeface HeaderTypeface = new(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);

    private readonly VisualCollection _visuals;
    private readonly ScrollBar _vScrollBar;
    private readonly ScrollBar _hScrollBar;

    private (int Row, int Col)? _selectionAnchor;
    private bool _isDragging;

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

    public VirtualGridViewport Viewport { get; } = new();

    public double ScrollX => _hScrollBar.Value;
    public double ScrollY => _vScrollBar.Value;

    public WorksheetControl()
    {
        Focusable = true;
        ClipToBounds = true;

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

        _visuals.Add(_vScrollBar);
        _visuals.Add(_hScrollBar);
    }

    private static void OnWorksheetChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is WorksheetControl ctrl)
        {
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
        return availableSize;
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        double vWidth = 16.0;
        double hHeight = 16.0;

        _vScrollBar.Arrange(new Rect(Math.Max(0, finalSize.Width - vWidth), 0, vWidth, Math.Max(0, finalSize.Height - hHeight)));
        _hScrollBar.Arrange(new Rect(0, Math.Max(0, finalSize.Height - hHeight), Math.Max(0, finalSize.Width - vWidth), hHeight));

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

    protected override void OnRender(DrawingContext drawingContext)
    {
        base.OnRender(drawingContext);
        ArgumentNullException.ThrowIfNull(drawingContext);

        double width = ActualWidth;
        double height = ActualHeight;
        if (width <= 0 || height <= 0) return;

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
                string val = col.GetFormattedValue(r);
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
            Worksheet.Selection.SetRange(new CellRange(0, 0, Math.Max(0, Worksheet.RowCount - 1), Math.Max(0, Worksheet.ColumnCount - 1)));
            InvalidateVisual();
            e.Handled = true;
            return;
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
