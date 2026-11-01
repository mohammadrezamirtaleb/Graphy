using System;
using System.Globalization;

namespace Pf.Data;

public readonly record struct SelectionSummaryStats(
    int Count,
    double Sum,
    double Mean,
    double Min,
    double Max,
    double StdDev)
{
    public static SelectionSummaryStats Empty => new(0, 0, 0, 0, 0, 0);

    public string ToStatusString()
    {
        if (Count == 0) return "Ready";
        if (Count == 1)
        {
            return string.Create(CultureInfo.InvariantCulture, $"Selected: 1 cell | Value: {Sum:G6}");
        }

        return string.Create(
            CultureInfo.InvariantCulture,
            $"Count: {Count} | Sum: {Sum:G6} | Mean: {Mean:G6} | Min: {Min:G6} | Max: {Max:G6} | StdDev: {StdDev:G6}");
    }
}

public static class WorksheetStatistics
{
    public static SelectionSummaryStats ComputeStats(Worksheet sheet, WorksheetSelection selection)
    {
        ArgumentNullException.ThrowIfNull(sheet);
        ArgumentNullException.ThrowIfNull(selection);

        if (selection.IsEmpty) return SelectionSummaryStats.Empty;

        int count = 0;
        double sum = 0.0;
        double min = double.PositiveInfinity;
        double max = double.NegativeInfinity;

        // Pass 1: count, sum, min, max
        foreach (var range in selection.Ranges)
        {
            int minR = range.MinRow;
            int maxR = Math.Min(range.MaxRow, sheet.RowCount - 1);
            int minC = range.MinColumn;
            int maxC = Math.Min(range.MaxColumn, sheet.ColumnCount - 1);

            for (int r = minR; r <= maxR; r++)
            {
                for (int c = minC; c <= maxC; c++)
                {
                    var col = sheet.Columns[c];
                    if (col.Mask.IsMasked(r)) continue;

                    if (col is NativeColumn<double> nd && r < nd.RowCount)
                    {
                        double val = nd[r];
                        if (!double.IsNaN(val))
                        {
                            count++;
                            sum += val;
                            if (val < min) min = val;
                            if (val > max) max = val;
                        }
                    }
                    else if (double.TryParse(col.GetFormattedValue(r), CultureInfo.InvariantCulture, out double parsedVal))
                    {
                        count++;
                        sum += parsedVal;
                        if (parsedVal < min) min = parsedVal;
                        if (parsedVal > max) max = parsedVal;
                    }
                }
            }
        }

        if (count == 0) return SelectionSummaryStats.Empty;

        double mean = sum / count;

        // Pass 2: variance & stddev
        double sumSqDiff = 0.0;
        if (count > 1)
        {
            foreach (var range in selection.Ranges)
            {
                int minR = range.MinRow;
                int maxR = Math.Min(range.MaxRow, sheet.RowCount - 1);
                int minC = range.MinColumn;
                int maxC = Math.Min(range.MaxColumn, sheet.ColumnCount - 1);

                for (int r = minR; r <= maxR; r++)
                {
                    for (int c = minC; c <= maxC; c++)
                    {
                        var col = sheet.Columns[c];
                        if (col.Mask.IsMasked(r)) continue;

                        if (col is NativeColumn<double> nd && r < nd.RowCount)
                        {
                            double val = nd[r];
                            if (!double.IsNaN(val))
                            {
                                double diff = val - mean;
                                sumSqDiff += diff * diff;
                            }
                        }
                    }
                }
            }
        }

        double stdDev = count > 1 ? Math.Sqrt(sumSqDiff / (count - 1)) : 0.0;

        return new SelectionSummaryStats(count, sum, mean, min, max, stdDev);
    }
}
