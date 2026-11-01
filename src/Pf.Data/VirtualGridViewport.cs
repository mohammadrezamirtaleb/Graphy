using System;
using System.Collections.Generic;

namespace Pf.Data;

public readonly record struct ViewportCell(int Row, int Column, double Left, double Top, double Width, double Height);

/// <summary>
/// Virtualization engine for worksheets containing millions of rows.
/// Computes visible cell ranges and renders viewport frames in microseconds.
/// </summary>
public class VirtualGridViewport
{
    public double RowHeight { get; set; } = 24.0;
    public double ColumnWidth { get; set; } = 80.0;
    public double HeaderRowHeight { get; set; } = 28.0;
    public double RowHeaderWidth { get; set; } = 50.0;

    public static (int StartIndex, int EndIndex) CalculateVisibleRange(
        double scrollOffset,
        double viewportSize,
        double itemSize,
        int totalItems)
    {
        if (totalItems <= 0 || itemSize <= 0) return (0, 0);

        int start = (int)(scrollOffset / itemSize);
        if (start < 0) start = 0;
        if (start >= totalItems) start = totalItems - 1;

        int count = (int)Math.Ceiling(viewportSize / itemSize) + 2; // +2 for buffer
        int end = Math.Min(totalItems - 1, start + count);

        return (start, end);
    }

    public void QueryViewportCells(
        double scrollX,
        double scrollY,
        double viewportWidth,
        double viewportHeight,
        int totalRows,
        int totalCols,
        Action<int, int> onCellVisible)
    {
        ArgumentNullException.ThrowIfNull(onCellVisible);

        var (startRow, endRow) = CalculateVisibleRange(scrollY, viewportHeight, RowHeight, totalRows);
        var (startCol, endCol) = CalculateVisibleRange(scrollX, viewportWidth, ColumnWidth, totalCols);

        for (int r = startRow; r <= endRow; r++)
        {
            for (int c = startCol; c <= endCol; c++)
            {
                onCellVisible(r, c);
            }
        }
    }
}
