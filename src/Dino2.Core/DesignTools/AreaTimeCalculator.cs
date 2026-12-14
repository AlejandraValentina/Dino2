using Dino2.Core.FourStroke;
using Dino2.Core.TwoStroke;

namespace Dino2.Core.DesignTools;

/// <summary>Resultado de la calculadora de áreas-tiempo para una lumbrera y un régimen.
/// Convenciones (docs 02 / Blair §6.1): ángulo en ° tras el PMS de encendido;
/// dt = dθ/(6·N) con N en rpm; área-tiempo [m²·s] = ∫A dt; área-ángulo [m²·°] =
/// ∫A dθ; específica [s/m] = área-tiempo / V_barrida (Blair §6.1.1, Ec. 6.1.9–13
/// del volumen 1996 según la revisión de la documentación del proyecto).
/// El área efectiva solo se presenta si el Cd es escalar conocido; con Cd
/// dependiente de presiones sería un valor indeterminado y aquí queda null.</summary>
public sealed record AreaTimeResult(
    string PortId, int Rpm, double AreaAngleM2Deg, double AreaTimeM2S,
    double SpecificTimeAreaSM, double? EffectiveAreaTimeM2S, double OpenDeg, double CloseDeg,
    double MaxAreaM2, IReadOnlyList<(double AngleDeg, double AreaM2)> Samples);

public static class AreaTimeCalculator
{
    public static AreaTimeResult Compute(CylinderGeometry g, PortDesign p, int rpm,
        double stepDeg = 0.25, bool cdConocido = true, double? blowdownEndDeg = null)
    {
        if (rpm <= 0) throw new ArgumentException("El régimen debe ser positivo.");
        var port = p.ToPistonPort().Port;
        var derived = PortDesigner.Evaluate(g, p);
        var samples = new List<(double, double)>();
        double areaAngle = 0, areaTime = 0;
        double evo = derived.OpeningDeg;
        for (double th = 0; th <= 360; th += stepDeg)
        {
            double a = PortDesigner.GeometricArea(g, p, th);
            samples.Add((th, a));
            if (th < 360)
            {
                double a2 = PortDesigner.GeometricArea(g, p, th + stepDeg);
                double am = (a + a2) / 2;
                areaAngle += am * stepDeg;
                // blowdown: solo contribuye escape entre EVO y TPO si se pide
                if (blowdownEndDeg is null || (th >= evo && th < blowdownEndDeg.Value))
                    areaTime += am * (stepDeg / (6.0 * rpm));
            }
        }
        double? eff = cdConocido ? areaTime * p.Cd : null;
        return new(p.Id, rpm, areaAngle, areaTime, areaTime / g.DisplacementM3, eff,
            derived.OpeningDeg, derived.ClosingDeg, derived.MaxGeometricAreaM2, samples);
    }

    /// <summary>Área-tiempo específica de blowdown (escape entre EVO y apertura de transfers).</summary>
    public static AreaTimeResult Blowdown(CylinderGeometry g, PortDesign exhaust, PortDesign transfer, int rpm, double stepDeg = 0.25) =>
        Compute(g, exhaust, rpm, stepDeg, blowdownEndDeg: DesignKinematics.OpeningAngleDeg(g, transfer.RoofM));

    /// <summary>Contraste analítico: lumbrera siempre abierta de área constante A0
    /// durante 360° → área-tiempo = A0·60/N. Se usa en las pruebas como caso cerrado.</summary>
    public static double AnalyticConstantAreaTime(double areaM2, int rpm) => areaM2 * 60.0 / rpm;
}
