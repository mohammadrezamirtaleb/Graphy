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
}
