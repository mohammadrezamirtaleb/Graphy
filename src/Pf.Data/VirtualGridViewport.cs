using System;
using System.Collections.Generic;

namespace Pf.Data;

public readonly record struct ViewportCell(int Row, int Column, double Left, double Top, double Width, double Height);

public enum ViewportHitArea
{
    None,
    TopLeftCorner,
    ColumnHeader,
    RowHeader,
    DataCell
}

public readonly record struct ViewportHitTestResult(
    ViewportHitArea HitArea,
    int Row,
    int Column,
    int HeaderRowIndex = -1);

/// <summary>
/// Virtualization engine for worksheets containing millions of rows.
/// Computes visible cell ranges, hit tests, and renders viewport frames in microseconds.
/// </summary>
public class VirtualGridViewport
{
    public double RowHeight { get; set; } = 24.0;
    public double ColumnWidth { get; set; } = 80.0;
    public double HeaderRowHeight { get; set; } = 28.0;
    public double RowHeaderWidth { get; set; } = 50.0;

    public static int GetHeaderRowCount(int userParamCount = 0) => 5 + Math.Max(0, userParamCount);

    public double GetTotalHeaderHeight(int userParamCount = 0) => GetHeaderRowCount(userParamCount) * HeaderRowHeight;

    public ViewportHitTestResult HitTest(
        double x,
        double y,
        double scrollX,
        double scrollY,
        int totalRows,
        int totalCols,
        int userParamCount = 0)
    {
        double headerHeight = GetTotalHeaderHeight(userParamCount);

        if (x < RowHeaderWidth && y < headerHeight)
        {
            return new ViewportHitTestResult(ViewportHitArea.TopLeftCorner, -1, -1);
        }

        if (y < headerHeight)
        {
            int headerRowIndex = (int)(y / HeaderRowHeight);
            double relX = x - RowHeaderWidth + scrollX;
            int col = (int)(relX / ColumnWidth);
            if (col >= 0 && col < totalCols)
            {
                return new ViewportHitTestResult(ViewportHitArea.ColumnHeader, -1, col, headerRowIndex);
            }
            return new ViewportHitTestResult(ViewportHitArea.None, -1, -1);
        }

        if (x < RowHeaderWidth)
        {
            double relY = y - headerHeight + scrollY;
            int row = (int)(relY / RowHeight);
            if (row >= 0 && row < totalRows)
            {
                return new ViewportHitTestResult(ViewportHitArea.RowHeader, row, -1);
            }
            return new ViewportHitTestResult(ViewportHitArea.None, -1, -1);
        }

        double dataX = x - RowHeaderWidth + scrollX;
        double dataY = y - headerHeight + scrollY;
        int hitRow = (int)(dataY / RowHeight);
        int hitCol = (int)(dataX / ColumnWidth);

        if (hitRow >= 0 && hitRow < totalRows && hitCol >= 0 && hitCol < totalCols)
        {
            return new ViewportHitTestResult(ViewportHitArea.DataCell, hitRow, hitCol);
        }

        return new ViewportHitTestResult(ViewportHitArea.None, -1, -1);
    }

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
