namespace Dino2.Core.TwoStroke;

/// <summary>
/// Empirical global Wiebe correlation reported for two small crankcase-scavenged
/// SI two-strokes. It is a research model, not a universal combustion law.
/// </summary>
public sealed record Galindo2011CombustionEstimate(double DurationDeg, double WiebeExponent,
    double DensityAtSparkKgM3, double MeanPistonSpeedMPerS, double ResidualFraction,
    IReadOnlyList<string> Warnings);

public static class Galindo2011Combustion
{
    public const string Reference = "Galindo, Climent, Plá & Jiménez (2011), Applied Thermal Engineering 31, 1190–1199, Eq. (14), doi:10.1016/j.applthermaleng.2010.12.020";

    public static Galindo2011CombustionEstimate Estimate(double densityAtSparkKgM3,
        double meanPistonSpeedMPerS, double sparkAdvanceDeg, double residualFraction)
    {
        if (!double.IsFinite(densityAtSparkKgM3) || densityAtSparkKgM3 <= 0)
            throw new ArgumentOutOfRangeException(nameof(densityAtSparkKgM3), "La densidad al encendido debe ser finita y positiva.");
        if (!double.IsFinite(meanPistonSpeedMPerS) || meanPistonSpeedMPerS <= 0)
            throw new ArgumentOutOfRangeException(nameof(meanPistonSpeedMPerS), "La velocidad media del pistón debe ser finita y positiva.");
        if (!double.IsFinite(sparkAdvanceDeg) || !double.IsFinite(residualFraction) || residualFraction < 0)
            throw new ArgumentOutOfRangeException(nameof(residualFraction), "Avance y fracción residual deben ser finitos; el residuo no puede ser negativo.");

        double residualDenominator = 1 - 2.06 * residualFraction;
        if (residualDenominator <= 0)
            throw new Dino2.Core.FourStroke.ModelDomainException(
                $"Correlación Galindo 2011 fuera de dominio: x_r={residualFraction:G5}; requiere 1 - 2,06 x_r > 0.");

        // Eq. (14). The paper specifies rho in kg/m³, cm in m/s and spark advance
        // in degrees BTDC; the fitted constants therefore retain those units.
        double duration = 97 * Math.Pow(1 / densityAtSparkKgM3, .8) *
            (1 - Math.Pow(1 / meanPistonSpeedMPerS, .34)) *
            Math.Pow(1 / residualDenominator, .46) *
            (.0004 * sparkAdvanceDeg * sparkAdvanceDeg - .024 * sparkAdvanceDeg + 1);
        double exponent = 1.37 * Math.Pow(1 / meanPistonSpeedMPerS, .25) *
            Math.Pow(1 / (1 + sparkAdvanceDeg), .48) * (1 + 6.3 * residualFraction);
        if (!double.IsFinite(duration) || duration <= 0 || !double.IsFinite(exponent) || exponent <= 0)
            throw new Dino2.Core.FourStroke.ModelDomainException(
                $"Correlación Galindo 2011 produjo duración o forma Wiebe no física (Δα={duration:G5}°, m={exponent:G5}).");

        var warnings = new List<string>();
        if (duration is < 5 or > 120)
            warnings.Add($"La correlación Galindo 2011 produjo {duration:G5}° fuera de la banda orientativa 5–120°.");
        if (sparkAdvanceDeg <= -1)
            warnings.Add("El avance está fuera del dominio algebraico útil de la correlación global.");
        return new(duration, exponent, densityAtSparkKgM3, meanPistonSpeedMPerS, residualFraction, warnings);
    }
}
