using System.Numerics;
using Pf.Analysis;

namespace Pf.UnitTests;

public sealed class SignalProcessingTests
{
    [Fact]
    public void Derivative_IsExactForQuadraticOnUnequalGrid()
    {
        double[] x = [0, 0.5, 2, 4];
        var actual = SignalProcessing.Differentiate(x, x.Select(value => value * value).ToArray());
        for (int i = 0; i < x.Length; i++) Assert.Equal(2 * x[i], actual[i], 12);
        Assert.Equal([0.0, 0.125, 2.0, 8.0], SignalProcessing.Integrate(x, x));
    }

    [Fact]
    public void Interpolation_DoesNotExtrapolate()
    {
        var values = SignalProcessing.Interpolate([0, 2, 5], [1, 5, 11], [-1, 0, 1, 3, 5, 6]);
        Assert.True(double.IsNaN(values[0]));
        Assert.Equal([1.0, 3, 7, 11], values[1..5]);
        Assert.True(double.IsNaN(values[^1]));
    }

    [Fact]
    public void Smoothing_HandlesEdgesMissingValuesAndSpikes()
    {
        Assert.Equal([1.5, 1.5, 3.0, 4.5, 4.5], SignalProcessing.MovingAverage([1, 2, double.NaN, 4, 5], 3));
        Assert.Equal([1.0, 1, 1, 1, 1], SignalProcessing.MedianFilter([1, 1, 100, 1, 1], 3));
        Assert.Equal([3.0, 10, 8], SignalProcessing.Convolve([1, 2], [3, 4]));
        Assert.Equal([1, 3], SignalProcessing.FindPeaks([0, 2, 0, 3, 0], 1));
    }

    [Theory]
    [InlineData(2)]
    [InlineData(8)]
    [InlineData(1024)]
    public void Fft_RoundTripsAndPreservesParsevalEnergy(int count)
    {
        var original = Enumerable.Range(0, count).Select(i => new Complex(Math.Sin(2 * Math.PI * i / count), 0)).ToArray();
        var data = (Complex[])original.Clone();
        SignalProcessing.FourierTransform(data);
        double energy = data.Sum(value => value.Magnitude * value.Magnitude) / count;
        Assert.Equal(original.Sum(value => value.Magnitude * value.Magnitude), energy, 8);
        SignalProcessing.FourierTransform(data, true);
        for (int i = 0; i < count; i++) Assert.True((data[i] - original[i]).Magnitude < 1e-10);
    }

    [Fact]
    public void InvalidCoordinatesAndWindows_FailExplicitly()
    {
        Assert.Throws<ArgumentException>(() => SignalProcessing.Differentiate([1, 1], [2, 3]));
        Assert.Throws<ArgumentOutOfRangeException>(() => SignalProcessing.MovingAverage([1, 2], 2));
        Assert.Throws<ArgumentException>(() => SignalProcessing.FourierTransform(new Complex[3]));
    }
}
