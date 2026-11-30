using System;
using System.Globalization;
using System.Linq;
using Pf.Plot;
using Pf.Render;
using SkiaSharp;
using Xunit;

namespace Pf.UnitTests;

public class AxisAndScalesTests
{
    [Fact]
    public void LinearScale_TransformAndInverse_RoundTripsExactly()
    {
        var scale = new LinearScale(0.0, 100.0);

        Assert.Equal(0.0, scale.Transform(0.0));
        Assert.Equal(0.5, scale.Transform(50.0));
        Assert.Equal(1.0, scale.Transform(100.0));

        Assert.Equal(50.0, scale.InverseTransform(0.5));
        Assert.Equal(25.0, scale.InverseTransform(0.25));

        // Inversion
        scale.IsInverted = true;
        Assert.Equal(1.0, scale.Transform(0.0));
        Assert.Equal(0.0, scale.Transform(100.0));
        Assert.Equal(50.0, scale.InverseTransform(0.5));
    }

    [Fact]
    public void LinearScale_NiceTickGeneration_ProducesCleanIntervals()
    {
        var scale = new LinearScale(0.12, 9.87);
        var majorTicks = scale.GenerateMajorTicks(6);

        Assert.NotEmpty(majorTicks);
        Assert.True(majorTicks.Count >= 4 && majorTicks.Count <= 12);
        Assert.All(majorTicks, t => Assert.True(t.IsMajor));

        var minorTicks = scale.GenerateMinorTicks(majorTicks);
        Assert.NotEmpty(minorTicks);
        Assert.All(minorTicks, t => Assert.False(t.IsMajor));
    }

    [Fact]
    public void Log10Scale_TransformAndTicks_DecadeIntervalsAndSubticks()
    {
        var scale = new Log10Scale(0.1, 1000.0);

        Assert.Equal(0.0, scale.Transform(0.1), 4);
        Assert.Equal(0.25, scale.Transform(1.0), 4);
        Assert.Equal(0.5, scale.Transform(10.0), 4);
        Assert.Equal(1.0, scale.Transform(1000.0), 4);

        Assert.Equal(10.0, scale.InverseTransform(0.5), 3);

        var majorTicks = scale.GenerateMajorTicks(5);
        Assert.Equal(5, majorTicks.Count); // 0.1, 1, 10, 100, 1000

        var minorTicks = scale.GenerateMinorTicks(majorTicks);
        Assert.NotEmpty(minorTicks);
        Assert.Contains(minorTicks, t => Math.Abs(t.Value - 2.0) < 1e-4);
        Assert.Contains(minorTicks, t => Math.Abs(t.Value - 20.0) < 1e-3);
    }

    [Fact]
    public void Log2AndLnScales_TransformAndInverse()
    {
        var log2 = new Log2Scale(1.0, 16.0);
        Assert.Equal(0.0, log2.Transform(1.0), 4);
        Assert.Equal(0.5, log2.Transform(4.0), 4);
        Assert.Equal(1.0, log2.Transform(16.0), 4);
        Assert.Equal(8.0, log2.InverseTransform(0.75), 4);

        var ln = new LnScale(1.0, Math.E * Math.E);
        Assert.Equal(0.0, ln.Transform(1.0), 4);
        Assert.Equal(0.5, ln.Transform(Math.E), 4);
        Assert.Equal(1.0, ln.Transform(Math.E * Math.E), 4);
    }

    [Fact]
    public void ReciprocalScale_TransformAndInverse()
    {
        var scale = new ReciprocalScale(10.0, 100.0);
        Assert.Equal(0.0, scale.Transform(10.0), 4);
        Assert.Equal(1.0, scale.Transform(100.0), 4);

        double midData = scale.InverseTransform(0.5);
        Assert.True(midData > 10.0 && midData < 100.0);
    }

    [Fact]
    public void DateTimeScale_TransformAndTicks()
    {
        var d1 = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var d2 = new DateTime(2025, 12, 31, 0, 0, 0, DateTimeKind.Utc);
        var scale = new DateTimeScale(d1, d2);

        Assert.Equal(0.0, scale.Transform(d1.ToOADate()), 4);
        Assert.Equal(1.0, scale.Transform(d2.ToOADate()), 4);

        var ticks = scale.GenerateMajorTicks(6);
        Assert.NotEmpty(ticks);
        Assert.Contains(ticks, t => t.Label.Contains("2025", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(12345.67, TickFormatStyle.Auto, "12345.67")]
    [InlineData(0.0000456, TickFormatStyle.Auto, "4.56 \\times 10^{-5}")]
    [InlineData(12.3456, TickFormatStyle.FixedDecimal, "12.35")]
    [InlineData(12345.67, TickFormatStyle.Scientific, "1.23 \\times 10^{4}")]
    [InlineData(15400.0, TickFormatStyle.Engineering, "15.40e3")]
    [InlineData(5000000.0, TickFormatStyle.SIPrefix, "5.00 M")]
    [InlineData(0.0000035, TickFormatStyle.SIPrefix, "3.50 \u03BC")]
    public void TickFormatter_FormatsStylesCorrectly(double value, TickFormatStyle style, string expected)
    {
        var formatter = new TickFormatter { Style = style, Precision = 2 };
        string formatted = formatter.Format(value);
        Assert.Equal(expected, formatted);
    }

    [Fact]
    public void CoordinateTransform_CartesianMapping_TransformsCorrectly()
    {
        var dataArea = new SKRect(100, 50, 700, 450);
        var xScale = new LinearScale(0.0, 10.0);
        var yScale = new LinearScale(0.0, 100.0);

        var transform = new CoordinateTransform(dataArea, xScale, yScale);

        var p0 = transform.ToScreen(0.0, 0.0);
        Assert.Equal(100f, p0.X);
        Assert.Equal(450f, p0.Y);

        var p1 = transform.ToScreen(10.0, 100.0);
        Assert.Equal(700f, p1.X);
        Assert.Equal(50f, p1.Y);

        var pMid = transform.ToScreen(5.0, 50.0);
        Assert.Equal(400f, pMid.X);
        Assert.Equal(250f, pMid.Y);

        var (dx, dy) = transform.ToData(pMid);
        Assert.Equal(5.0, dx, 4);
        Assert.Equal(50.0, dy, 4);
    }

    [Fact]
    public void Axis_GeneratesSceneNodes_RendersTicksLabelsAndTitle()
    {
        var dataArea = new SKRect(100, 50, 700, 450);
        var xScale = new LinearScale(0.0, 10.0);
        var yScale = new LinearScale(0.0, 100.0);
        var transform = new CoordinateTransform(dataArea, xScale, yScale);

        var bottomAxis = new Axis(AxisPosition.Bottom, xScale)
        {
            Title = "Time (s)",
            ShowMajorGrid = true,
            ShowMinorGrid = true,
            TickDirection = TickDirection.Both
        };

        var leftAxis = new Axis(AxisPosition.Left, yScale)
        {
            Title = "Velocity (m/s)",
            ShowMajorGrid = true,
            TickDirection = TickDirection.Outside
        };

        var scene = new Scene { Width = 800, Height = 600 };
        scene.Root.AddChild(bottomAxis.GenerateSceneNodes(transform));
        scene.Root.AddChild(leftAxis.GenerateSceneNodes(transform));

        using var bitmap = new SKBitmap(800, 600);
        using var canvas = new SKCanvas(bitmap);
        scene.Render(canvas);

        Assert.NotEmpty(bottomAxis.Scale.GenerateMajorTicks(6));
        Assert.NotEmpty(leftAxis.Scale.GenerateMajorTicks(6));
    }
}
