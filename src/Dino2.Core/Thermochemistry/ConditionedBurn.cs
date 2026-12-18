using Dino2.Core.FourStroke;

namespace Dino2.Core.Thermochemistry;

public static class ConditionedBurn
{
    public static bool IsWithinMetghalchi1977IsooctaneRange(double temperature, double pressure,
        double phi, double residual) =>
        double.IsFinite(temperature) && temperature is >= 298 and <= 750 &&
        double.IsFinite(pressure) && pressure is >= .4 * 101325 and <= 40 * 101325 &&
        double.IsFinite(phi) && Math.Abs(phi - 1) <= 1e-10 &&
        double.IsFinite(residual) && residual is >= 0 and <= .2;

    /// <summary>
    /// Stoichiometric iso-octane/air fit from Metghalchi's MIT thesis, Tables 7/9.
    /// Residual parameters at measured fractions 0, 0.10 and 0.20 are linearly
    /// interpolated. This is a distinct correlation from the 1982 fit below.
    /// </summary>
    public static double Metghalchi1977IsooctaneSpeed(double temperature, double pressure,
        double phi, double residual)
    {
        if (!IsWithinMetghalchi1977IsooctaneRange(temperature, pressure, phi, residual))
            throw new ArgumentOutOfRangeException(nameof(temperature),
                "Metghalchi 1977 iso-octane fit requires 298–750 K, 0.4–40 atm, phi=1 and residual 0–0.2.");
        double[,] fit = { { .2700, 2.26, -.18 }, { .2371, 1.99, -.23 }, { .1850, 2.39, -.37 } };
        double position = residual * 10;
        int lower = Math.Min(1, (int)Math.Floor(position));
        double fraction = Math.Clamp(position - lower, 0, 1);
        double Interpolate(int column) => fit[lower, column] + fraction * (fit[lower + 1, column] - fit[lower, column]);
        double s0 = Interpolate(0), alpha = Interpolate(1), beta = Interpolate(2);
        return s0 * Math.Pow(temperature / 298, alpha) * Math.Pow(pressure / 101325, beta);
    }

    // Metghalchi & Keck 1982, equations 16-18, Table 3A, iso-octane.
    // Practical fit range identified in scientific audit AC-05: 350-700 K,
    // 1-50 atm; dilution data at phi=1. The algebraic reference at 298 K
    // and legacy normalization inputs are not evidence of validity there.
    public static bool IsWithinPracticalRange(double temperature, double pressure, double phi, double residual) =>
        double.IsFinite(temperature) && temperature is >= 350 and <= 700 &&
        double.IsFinite(pressure) && pressure is >= 101325 and <= 50 * 101325 &&
        double.IsFinite(phi) && phi >= .8 - 1e-10 && phi <= 1.5 + 1e-10 &&
        double.IsFinite(residual) && residual is >= 0 and <= .2 &&
        (residual == 0 || Math.Abs(phi - 1) <= 1e-10);

    public static bool UsesExtrapolation(ThermochemicalOptions settings, double temperature,
        double pressure, double phi, double residual) =>
        settings.BurnLaw == BurnLaw.ConditionScaledWiebe &&
        (!IsWithinPracticalRange(temperature, pressure, phi, residual) ||
         !IsWithinPracticalRange(settings.ReferenceTemperatureK, settings.ReferencePressurePa,
             settings.ReferenceEquivalenceRatio, settings.ReferenceResidualFraction));
    public static double LaminarSpeed(double temperature, double pressure, double phi, double residual)
    {
        if (!double.IsFinite(temperature + pressure + phi + residual) || temperature <= 0 || pressure <= 0 || phi < .8 || phi > 1.5 || residual < 0 || residual > .2)
            throw new ArgumentException("Velocidad laminar: phi 0.8–1.5, residuo 0–0.2 y estado finito positivo.");
        double reference = .2632 - .8472 * (phi - 1.13) * (phi - 1.13);
        return reference * Math.Pow(temperature / 298, 2.18 - .8 * (phi - 1)) *
            Math.Pow(pressure / 101325, -.16 + .22 * (phi - 1)) * (1 - 2.1 * residual);
    }
    public static double DurationSeconds(FourStrokeConfiguration c, int rpm, double temperature, double pressure, double residual)
    {
        var settings = c.Thermochemistry ?? throw new ArgumentException("Faltan opciones termoquímicas.");
        if (settings.BurnLaw == BurnLaw.PrescribedWiebe) return c.Combustion.DurationS;
        double phi = Math.Clamp(SpeciesThermodynamics.StoichiometricAfr / c.Combustion.AirFuelRatio, .8, 1);
        double reference = LaminarSpeed(settings.ReferenceTemperatureK, settings.ReferencePressurePa, settings.ReferenceEquivalenceRatio, settings.ReferenceResidualFraction) +
            settings.TurbulenceToPistonSpeed * settings.ReferenceMeanPistonSpeedMPerS;
        double speed = LaminarSpeed(temperature, pressure, phi, residual) +
            settings.TurbulenceToPistonSpeed * 2 * c.Geometry.StrokeM * rpm / 60;
        return c.Combustion.DurationS * c.Geometry.BoreM / settings.ReferenceBoreM * reference / speed;
    }
    public static double PhaseAtFraction(double fraction, double exponent) =>
        Math.Pow(-Math.Log(1 - fraction * (1 - Math.Exp(-6.908))) / 6.908, 1 / (exponent + 1));
}
