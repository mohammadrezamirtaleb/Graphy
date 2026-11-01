namespace Pf.Analysis;

/// <summary>Tail probabilities used by the analysis kernels.</summary>
internal static class Probability
{
    private static readonly double[] Lanczos =
        [676.5203681218851, -1259.1392167224028, 771.3234287776531, -176.6150291621406,
         12.507343278686905, -0.13857109526572012, 9.984369578019572e-6, 1.5056327351493116e-7];

    internal static double LogGamma(double value)
    {
        if (value < 0.5) return Math.Log(Math.PI) - Math.Log(Math.Sin(Math.PI * value)) - LogGamma(1 - value);
        double z = value - 1, sum = 0.99999999999980993;
        for (int i = 0; i < Lanczos.Length; i++) sum += Lanczos[i] / (z + i + 1);
        double t = z + 7.5;
        return 0.9189385332046727 + (z + 0.5) * Math.Log(t) - t + Math.Log(sum);
    }

    internal static double StudentTwoTail(double t, double degreesOfFreedom) =>
        Beta(degreesOfFreedom / (degreesOfFreedom + t * t), degreesOfFreedom / 2, 0.5);

    internal static double FSurvival(double f, double numeratorDf, double denominatorDf) =>
        Beta(denominatorDf / (denominatorDf + numeratorDf * f), denominatorDf / 2, numeratorDf / 2);

    internal static double NormalTwoTail(double z) => GammaQ(0.5, z * z / 2);
    internal static double ChiSquaredSurvival(double statistic, double df) => GammaQ(df / 2, statistic / 2);

    private static double GammaQ(double a, double x)
    {
        if (x <= 0) return 1;
        if (double.IsPositiveInfinity(x)) return 0;
        double factor = Math.Exp(a * Math.Log(x) - x - LogGamma(a));
        if (x < a + 1)
        {
            double sum = 1 / a, term = sum;
            for (int i = 1; i <= 10000; i++)
            {
                term *= x / (a + i); sum += term;
                if (Math.Abs(term) < Math.Abs(sum) * 1e-14) return Math.Clamp(1 - factor * sum, 0, 1);
            }
        }
        else
        {
            double b = x + 1 - a, c = 1e300, d = 1 / b, h = d;
            for (int i = 1; i <= 10000; i++)
            {
                double an = -i * (i - a); b += 2;
                d = an * d + b; if (Math.Abs(d) < 1e-300) d = 1e-300;
                c = b + an / c; if (Math.Abs(c) < 1e-300) c = 1e-300;
                d = 1 / d; double delta = d * c; h *= delta;
                if (Math.Abs(delta - 1) < 1e-14) return Math.Clamp(factor * h, 0, 1);
            }
        }
        throw new ArithmeticException("Gamma tail probability did not converge.");
    }

    private static double Beta(double x, double a, double b)
    {
        if (x <= 0) return 0;
        if (x >= 1) return 1;
        double factor = Math.Exp(LogGamma(a + b) - LogGamma(a) - LogGamma(b) + a * Math.Log(x) + b * Math.Log(1 - x));
        double result = x < (a + 1) / (a + b + 2)
            ? factor * BetaFraction(x, a, b) / a : 1 - factor * BetaFraction(1 - x, b, a) / b;
        return Math.Clamp(result, 0, 1);
    }

    private static double BetaFraction(double x, double a, double b)
    {
        const double tiny = 1e-300;
        double c = 1, d = 1 - (a + b) * x / (a + 1);
        if (Math.Abs(d) < tiny) d = tiny;
        d = 1 / d;
        double h = d;
        for (int m = 1; m <= 10000; m++)
        {
            double aa = m * (b - m) * x / ((a + 2 * m - 1) * (a + 2 * m));
            d = 1 + aa * d; if (Math.Abs(d) < tiny) d = tiny;
            c = 1 + aa / c; if (Math.Abs(c) < tiny) c = tiny;
            d = 1 / d; h *= d * c;
            aa = -(a + m) * (a + b + m) * x / ((a + 2 * m) * (a + 2 * m + 1));
            d = 1 + aa * d; if (Math.Abs(d) < tiny) d = tiny;
            c = 1 + aa / c; if (Math.Abs(c) < tiny) c = tiny;
            d = 1 / d;
            double delta = d * c;
            h *= delta;
            if (Math.Abs(delta - 1) < 3e-14) return h;
        }
        throw new ArithmeticException("Beta tail probability did not converge.");
    }
}
