using System.Text.Json.Serialization;

namespace Dino2.Core.TwoStroke;

/// <summary>Uniform rectangular cantilever leaf reduced to its first bending mode, normalized to unit tip motion.</summary>
public sealed record ReedLeaf(double LengthM, double WidthM, double ThicknessM, double DensityKgM3,
    double YoungModulusPa, double DampingRatio, double LimitM, double EffectivePressureAreaM2)
{
    public double SecondMomentM4 => WidthM * Math.Pow(ThicknessM, 3) / 12;
    public double TotalMassKg => DensityKgM3 * WidthM * ThicknessM * LengthM;
    // First-mode generalized mass for a uniform cantilever, with mode shape normalized to unity at its tip.
    public double ModalMassKg => .236 * TotalMassKg;
    public double TipStiffnessNPerM => 3 * YoungModulusPa * SecondMomentM4 / Math.Pow(LengthM, 3);
    public double ModalDampingNsPerM => 2 * DampingRatio * Math.Sqrt(ModalMassKg * TipStiffnessNPerM);
    public double NaturalFrequencyHz => Math.Sqrt(TipStiffnessNPerM / ModalMassKg) / (2 * Math.PI);
    /// <summary>Identical petals sharing the representative lift. Dynamics are per petal; gas work and stored energy total over all petals.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int PetalCount { get; init; } = 1;
    public double TotalPressureAreaM2 => EffectivePressureAreaM2 * PetalCount;
    public double StoredEnergyTotalJ(ReedState state) => PetalCount * ReedDynamics.StoredEnergy(this, state);

    /// <summary>Generalized pressure area of one petal for uniform differential pressure over a port strip,
    /// from the tip-normalized first cantilever mode: Aeff = width · ∫port φ(x) dx.</summary>
    public double ModalEffectivePressureAreaM2(double portStartM, double portLengthM, double portWidthM)
    {
        if (!(portStartM >= 0 && portLengthM > 0 && portWidthM > 0 &&
              portStartM + portLengthM <= LengthM * (1 + 1e-12)) ||
            !double.IsFinite(portStartM + portLengthM + portWidthM))
            throw new ArgumentOutOfRangeException(nameof(portStartM),
                "La franja de presión debe caber en la lámina con dimensiones positivas.");
        const double beta = 1.875104068711961;
        double sigma = (Math.Sinh(beta) - Math.Sin(beta)) / (Math.Cosh(beta) + Math.Cos(beta));
        double Shape(double xi) => ((Math.Cosh(beta * xi) - Math.Cos(beta * xi)) -
            sigma * (Math.Sinh(beta * xi) - Math.Sin(beta * xi))) / 2;
        double a = portStartM / LengthM, b = (portStartM + portLengthM) / LengthM;
        const int intervals = 2000;
        double h = (b - a) / intervals, sum = Shape(a) + Shape(b);
        for (int i = 1; i < intervals; i++)
            sum += (i % 2 == 0 ? 2 : 4) * Shape(a + i * h);
        return portWidthM * LengthM * h / 3 * sum;
    }

    public void Validate()
    {
        if (!(LengthM > 0 && WidthM > 0 && ThicknessM > 0 && DensityKgM3 > 0 && YoungModulusPa > 0 &&
              DampingRatio >= 0 && DampingRatio < 1 && LimitM > 0 && EffectivePressureAreaM2 > 0 &&
              PetalCount is >= 1 and <= 64) ||
            !double.IsFinite(NaturalFrequencyHz))
            throw new ArgumentException("Parámetros físicos inválidos para la lámina modal.");
    }
}

public readonly record struct ReedState(double LiftM, double VelocityMps);
public readonly record struct ReedImpact(ReedState State, double ImpulseNs, double EnergyLossJ);

