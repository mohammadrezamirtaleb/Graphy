using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Pf.Plot;

public enum BreakStyle
{
    DiagonalLines,
    StraightGap,
    None
}

public class AxisBreak
{
    public bool IsEnabled { get; set; } = true;
    public double Start { get; set; }
    public double End { get; set; }
    public float BreakPositionRatio { get; set; } = 0.5f;
    public BreakStyle Style { get; set; } = BreakStyle.DiagonalLines;
    public float GapPixels { get; set; } = 12f;

    public AxisBreak(double start, double end, float breakPositionRatio = 0.5f)
    {
        if (end <= start)
        {
            throw new ArgumentException("Break End must be greater than Start.", nameof(end));
        }

        Start = start;
        End = end;
        BreakPositionRatio = Math.Clamp(breakPositionRatio, 0.1f, 0.9f);
    }
}

public class BrokenScale : ScaleBase
{
    public IScale BaseScale { get; }
    public AxisBreak Break { get; }

    public override ScaleType Type => BaseScale.Type;

    public BrokenScale(IScale baseScale, AxisBreak axisBreak)
        : base(baseScale?.Min ?? 0.0, baseScale?.Max ?? 1.0)
    {
        BaseScale = baseScale ?? throw new ArgumentNullException(nameof(baseScale));
        Break = axisBreak ?? throw new ArgumentNullException(nameof(axisBreak));
        IsInverted = baseScale.IsInverted;
    }

    public override double Transform(double dataValue)
    {
        if (dataValue <= Break.Start)
        {
            double baseNorm = BaseScale.Transform(dataValue);
            double breakStartNorm = BaseScale.Transform(Break.Start);
            double ratio = breakStartNorm > 1e-12 ? baseNorm / breakStartNorm : 0.0;
            return ApplyInversion(ratio * Break.BreakPositionRatio);
        }
        else if (dataValue >= Break.End)
        {
            double baseNorm = BaseScale.Transform(dataValue);
            double breakEndNorm = BaseScale.Transform(Break.End);
            double denom = 1.0 - breakEndNorm;
            double ratio = denom > 1e-12 ? (baseNorm - breakEndNorm) / denom : 0.0;
            return ApplyInversion(Break.BreakPositionRatio + (ratio * (1.0 - Break.BreakPositionRatio)));
        }
        else
        {
            return ApplyInversion(Break.BreakPositionRatio);
        }
    }

    public override double InverseTransform(double normalizedValue)
    {
        double norm = RemoveInversion(normalizedValue);
        if (norm <= Break.BreakPositionRatio)
        {
            double ratio = Break.BreakPositionRatio > 1e-12 ? norm / Break.BreakPositionRatio : 0.0;
            double breakStartNorm = BaseScale.Transform(Break.Start);
            return BaseScale.InverseTransform(ratio * breakStartNorm);
        }
        else
        {
            double denom = 1.0 - Break.BreakPositionRatio;
            double ratio = denom > 1e-12 ? (norm - Break.BreakPositionRatio) / denom : 0.0;
            double breakEndNorm = BaseScale.Transform(Break.End);
            return BaseScale.InverseTransform(breakEndNorm + (ratio * (1.0 - breakEndNorm)));
        }
    }

    public override IReadOnlyList<Tick> GenerateMajorTicks(int targetCount)
    {
        int seg1Count = Math.Max(2, (int)Math.Round(targetCount * Break.BreakPositionRatio));
        int seg2Count = Math.Max(2, targetCount - seg1Count);

        var seg1Scale = new LinearScale(BaseScale.Min, Break.Start);
        var seg2Scale = new LinearScale(Break.End, BaseScale.Max);

        var ticks1 = seg1Scale.GenerateMajorTicks(seg1Count);
        var ticks2 = seg2Scale.GenerateMajorTicks(seg2Count);

        var result = new List<Tick>();
        result.AddRange(ticks1.Where(t => t.Value <= Break.Start));
        result.AddRange(ticks2.Where(t => t.Value >= Break.End));
        return result;
    }

    public override IReadOnlyList<Tick> GenerateMinorTicks(IReadOnlyList<Tick> majorTicks)
    {
        ArgumentNullException.ThrowIfNull(majorTicks);

        var seg1Scale = new LinearScale(BaseScale.Min, Break.Start);
        var seg2Scale = new LinearScale(Break.End, BaseScale.Max);

        var m1 = majorTicks.Where(t => t.Value <= Break.Start).ToList();
        var m2 = majorTicks.Where(t => t.Value >= Break.End).ToList();

        var ticks1 = seg1Scale.GenerateMinorTicks(m1);
        var ticks2 = seg2Scale.GenerateMinorTicks(m2);

        var result = new List<Tick>();
        result.AddRange(ticks1.Where(t => t.Value <= Break.Start));
        result.AddRange(ticks2.Where(t => t.Value >= Break.End));
        return result;
    }
}
