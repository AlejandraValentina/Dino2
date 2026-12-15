namespace Dino2.Core.TwoStroke;

/// <summary>Resultado del indicador de riesgo de detonación sobre una historia de gas no quemado.</summary>
public sealed record KnockEstimate(double Integral, double? OnsetAngleDeg, double MinimumIgnitionDelayMs,
    IReadOnlyList<string> Avisos)
{
    /// <summary>Integral de Livengood–Wu acumulada: 1 ≈ autoencendido del gas no quemado según la correlación.</summary>
    public double IntegralToBurnEnd { get; init; }
}

/// <summary>
/// Indicador experimental de riesgo de detonación: integral de Livengood–Wu
/// `I = ∫ dt/τ(p,T)` sobre la historia del gas no quemado, con el tiempo de
/// inducción de Douaud–Eyzat
/// `τ = 0,01768·(ON/100)^3,402 · p[atm]^(−1,7) · exp(3800/T)` [s]
/// (Douaud &amp; Eyzat 1978; forma verificada en ANSYS Fluent/CFX Theory y en
/// literatura de knock). EXPERIMENTAL: calibración PRF ON 80–100 extrapolada a
/// gasolina comercial por el usuario; el número de octano declarado no es una
/// composición. `I &gt;= 1` antes del fin de combustión indica riesgo según la
/// correlación; `I &lt; 1` **no** declara seguridad (incertidumbre de correlación,
/// de φ/residuo y del estado no quemado). No usar para declarar segura una
/// relación de compresión ni un avance.
/// </summary>
public static class KnockRisk2T
{
    /// <summary>Tiempo de inducción de Douaud–Eyzat [s] a presión absoluta [Pa] y temperatura [K].</summary>
    public static double IgnitionDelaySeconds(double pressurePa, double temperatureK, double octaneNumber)
    {
        if (!double.IsFinite(pressurePa + temperatureK + octaneNumber) || pressurePa <= 0 || temperatureK <= 0 || octaneNumber <= 0)
            throw new ArgumentException("Estado no físico para el tiempo de inducción.");
        double pressureAtm = pressurePa / 101325;
        return .01768 * Math.Pow(octaneNumber / 100, 3.402) * Math.Pow(pressureAtm, -1.7) * Math.Exp(3800 / temperatureK);
    }

    /// <summary>
    /// Integra sobre muestras `(ángulo°, p no quemada [Pa], T no quemada [K])`
    /// con ángulos estrictamente crecientes, a `rpm` constante, con trapecio en tiempo.
    /// </summary>
    public static KnockEstimate Integrate(IReadOnlyList<(double AngleDeg, double PressurePa, double TemperatureK)> unburned,
        int rpm, double octaneNumber)
    {
        if (unburned is null || unburned.Count < 2 || rpm <= 0)
            throw new ArgumentException("La historia de knock requiere ≥2 muestras y régimen positivo.");
        new TwoStrokeKnockOptions(octaneNumber).Validate();
        var avisos = new List<string>
        {
            $"Indicador Livengood–Wu/Douaud–Eyzat con ON declarado {octaneNumber:0}: ON es un parámetro de la correlación. No se infiere de RON, MON ni del grado comercial."
        };
        if (octaneNumber is < 80 or > 100)
            avisos.Add("ON fuera del intervalo PRF 80–100 de referencia. Resultado extrapolado.");
        double integral = 0, minTau = double.PositiveInfinity;
        double? onset = null;
        for (int i = 1; i < unburned.Count; i++)
        {
            var (a0, p0, t0) = unburned[i - 1];
            var (a1, p1, t1) = unburned[i];
            if (!double.IsFinite(a0) || !double.IsFinite(a1) || a1 <= a0)
                throw new ArgumentException("La historia de gas no quemado requiere ángulos finitos estrictamente crecientes.");
            double tau0 = IgnitionDelaySeconds(p0, t0, octaneNumber), tau1 = IgnitionDelaySeconds(p1, t1, octaneNumber);
            minTau = Math.Min(minTau, Math.Min(tau0, tau1));
            double dt = (a1 - a0) / (6.0 * rpm);
            double increment = .5 * (1 / tau0 + 1 / tau1) * dt;
            double before = integral;
            integral += increment;
            if (onset is null && before < 1 && integral >= 1)
            {
                // La interpolación lineal de 1/τ bajo el trapecio da una integral cuadrática.
                double r0 = dt / tau0, r1 = dt / tau1, remaining = 1 - before;
                double fraction = 2 * remaining / (r0 + Math.Sqrt(Math.Max(0, r0 * r0 + 2 * (r1 - r0) * remaining)));
                onset = a0 + (a1 - a0) * Math.Clamp(fraction, 0, 1);
            }
        }
        if (integral >= 1) avisos.Add($"Integral ≥1 ({integral:0.00}) antes del fin de la historia: riesgo de detonación según la correlación.");
        else avisos.Add($"Integral {integral:0.00} < 1 en esta historia: sin autoencendido predicho por la correlación; no es declaración de seguridad.");
        return new(integral, onset, minTau * 1000, avisos) { IntegralToBurnEnd = integral };
    }
}
