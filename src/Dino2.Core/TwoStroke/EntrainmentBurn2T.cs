using Dino2.Core.FourStroke;
using Dino2.Core.Thermochemistry;

namespace Dino2.Core.TwoStroke;

/// <summary>Correlación de velocidad laminar empleada por el modelo de entrainment.</summary>
public enum LaminarCorrelation { MetghalchiKeckIsoOctane, RhodesKeckGasoline }

/// <summary>
/// Resultado del banco con historia de masa incorporada y quemada.
/// La equivalencia histórica a Wiebe se conserva en la API como valor no disponible.
/// </summary>
public sealed record EntrainmentBurnEstimate(double Ca10Deg, double Ca50Deg, double Ca90Deg,
    double EquivalentWiebeDurationDeg, double EquivalentWiebeExponent, double LaminarSpeedAtSocMPerS,
    double TurbulentSpeedMPerS, bool WithinPracticalRange, IReadOnlyList<string> Avisos,
    IReadOnlyList<double> BurnedFractionByAngle, double FirstAngleDeg, double AngleStepDeg)
{
    public required IReadOnlyList<double> EntrainedFractionByAngle { get; init; }
    public double LastAngleDeg => FirstAngleDeg + (BurnedFractionByAngle.Count - 1) * AngleStepDeg;
    public double BurnedFractionAtLastAngle => BurnedFractionByAngle[^1];
}

/// <summary>
/// Banco desacoplado de Blizard–Keck. La masa incorporada crece con el
/// flujo del frente y la masa pendiente se consume en el tiempo λ/S_L.
/// El estado no quemado sigue una trayectoria motorizada isentrópica.
/// La llama hemisférica se evalúa hasta tocar la primera pared de una
/// cámara de disco equivalente, o hasta salir del dominio de la correlación.
/// </summary>
public static class EntrainmentBurn2T
{
    /// <summary>Velocidad laminar [m/s] con dominio declarado (lanza fuera del dominio algebraico).</summary>
    public static double LaminarSpeed(LaminarCorrelation correlation, double temperatureK, double pressurePa,
        double phi, double residualFraction)
    {
        if (!double.IsFinite(temperatureK + pressurePa + phi + residualFraction) || temperatureK <= 0 || pressurePa <= 0)
            throw new ArgumentException("Estado no físico para velocidad laminar.");
        return correlation switch
        {
            LaminarCorrelation.MetghalchiKeckIsoOctane =>
                ConditionedBurn.LaminarSpeed(temperatureK, pressurePa, phi, residualFraction),
            LaminarCorrelation.RhodesKeckGasoline => RhodesGasoline(temperatureK, pressurePa, phi, residualFraction),
            _ => throw new ArgumentOutOfRangeException(nameof(correlation))
        };
    }

    private static double RhodesGasoline(double temperatureK, double pressurePa, double phi, double residual)
    {
        if (phi < .5 || phi > 1.8 || residual is < 0 or > .4)
            throw new ArgumentException("Rhodes–Keck gasolina: φ 0,5–1,8 y residuo 0–0,4.");
        double reference = .305 - .549 * (phi - 1.21) * (phi - 1.21);
        if (reference <= 0) throw new ArgumentException("Rhodes–Keck: φ fuera del rango de llama en la referencia.");
        double alpha = 2.4 - .271 * Math.Pow(phi, 3.51);
        double beta = -.357 + .14 * Math.Pow(phi, 2.77);
        return reference * Math.Pow(temperatureK / 298, alpha) * Math.Pow(pressurePa / 101325, beta) * (1 - 2.06 * residual);
    }

