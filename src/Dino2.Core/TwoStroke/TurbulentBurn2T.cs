using Dino2.Core.FourStroke;
using Dino2.Core.Thermochemistry;

namespace Dino2.Core.TwoStroke;

/// <summary>Resultado del modelo reducido de combustión turbulenta.</summary>
public sealed record TurbulentBurnEstimate(double DurationDeg, double LaminarSpeedMps,
    double TurbulentSpeedMps, bool WithinPracticalRange, IReadOnlyList<string> Avisos);

/// <summary>
/// Modelo reducido 0D de duración de combustión para 2T (EXPERIMENTAL):
/// velocidad laminar de Metghalchi–Keck (iso-octano, ya implementada en
/// `ConditionedBurn`) más intensidad turbulenta proporcional a la velocidad
/// media del pistón, `S_T = S_L + C_turb·c_m`, y duración por recorrido de
/// llama `L_f/S_T` convertida a grados. No es el escalado 4T de duración de
/// referencia: aquí la duración se calcula del estado al encendido, sin
/// duración prescrita de referencia. El dominio práctico del ajuste MK es
/// 350–700 K, 1–50 atm, φ 0,8–1,5 (residuo solo con φ≈1); en 2T el estado al
/// SOC suele quedar fuera (T≈850–950 K, mezcla rica): el modelo lo flaggea
/// como FUERA DE DOMINIO y satura φ/residuo solo para no divergir, sin
/// presentarlo como válido. Wiebe sigue siendo la formulación predeterminada.
/// </summary>
public static class TurbulentBurn2T
{
    public static TurbulentBurnEstimate Estimate(CylinderGeometry g, int rpm,
        double temperatureK, double pressurePa, double phi, double residualFraction,
        TwoStrokeTurbulentCombustion options)
    {
        options.Validate();
        var avisos = new List<string>();
        bool inDomain = ConditionedBurn.IsWithinPracticalRange(temperatureK, pressurePa, phi, residualFraction);
        double phiCalc = Math.Clamp(phi, 0.8, 1.5);
        double resCalc = Math.Clamp(residualFraction, 0, 0.2);
        if (!inDomain)
            avisos.Add($"FUERA DE DOMINIO del ajuste laminar (T={temperatureK:0} K, p={pressurePa/1e5:0.0} bar, φ={phi:0.00}, residuo={residualFraction:0.00}); "
                       + "duración experimental, velocidad laminar saturada a φ/residuo de borde.");
        double su;
        try { su = ConditionedBurn.LaminarSpeed(temperatureK, pressurePa, phiCalc, resCalc); }
        catch (ArgumentException) { su = 0.4; avisos.Add("Estado fuera del dominio algebraico MK: S_L de reserva 0,4 m/s (experimental)."); }
        double cm = 2 * g.StrokeM * rpm / 60.0;
        double st = su + options.TurbulenceCoefficient * cm;
        if (st <= 0) throw new ArgumentException("Velocidad turbulenta no positiva.");
        double durationS = options.FlameLengthFraction * g.BoreM / st;
        double durationDeg = durationS * 6.0 * rpm;
        if (durationDeg < 5 || durationDeg > 120)
            avisos.Add($"Duración calculada {durationDeg:0}° fuera de la banda orientativa 5–120°.");
        return new(durationDeg, su, st, inDomain, avisos);
    }
}