/// <summary>Reduced, pressure-driven first-mode beam. Contact is perfectly inelastic at seat and stop.</summary>
public static class ReedDynamics
{
    /// <summary>Linear event bracket used to shorten one integrator trial; the shortened trial is reintegrated.</summary>
    public static double FirstContactFraction(ReedLeaf leaf, double initialLiftM, double trialLiftM)
    {
        double fraction = trialLiftM < 0 && trialLiftM < initialLiftM ?
            (0 - initialLiftM) / (trialLiftM - initialLiftM) :
            trialLiftM > leaf.LimitM && trialLiftM > initialLiftM ?
                (leaf.LimitM - initialLiftM) / (trialLiftM - initialLiftM) : 1;
        return fraction is >= 0 and < 1 ? fraction : 1;
    }

    /// <summary>Perfectly inelastic unilateral impact resolved at the seat or mechanical stop.</summary>
    public static ReedImpact ResolveImpact(ReedLeaf leaf, ReedState incoming, bool atStop)
    {
        double position = atStop ? leaf.LimitM : 0;
        bool closing = atStop ? incoming.VelocityMps > 0 : incoming.VelocityMps < 0;
        if (!closing) return new(incoming with { LiftM = position }, 0, 0);
        double impulse = leaf.ModalMassKg * Math.Abs(incoming.VelocityMps);
        double loss = .5 * leaf.ModalMassKg * incoming.VelocityMps * incoming.VelocityMps;
        return new(new(position, 0), impulse, loss);
    }

    public static double Acceleration(ReedLeaf leaf, ReedState state, double pressureDifferencePa) =>
        (pressureDifferencePa * leaf.EffectivePressureAreaM2 - leaf.TipStiffnessNPerM * state.LiftM -
         leaf.ModalDampingNsPerM * state.VelocityMps) / leaf.ModalMassKg;

    /// <summary>RK4 under constant pressure, internally substepped to 1/80 of the undamped modal period.
    /// Seat/stop impacts remove normal velocity, hence do not add kinetic energy.</summary>
    public static ReedState Advance(ReedLeaf leaf, ReedState initial, double pressureDifferencePa, double dtSeconds)
    {
        leaf.Validate();
        if (!(dtSeconds >= 0) || !double.IsFinite(dtSeconds) || !double.IsFinite(pressureDifferencePa))
            throw new ArgumentOutOfRangeException(nameof(dtSeconds));
        double hMax = 1 / (80 * leaf.NaturalFrequencyHz);
        int steps = Math.Max(1, (int)Math.Ceiling(dtSeconds / hMax));
        double h = dtSeconds / steps;
        var state = initial;
        for (int n = 0; n < steps; n++)
        {
            var k1 = Derivative(leaf, state, pressureDifferencePa);
            var k2 = Derivative(leaf, Add(state, k1, h / 2), pressureDifferencePa);
            var k3 = Derivative(leaf, Add(state, k2, h / 2), pressureDifferencePa);
            var k4 = Derivative(leaf, Add(state, k3, h), pressureDifferencePa);
            state = new(state.LiftM + h / 6 * (k1.LiftM + 2 * k2.LiftM + 2 * k3.LiftM + k4.LiftM),
                state.VelocityMps + h / 6 * (k1.VelocityMps + 2 * k2.VelocityMps + 2 * k3.VelocityMps + k4.VelocityMps));
            if (state.LiftM <= 0) state = new(0, Math.Max(0, state.VelocityMps));
            else if (state.LiftM >= leaf.LimitM) state = new(leaf.LimitM, Math.Min(0, state.VelocityMps));
        }
        return state;
    }

    public static double StoredEnergy(ReedLeaf leaf, ReedState state) =>
        .5 * leaf.ModalMassKg * state.VelocityMps * state.VelocityMps +
        .5 * leaf.TipStiffnessNPerM * state.LiftM * state.LiftM;

    private static ReedState Derivative(ReedLeaf leaf, ReedState state, double pressure) =>
        new(state.VelocityMps, Acceleration(leaf, state, pressure));
    private static ReedState Add(ReedState s, ReedState d, double scale) =>
        new(s.LiftM + d.LiftM * scale, s.VelocityMps + d.VelocityMps * scale);
}