    public static EntrainmentBurnEstimate Estimate(CylinderGeometry geometry, int rpm, double socAngleDeg,
        double temperatureAtSocK, double pressureAtSocPa, double phi, double residualFraction,
        double trappedMassKg, double gasConstantUnburned, double gammaUnburned, TwoStrokeEntrainmentCombustion options,
        LaminarCorrelation correlation = LaminarCorrelation.MetghalchiKeckIsoOctane, double? endAngleDeg = null)
    {
        options.Validate();
        if (rpm <= 0 || !(trappedMassKg > 0 && gasConstantUnburned > 0 && gammaUnburned > 1) ||
            !double.IsFinite(trappedMassKg + gasConstantUnburned + gammaUnburned + socAngleDeg))
            throw new ArgumentException("El banco entrainment requiere masa, régimen y estado no quemado admisibles.");
        double end = endAngleDeg ?? 180 + 360 * (Math.Floor((socAngleDeg - 180) / 360) + 1);
        if (!double.IsFinite(end) || end <= socAngleDeg || end - socAngleDeg > 360)
            throw new ArgumentException("La ventana entrainment debe terminar dentro de la revolución posterior a SOC.");
        // Rhodes–Keck se conserva como correlación algebraica histórica. Para
        // este banco solo se habilita el dominio de iso-octano ya auditado.
        var avisos = new List<string>();
        int steps = (int)Math.Ceiling((end - socAngleDeg) / .25);
        double stepDeg = (end - socAngleDeg) / steps;
        double dt = stepDeg / (6.0 * rpm);
        double meanSpeed = 2 * geometry.StrokeM * rpm / 60.0;
        double uPrime = options.TurbulenceCoefficient * meanSpeed;
        double lambda = options.IntegralScaleFractionOfBore * geometry.BoreM;
        double volumeSoc = SliderCrank.At(geometry, socAngleDeg).VolumeM3;
        double pistonArea = Math.PI * geometry.BoreM * geometry.BoreM / 4;
        var incorporated = new List<double>();
        var fractions = new List<double>();
        double entrained = 0, burned = 0, slSoc = double.NaN;
        bool inDomain = true;
        for (int step = 0; step <= steps; step++)
        {
            double angle = socAngleDeg + step * stepDeg;
            double volume = SliderCrank.At(geometry, angle).VolumeM3;
            double pressure = pressureAtSocPa * Math.Pow(volumeSoc / volume, gammaUnburned);
            double temperature = temperatureAtSocK * Math.Pow(volumeSoc / volume, gammaUnburned - 1);
            if (correlation != LaminarCorrelation.MetghalchiKeckIsoOctane ||
                !ConditionedBurn.IsWithinPracticalRange(temperature, pressure, phi, residualFraction))
            {
                if (step == 0) { incorporated.Add(0); fractions.Add(0); }
                avisos.Add($"FUERA DE DOMINIO laminar a {angle:G6}° (T={temperature:G6} K, p={pressure:G6} Pa, φ={phi:G6}, residuo={residualFraction:G6}).");
                inDomain = false;
                break;
            }
            double rho = pressure / (gasConstantUnburned * temperature);
            double sl = LaminarSpeed(correlation, temperature, pressure, phi, residualFraction);
            if (step == 0) slSoc = sl;
            incorporated.Add(entrained / trappedMassKg);
            fractions.Add(burned / trappedMassKg);
            if (step == steps) break;

            // El núcleo geométrico tiene radio de 1 mm. No se precarga masa quemada.
            double radius = Math.Max(.001, Math.Cbrt(3 * (entrained / rho) / (2 * Math.PI)));
            if (radius >= Math.Min(geometry.BoreM / 2, volume / pistonArea))
            {
                avisos.Add($"Frente en la primera pared a {angle:G6}°. La propagación posterior requiere geometría y cierre de pared.");
                inDomain = false;
                break;
            }
            double area = 2 * Math.PI * radius * radius;
            double nextEntrained = Math.Min(trappedMassKg, entrained + rho * area * (sl + uPrime) * dt);
            // Integración exacta de dMb/dt=(Me-Mb)/τ con Me lineal en este paso.
            double x = sl * dt / lambda;
            double consumed = x < 1e-4 ? x * (1 - x * (.5 - x / 6)) : 1 - Math.Exp(-x);
            double newlyConsumed = x < 1e-4 ? x * (.5 - x * (1.0 / 6 - x / 24)) : 1 - consumed / x;
            burned += (entrained - burned) * consumed + (nextEntrained - entrained) * newlyConsumed;
            entrained = nextEntrained;
        }

        double AngleOf(double fraction)
        {
            for (int i = 1; i < fractions.Count; i++)
                if (fractions[i] >= fraction)
                    return socAngleDeg + (i - 1 + (fraction - fractions[i - 1]) /
                        (fractions[i] - fractions[i - 1])) * stepDeg;
            return double.NaN;
        }

        double ca10 = AngleOf(.1), ca50 = AngleOf(.5), ca90 = AngleOf(.9);
        if (!double.IsFinite(ca90))
            avisos.Add("CA90 no alcanzado en la parte admisible de la ventana. Se conserva la fracción realmente calculada.");
        return new(ca10, ca50, ca90, double.NaN, double.NaN, slSoc, slSoc + uPrime, inDomain, avisos,
            fractions, socAngleDeg, stepDeg) { EntrainedFractionByAngle = incorporated };
    }
}
