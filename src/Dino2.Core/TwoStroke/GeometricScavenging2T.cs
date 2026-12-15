using Dino2.Core.FourStroke;

namespace Dino2.Core.TwoStroke;

/// <summary>Un chorro de transfer para el modelo geométrico de barrido: dónde entra y cuánto pesa.</summary>
public sealed record ScavengingJetInput(double AzimuthFromExhaustDeg, double EntryHeightFromTdcM,
    double AreaFraction, double ElevationDeg, double YawDeg)
{
    public void Validate()
    {
        if (!double.IsFinite(AzimuthFromExhaustDeg + EntryHeightFromTdcM + AreaFraction + ElevationDeg + YawDeg) ||
            AreaFraction <= 0 || EntryHeightFromTdcM < 0 || Math.Abs(ElevationDeg) > 90 || Math.Abs(YawDeg) > 180)
            throw new ArgumentException("Chorro de barrido geométrico inválido.");
    }
}

/// <summary>
/// Modelo experimental de barrido dependiente de la geometría (alternativa a
/// SCRE, no predeterminada). Por chorro: trayectoria desarrollada sobre la
/// camisa desde la entrada del transfer hasta el centro del escape,
/// penetración de Blair (campo cercano `u·t/2`, campo lejano
/// `C·t^½·(flujo de cantidad de movimiento/ρ)^¼`, C=3 por defecto del
/// <see cref="BlairJetReach"/> histórico) y acceso axial `cos(ángulo al escape)`.
/// Agregado por fracción de área: acceso medio `a` (fracción que desplaza) y
/// acceso directo `s` (fracción con componente directa al escape, que
/// cortocircuita). Con ambos se integra el banco isotermo de Blair con leyes
/// por tramos — desplazamiento constante `a` hasta agotar la capacidad de
/// desplazamiento `a·1` (volumen normalizado), cortocircuito constante `s` —
/// produciendo la curva SEv(SR) consumible como perfil personalizado. No hay
/// coeficientes ajustados a potencia: la incertidumbre se declara y se propaga
/// variando C. Validación experimental: pendiente (rig/CFD del cilindro).
/// </summary>
public static class GeometricScavenging2T
{
    /// <summary>Trayectoria desarrollada entrada→escape [m] sobre la camisa de radio bore/2.</summary>
    public static double JetPathLengthM(CylinderGeometry geometry, ScavengingJetInput jet, double exhaustMidHeightFromTdcM)
    {
        jet.Validate();
        double arc = geometry.BoreM / 2 * Math.Abs(jet.AzimuthFromExhaustDeg) * Math.PI / 180;
        double dy = exhaustMidHeightFromTdcM - jet.EntryHeightFromTdcM;
        return Math.Sqrt(arc * arc + dy * dy);
    }

    /// <summary>Acceso de un chorro ∈[0,1] con la ley de penetración de BlairJetReach.</summary>
    public static double JetAccess(double pathLengthM, double angleToExhaustDeg, double elapsedSeconds,
        double speedMps, double momentumFluxN, double ambientDensityKgM3, double penetrationCoefficient = 3)
    {
        if (!(pathLengthM > 0) || !double.IsFinite(pathLengthM + angleToExhaustDeg + elapsedSeconds + speedMps + momentumFluxN + ambientDensityKgM3) ||
            elapsedSeconds < 0 || ambientDensityKgM3 <= 0 || penetrationCoefficient <= 0)
            throw new ArgumentException("Acceso de chorro: trayectoria, estado o coeficiente inválidos.");
        double near = .5 * speedMps * elapsedSeconds;
        double far = penetrationCoefficient * Math.Sqrt(elapsedSeconds) * Math.Pow(Math.Max(momentumFluxN, 0) / ambientDensityKgM3, .25);
        double axial = Math.Max(0, Math.Cos(angleToExhaustDeg * Math.PI / 180));
        return Math.Clamp(axial * Math.Min(1, Math.Min(near, far) / pathLengthM), 0, 1);
    }

