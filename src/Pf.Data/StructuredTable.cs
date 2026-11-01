using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;

namespace Pf.Data;

public enum StructuredTableKind
{
    Standard,
    Column,
    Xy,
    Grouped,
    Contingency,
    Survival
}

/// <summary>
/// A group of raw replicate subcolumns (e.g. Replicate 1, 2, 3 for Treatment A)
/// with automatic computation of row-wise mean, SD, SEM, and 95% Confidence Intervals.
/// </summary>
public class ReplicateGroup
{
    public string GroupName { get; set; }
    [SuppressMessage("Design", "CA1002:Do not expose generic lists", Justification = "Mutable column collection for replicate grouping.")]
    public List<NativeColumn<double>> Columns { get; } = [];

    public ReplicateGroup(string groupName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(groupName);
        GroupName = groupName;
    }

    public int RowCount
    {
        get
        {
            int max = 0;
            foreach (var col in Columns) max = Math.Max(max, col.RowCount);
            return max;
        }
    }

    public (double Mean, double Sd, double Sem, double CiLower, double CiUpper) GetRowSummary(int rowIndex)
    {
        var values = new List<double>(Columns.Count);
        foreach (var col in Columns)
        {
            if (rowIndex < col.RowCount)
            {
                double v = col[rowIndex];
                if (!double.IsNaN(v) && !double.IsInfinity(v))
                {
                    values.Add(v);
                }
            }
        }

        if (values.Count == 0) return (double.NaN, double.NaN, double.NaN, double.NaN, double.NaN);
        if (values.Count == 1) return (values[0], 0.0, 0.0, values[0], values[0]);

        double sum = 0.0;
        foreach (double v in values) sum += v;
        double mean = sum / values.Count;

        double sumSq = 0.0;
        foreach (double v in values) sumSq += (v - mean) * (v - mean);
        double sd = Math.Sqrt(sumSq / (values.Count - 1));
        double sem = sd / Math.Sqrt(values.Count);

        // Approximate 95% CI critical t (for small n approx 2.0 to 2.5, standard t_0.975)
        double tCrit = values.Count switch
        {
            2 => 12.706,
            3 => 4.303,
            4 => 3.182,
            5 => 2.776,
            6 => 2.571,
            _ => 2.0 + (1.0 / (values.Count - 1))
        };

        double margin = tCrit * sem;
        return (mean, sd, sem, mean - margin, mean + margin);
    }
}

/// <summary>
/// Structured table metadata and replicate management for Life Sciences and experimental workflows.
/// </summary>
public class StructuredTable
{
    public Worksheet Worksheet { get; }
    public StructuredTableKind Kind { get; set; } = StructuredTableKind.Standard;
    [SuppressMessage("Design", "CA1002:Do not expose generic lists", Justification = "Mutable collection.")]
    public List<ReplicateGroup> ReplicateGroups { get; } = [];

    public StructuredTable(Worksheet worksheet, StructuredTableKind kind = StructuredTableKind.Standard)
    {
        ArgumentNullException.ThrowIfNull(worksheet);
        Worksheet = worksheet;
        Kind = kind;
    }

    public ReplicateGroup AddReplicateGroup(string groupName, params NativeColumn<double>[] columns)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(groupName);
        var group = new ReplicateGroup(groupName);
        if (columns != null)
        {
            foreach (var col in columns)
            {
                group.Columns.Add(col);
                if (!Worksheet.Columns.Contains(col))
                {
                    Worksheet.AddColumn(col);
                }
            }
        }
        ReplicateGroups.Add(group);
        return group;
    }
}
