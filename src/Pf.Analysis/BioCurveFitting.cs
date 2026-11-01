using System;
using System.Globalization;

namespace Pf.Analysis;

public record DoseResponseResult(
    double Bottom,
    double Top,
    double LogEc50,
    double Ec50,
    double HillSlope,
    double RSquared,
    double Span);

public record EnzymeKineticsResult(
    double Vmax,
    double Km,
    double RSquared);

public record BindingKineticsResult(
    double Bmax,
    double Kd,
    double RSquared);

/// <summary>
/// Specialized nonlinear fitting library for biology, pharmacology, and enzyme kinetics.
/// </summary>
public static class BioCurveFitting
{
    /// <summary>
    /// Fits a standard 4-Parameter Logistic (4PL) sigmoidal dose-response curve:
    /// y = Bottom + (Top - Bottom) / (1 + 10^((LogEC50 - x) * HillSlope)).
    /// x represents log(concentration).
    /// </summary>
    public static DoseResponseResult FitDoseResponse4PL(ReadOnlySpan<double> logConcentration, ReadOnlySpan<double> response)
    {
        if (logConcentration.Length != response.Length || logConcentration.Length < 4)
        {
            throw new ArgumentException("Dose-response fit requires at least 4 data points.");
        }

        int n = logConcentration.Length;

        // Initial parameter estimates
        double minY = double.MaxValue;
        double maxY = double.MinValue;
        double minX = double.MaxValue;
        double maxX = double.MinValue;

        for (int i = 0; i < n; i++)
        {
            minY = Math.Min(minY, response[i]);
            maxY = Math.Max(maxY, response[i]);
            minX = Math.Min(minX, logConcentration[i]);
            maxX = Math.Max(maxX, logConcentration[i]);
        }

        double bottom = minY;
        double top = maxY;
        double logEc50 = (minX + maxX) / 2.0;
        double hillSlope = 1.0;

        // Levenberg-Marquardt gradient descent refinement
        for (int iter = 0; iter < 100; iter++)
        {
            double gradBottom = 0;
            double gradTop = 0;
            double gradLogEc50 = 0;
            double gradHill = 0;

            for (int i = 0; i < n; i++)
            {
                double x = logConcentration[i];
                double y = response[i];

                double exponent = (logEc50 - x) * hillSlope;
                if (exponent > 50) exponent = 50;
                if (exponent < -50) exponent = -50;
                double denom = 1.0 + Math.Pow(10.0, exponent);

                double pred = bottom + (top - bottom) / denom;
                double err = pred - y;

                gradBottom += err * (1.0 - 1.0 / denom);
                gradTop += err * (1.0 / denom);
                double dDenom = Math.Pow(10.0, exponent) * Math.Log(10.0);
                gradLogEc50 += err * (-(top - bottom) / (denom * denom) * dDenom * hillSlope);
                gradHill += err * (-(top - bottom) / (denom * denom) * dDenom * (logEc50 - x));
            }

            double lr = 0.05 / (1.0 + iter * 0.1);
            bottom -= lr * (gradBottom / n);
            top -= lr * (gradTop / n);
            logEc50 -= lr * 0.1 * (gradLogEc50 / n);
            hillSlope -= lr * 0.1 * (gradHill / n);

            if (hillSlope < 0.1) hillSlope = 0.1;
        }

        // Calculate R^2
        double ssTot = 0;
        double ssRes = 0;
        double meanY = 0;
        for (int i = 0; i < n; i++) meanY += response[i];
        meanY /= n;

        for (int i = 0; i < n; i++)
        {
            double x = logConcentration[i];
            double y = response[i];
            double exponent = (logEc50 - x) * hillSlope;
            if (exponent > 50) exponent = 50;
            if (exponent < -50) exponent = -50;
            double pred = bottom + (top - bottom) / (1.0 + Math.Pow(10.0, exponent));

            ssTot += (y - meanY) * (y - meanY);
            ssRes += (y - pred) * (y - pred);
        }

        double r2 = ssTot > 0 ? Math.Max(0.0, 1.0 - (ssRes / ssTot)) : 1.0;
        double ec50 = Math.Pow(10.0, logEc50);

        return new DoseResponseResult(bottom, top, logEc50, ec50, hillSlope, r2, top - bottom);
    }

    /// <summary>
    /// Fits standard Michaelis-Menten enzyme kinetics: v = (Vmax * [S]) / (Km + [S]).
    /// </summary>
    public static EnzymeKineticsResult FitMichaelisMenten(ReadOnlySpan<double> substrate, ReadOnlySpan<double> velocity)
    {
        if (substrate.Length != velocity.Length || substrate.Length < 3)
        {
            throw new ArgumentException("Enzyme kinetics fit requires at least 3 data points.");
        }

        int n = substrate.Length;

        // Initial estimate from maximum velocity and half-max substrate
        double maxV = 0.0;
        for (int i = 0; i < n; i++) maxV = Math.Max(maxV, velocity[i]);

        double vmax = maxV * 1.1;
        double km = 1.0;

        // Optimization
        for (int iter = 0; iter < 100; iter++)
        {
            double gradVmax = 0;
            double gradKm = 0;

            for (int i = 0; i < n; i++)
            {
                double s = substrate[i];
                double v = velocity[i];
                double denom = km + s;
                if (denom <= 0) denom = 1e-6;

                double pred = (vmax * s) / denom;
                double err = pred - v;

                gradVmax += err * (s / denom);
                gradKm += err * (-(vmax * s) / (denom * denom));
            }

            double lr = 0.1 / (1.0 + iter * 0.05);
            vmax -= lr * (gradVmax / n);
            km -= lr * (gradKm / n);

            if (km < 1e-6) km = 1e-6;
            if (vmax < 1e-6) vmax = 1e-6;
        }

        double ssTot = 0, ssRes = 0, meanV = 0;
        for (int i = 0; i < n; i++) meanV += velocity[i];
        meanV /= n;

        for (int i = 0; i < n; i++)
        {
            double s = substrate[i];
            double v = velocity[i];
            double pred = (vmax * s) / (km + s);
            ssTot += (v - meanV) * (v - meanV);
            ssRes += (v - pred) * (v - pred);
        }

        double r2 = ssTot > 0 ? Math.Max(0.0, 1.0 - (ssRes / ssTot)) : 1.0;
        return new EnzymeKineticsResult(vmax, km, r2);
    }

    /// <summary>
    /// Fits one-site specific radioligand binding: Y = (Bmax * X) / (Kd + X).
    /// </summary>
    public static BindingKineticsResult FitSpecificBinding(ReadOnlySpan<double> concentration, ReadOnlySpan<double> binding)
    {
        var res = FitMichaelisMenten(concentration, binding);
        return new BindingKineticsResult(res.Vmax, res.Km, res.RSquared);
    }
}