    /// <summary>Accesos agregados (desplazamiento y cortocircuito directo) ponderados por área.</summary>
    public static (double DisplacementAccess, double DirectShortCircuit) Aggregate(
        CylinderGeometry geometry, PistonPort exhaust, IReadOnlyList<ScavengingJetInput> jets,
        double elapsedSeconds, double speedMps, double momentumFluxPerAreaN, double ambientDensityKgM3,
        double penetrationCoefficient = 3)
    {
        if (jets is null || jets.Count == 0 || !(speedMps >= 0) || !(momentumFluxPerAreaN >= 0))
            throw new ArgumentException("Se requiere al menos un chorro y estado de chorro no negativo.");
        double exhaustMid = exhaust.RoofM + exhaust.HeightM / 2;
        double total = jets.Sum(j => j.AreaFraction);
        double displacement = 0, direct = 0;
        foreach (var jet in jets)
        {
            jet.Validate();
            double path = JetPathLengthM(geometry, jet, exhaustMid);
            double angle = Math.Abs(jet.AzimuthFromExhaustDeg) + Math.Abs(jet.YawDeg) * .5;
            double access = JetAccess(path, angle, elapsedSeconds, speedMps, momentumFluxPerAreaN * jet.AreaFraction / total,
                ambientDensityKgM3, penetrationCoefficient);
            double weight = jet.AreaFraction / total;
            displacement += weight * access;
            direct += weight * access * Math.Max(0, Math.Cos(jet.AzimuthFromExhaustDeg * Math.PI / 180));
        }
        return (Math.Clamp(displacement, 0, 1), Math.Clamp(direct * displacement, 0, displacement));
    }

    /// <summary>Curva SEv(SR) del banco isotermo con desplazamiento/cortocircuito geométricos constantes.</summary>
    public static IReadOnlyList<ScavengingCurvePoint> ScavengingEfficiencyCurve(
        double displacementAccess, double directShortCircuit, double maximumSr = 1.8, double step = .001)
    {
        if (displacementAccess is < 0 or > 1 || directShortCircuit is < 0 or > 1 ||
            directShortCircuit > displacementAccess || !(maximumSr > 0) || !(step > 0))
            throw new ArgumentException("Accesos geométricos inválidos para la curva de barrido.");
        var curve = new List<ScavengingCurvePoint> { new(0, 0) };
        double mixedVolume = 1, mixedFresh = 0, displaced = 0, sr = 0;
        while (sr < maximumSr - 1e-12)
        {
            double dsr = Math.Min(step, maximumSr - sr);
            double bypass = directShortCircuit * dsr;
            double remaining = dsr - bypass;
            double capacity = Math.Max(0, displacementAccess - displaced);
            double displacement = Math.Min(Math.Min(remaining, capacity), mixedVolume);
            double mixingInput = remaining - displacement;
            double donorPurity = mixedVolume > 0 ? mixedFresh / mixedVolume : 0;
            double freshFromMix = donorPurity * remaining;
            mixedVolume -= displacement;
            displaced += displacement;
            mixedFresh += mixingInput - freshFromMix;
            sr += dsr;
            curve.Add(new(sr, displaced + mixedFresh));
        }
        return curve;
    }

    /// <summary>Perfil personalizado listo para el solver, con procedencia e incertidumbre declaradas.</summary>
    public static TwoStrokeBlairProfile BuildProfile(string id, CylinderGeometry geometry, PistonPort exhaust,
        IReadOnlyList<ScavengingJetInput> jets, double elapsedSeconds, double speedMps,
        double momentumFluxPerAreaN, double ambientDensityKgM3, double standardUncertaintySe = .05,
        double penetrationCoefficient = 3)
    {
        var (access, direct) = Aggregate(geometry, exhaust, jets, elapsedSeconds, speedMps,
            momentumFluxPerAreaN, ambientDensityKgM3, penetrationCoefficient);
        var curve = ScavengingEfficiencyCurve(access, direct).ToArray();
        // La curva del solver exige incrementos SE ≤ ΔSR (pureza saliente ≤1):
        // con acceso parcial el desplazamiento+mezcla siempre refresca a lo sumo
        // lo entregado; se verifica y se rechaza si no (sin saturación silenciosa).
        for (int i = 1; i < curve.Length; i++)
            if (curve[i].Se - curve[i - 1].Se > curve[i].Sr - curve[i - 1].Sr + 1e-12)
                throw new ModelDomainException("La curva geométrica viola la pureza saliente ≤1 en el banco; revise accesos.");
        var profile = new TwoStrokeBlairProfile(id,
            new($"GeometricScavenging2T (acceso={access:0.000}, directo={direct:0.000}, C={penetrationCoefficient:0.0})",
                ScavengingEvidence.Derived, standardUncertaintySe,
                "Penetración de chorro de Blair + banco isotermo; hipótesis declarada, sin datos de rig del cilindro"),
            curve[^1].Sr, Curve: curve) { GeometricRouting = new(access, direct) };
        profile.Validate();
        return profile;
    }
}
