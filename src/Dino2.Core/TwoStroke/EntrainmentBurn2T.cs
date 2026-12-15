using Dino2.Core.FourStroke;
using Dino2.Core.Thermochemistry;

namespace Dino2.Core.TwoStroke;

/// <summary>Correlación de velocidad laminar empleada por el modelo de entrainment.</summary>
public enum LaminarCorrelation { MetghalchiKeckIsoOctane, RhodesKeckGasoline }

/// <summary>
/// Resultado cuasidemensional: fracción quemada frente a ángulo y equivalencia
/// Wiebe (duración y exponente) que reproduce CA10/CA50/CA90, para acoplar con
/// la maquinaria Wiebe existente sin afirmar que la ley de quemado sea Wiebe.
/// </summary>
public sealed record EntrainmentBurnEstimate(double Ca10Deg, double Ca50Deg, double Ca90Deg,
    double EquivalentWiebeDurationDeg, double EquivalentWiebeExponent, double LaminarSpeedAtSocMPerS,
    double TurbulentSpeedMPerS, bool WithinPracticalRange, IReadOnlyList<string> Avisos,
    IReadOnlyList<double> BurnedFractionByAngle, double FirstAngleDeg, double AngleStepDeg);

/// <summary>
/// Modelo reducido de entrainment turbulento (Blizard–Keck, forma simplificada):
/// masa incorporada al frente `dm_e/dt = ρ_u·A_f·S_T` con llama hemisférica en
/// cámara de disco, y masa quemada `dm_b/dt = m_e/τ_b` con
/// `τ_b = λ/S_L` (quemado laminar de los remolinos incorporados).
/// `S_T = S_L + u'`, `u' = C_turb·c_m`. El gas no quemado sigue compresión
/// isentrópica sobre V(θ) para su densidad, pero `S_L` se evalúa a la
/// temperatura no quemada al encendido: la sobrepresión de la combustión
/// mantiene `T_u` alta en el motor real y aquí no se resuelve ese acoplamiento
/// de presión (limitación declarada; sin ella `S_L` colapsaría al descender el
/// pistón). EXPERIMENTAL: no predeterminado;
/// Wiebe sigue siendo la referencia. La velocidad laminar usa Metghalchi–Keck
/// (iso-octano, ya auditada) o Rhodes–Keck (gasolina: S_L0 = 30,5 −
/// 54,9(φ−1,21)² cm/s; α = 2,4 − 0,271·φ^3,51; β = −0,357 + 0,14·φ^2,77;
/// Rhodes &amp; Keck 1985, según ANSYS Forte Theory §7.4.2). Fuera del dominio
/// práctico (T 350–700 K en MK) se marca FUERA DE DOMINIO y se satura φ/residuo
/// solo para computar: en un 2T de competición el estado al encendido suele
/// quedar fuera y el resultado no es una predicción certificable.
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
        LaminarCorrelation correlation = LaminarCorrelation.RhodesKeckGasoline)
    {
        options.Validate();
        var avisos = new List<string>();
        double phiCalc = Math.Clamp(phi, correlation == LaminarCorrelation.RhodesKeckGasoline ? .5 : .8,
            correlation == LaminarCorrelation.RhodesKeckGasoline ? 1.8 : 1.5);
        double residualCalc = Math.Clamp(residualFraction, 0, correlation == LaminarCorrelation.RhodesKeckGasoline ? .4 : .2);
        bool inDomain = correlation == LaminarCorrelation.MetghalchiKeckIsoOctane
            ? ConditionedBurn.IsWithinPracticalRange(temperatureAtSocK, pressureAtSocPa, phi, residualFraction)
            : temperatureAtSocK is >= 350 and <= 900 && pressureAtSocPa is >= 101325 and <= 60 * 101325 &&
              phi is >= .6 and <= 1.5 && residualFraction is >= 0 and <= .3;
        if (!inDomain)
            avisos.Add($"FUERA DE DOMINIO de la correlación laminar (T={temperatureAtSocK:0} K, p={pressureAtSocPa/1e5:0.0} bar, φ={phi:0.00}, residuo={residualFraction:0.00}); entrainment experimental con φ/residuo saturados al borde.");
        double slSoc;
        try { slSoc = LaminarSpeed(correlation, temperatureAtSocK, pressureAtSocPa, phiCalc, residualCalc); }
        catch (ArgumentException)
        {
            slSoc = LaminarSpeed(correlation, Math.Clamp(temperatureAtSocK, 350, 900),
                Math.Clamp(pressureAtSocPa, 101325, 60 * 101325), phiCalc, residualCalc);
            avisos.Add("Estado fuera del dominio algebraico: S_L evaluada en el borde del dominio declarado.");
        }
        if (!(slSoc > 0)) throw new ArgumentException("Velocidad laminar no positiva.");
        double meanSpeed = 2 * geometry.StrokeM * rpm / 60.0;
        double uPrime = options.TurbulenceCoefficient * meanSpeed;
        double turbulentSpeed = slSoc + uPrime;
        double lambda = options.IntegralScaleFractionOfBore * geometry.BoreM;
        double volumeSoc = SliderCrank.At(geometry, socAngleDeg).VolumeM3;
        const double stepDeg = .25;
        var fractions = new List<double>();
        double entrained = 0, burned = 0;
        double AngleOf(double fraction)
        {
            for (int i = 0; i < fractions.Count; i++)
            {
                if (fractions[i] < fraction) continue;
                if (i == 0) return socAngleDeg;
                double f0 = fractions[i - 1], f1 = fractions[i];
                double w = f1 > f0 ? (fraction - f0) / (f1 - f0) : 0;
                return socAngleDeg + (i - 1 + w) * stepDeg;
            }
            return double.NaN;
        }
        for (int step = 0; step <= 1200; step++)
        {
            double angle = socAngleDeg + step * stepDeg;
            fractions.Add(Math.Clamp(burned / trappedMassKg, 0, 1));
            if (fractions[^1] >= .999) break;
            // Gas no quemado: compresión isentrópica sobre el volumen instantáneo.
            double volume = SliderCrank.At(geometry, angle).VolumeM3;
            double pressureU = pressureAtSocPa * Math.Pow(volumeSoc / volume, gammaUnburned);
            double temperatureU = temperatureAtSocK * Math.Pow(volumeSoc / volume, gammaUnburned - 1);
            double rhoU = pressureU / (gasConstantUnburned * temperatureU);
            double sl;
            try { sl = LaminarSpeed(correlation, temperatureAtSocK, pressureU, phiCalc, residualCalc); }
            catch (ArgumentException) { sl = slSoc; }
            if (!(sl > 0)) sl = slSoc;
            double sT = sl + uPrime;
            double entrainedVolume = rhoU > 0 ? entrained / rhoU : 0;
            double flameRadius = Math.Cbrt(3 * entrainedVolume / (2 * Math.PI));
            double flameArea = entrained > 0 ? 2 * Math.PI * flameRadius * flameRadius : Math.PI * flameRadius * flameRadius + 1e-9;
            double dt = stepDeg / (6.0 * rpm);
            double dEntrained = rhoU * flameArea * sT * dt;
            // Siembra del núcleo: primer paso con área semilla (radio de chispa ~1 mm).
            if (step == 0) dEntrained = rhoU * Math.PI * 1e-6 * sT * dt;
            double tauBurn = Math.Max(lambda / sl, 1e-6);
            double dBurned = entrained / tauBurn * dt;
            entrained = Math.Min(trappedMassKg, entrained + dEntrained);
            burned = Math.Min(entrained, burned + dBurned);
        }
        double ca10 = AngleOf(.1), ca50 = AngleOf(.5), ca90 = AngleOf(.9);
        if (!double.IsFinite(ca10 + ca50 + ca90))
            avisos.Add("El entrainment no alcanza CA90 en 300° tras el encendido; equivalencia Wiebe no disponible (se devuelve duración al último ángulo).");
        // Equivalencia Wiebe: exponente que reproduce CA50 dado CA10–CA90.
        double bestExponent = 2, bestError = double.PositiveInfinity, bestDuration = double.IsFinite(ca90 - ca10) ? ca90 - ca10 : 60;
        var law = new TwoStrokeWiebe(6.908, true);
        if (double.IsFinite(ca10 + ca50 + ca90) && ca90 > ca10)
        {
            for (double m = .3; m <= 5; m += .01)
            {
                double span = law.Phase(.9, m) - law.Phase(.1, m);
                double duration = (ca90 - ca10) / span;
                double predicted50 = ca10 + duration * (law.Phase(.5, m) - law.Phase(.1, m));
                double error = Math.Abs(predicted50 - ca50);
                if (error < bestError) { (bestError, bestExponent, bestDuration) = (error, m, duration); }
            }
            if (bestError > 3)
                avisos.Add($"La equivalencia Wiebe reproduce CA50 con error {bestError:0.0}° (>3°): la forma entrainment no es una Wiebe.");
        }
        return new(ca10, ca50, ca90, bestDuration, bestExponent, slSoc, turbulentSpeed, inDomain, avisos,
            fractions, socAngleDeg, stepDeg);
    }
}
