namespace Pf.Analysis;

/// <summary>Initial supported fit models, with parameter order documented explicitly.</summary>
public static class FitModels
{
    /// <summary>baseline + amplitude*exp(-0.5*((x-center)/sigma)^2). Sigma must be positive.</summary>
    public static double Gaussian(double x, ReadOnlySpan<double> p) => p[0] + p[1] * Math.Exp(-0.5 * Math.Pow((x - p[2]) / p[3], 2));
    /// <summary>baseline + amplitude/(1+((x-center)/halfWidth)^2). Half width must be positive.</summary>
    public static double Lorentzian(double x, ReadOnlySpan<double> p) => p[0] + p[1] / (1 + Math.Pow((x - p[2]) / p[3], 2));
    /// <summary>baseline + amplitude*exp(rate*x).</summary>
    public static double Exponential(double x, ReadOnlySpan<double> p) => p[0] + p[1] * Math.Exp(p[2] * x);
    /// <summary>bottom + (top-bottom)/(1+(EC50/x)^hill); requires x and EC50 positive.</summary>
    public static double Hill(double x, ReadOnlySpan<double> p) => p[0] + (p[1] - p[0]) / (1 + Math.Pow(p[2] / x, p[3]));
    /// <summary>capacity*(1-exp(-rate*x)), used by the NIST Misra1a reference.</summary>
    public static double Adsorption(double x, ReadOnlySpan<double> p) => p[0] * (1 - Math.Exp(-p[1] * x));

    /// <summary>Analytic derivatives of Gaussian in baseline/amplitude/center/sigma order.</summary>
    public static void GaussianGradient(double x, ReadOnlySpan<double> p, Span<double> d)
    {
        double z = (x - p[2]) / p[3], e = Math.Exp(-0.5 * z * z);
        d[0] = 1; d[1] = e; d[2] = p[1] * e * z / p[3]; d[3] = p[1] * e * z * z / p[3];
    }
    /// <summary>Analytic derivatives of Lorentzian in baseline/amplitude/center/half-width order.</summary>
    public static void LorentzianGradient(double x, ReadOnlySpan<double> p, Span<double> d)
    {
        double z = (x - p[2]) / p[3], denominator = 1 + z * z;
        d[0] = 1; d[1] = 1 / denominator;
        d[2] = 2 * p[1] * z / (p[3] * denominator * denominator); d[3] = d[2] * z;
    }
    /// <summary>Analytic derivatives of exponential in baseline/amplitude/rate order.</summary>
    public static void ExponentialGradient(double x, ReadOnlySpan<double> p, Span<double> d)
    {
        double e = Math.Exp(p[2] * x); d[0] = 1; d[1] = e; d[2] = p[1] * x * e;
    }
    /// <summary>Analytic derivatives of Hill in bottom/top/EC50/Hill-slope order.</summary>
    public static void HillGradient(double x, ReadOnlySpan<double> p, Span<double> d)
    {
        double q = Math.Pow(p[2] / x, p[3]), denominator = 1 + q;
        d[0] = q / denominator; d[1] = 1 / denominator;
        double common = -(p[1] - p[0]) * q / (denominator * denominator);
        d[2] = common * p[3] / p[2]; d[3] = common * Math.Log(p[2] / x);
    }
    /// <summary>Analytic derivatives of adsorption in capacity/rate order.</summary>
    public static void AdsorptionGradient(double x, ReadOnlySpan<double> p, Span<double> d)
    {
        double e = Math.Exp(-p[1] * x); d[0] = 1 - e; d[1] = p[0] * x * e;
    }
}
