using Dino2.Core.FourStroke;

namespace Dino2.Core.Thermochemistry;

/// <summary>Ideal-mixture thermodynamic diagnostics, not a turbulent combustion or emissions model.</summary>
public static class ThermodynamicDiagnostics
{
    // Same reference pressure used by ProductEquilibrium and the NASA7 data convention.
    public const double ReferencePressurePa = 101325;

    /// <summary>Extensive entropy in J/K; masses in kg, T in K, total pressure in Pa.
    /// Includes the species standard-state and ideal mixing terms; zero species contribute zero.
    /// Unlike FrozenEntropy, may compare states with different compositions.</summary>
    public static double MixtureEntropy(ReadOnlySpan<double> masses, double temperature, double pressure)
    {
        if (masses.Length is not (SpeciesThermodynamics.Count or SpeciesThermodynamics.ExtendedCount) ||
            !double.IsFinite(temperature) || temperature is < 200 or > 6000 ||
            !double.IsFinite(pressure) || pressure <= 0)
            throw new ArgumentException("Invalid ideal-mixture entropy state.");
        double moles = 0;
        for (int i = 0; i < masses.Length; i++)
        {
            if (!double.IsFinite(masses[i]) || masses[i] < 0)
                throw new ArgumentException("Invalid species mass.");
            moles += masses[i] / SpeciesThermodynamics.MolecularWeight(i);
        }
        if (!(moles > 0) || !double.IsFinite(moles))
            throw new ArgumentException("Positive finite amount required.");
        double entropy = 0, logT = Math.Log(temperature), logP = Math.Log(pressure) - Math.Log(ReferencePressurePa);
        for (int i = 0; i < masses.Length; i++)
        {
            if (masses[i] == 0) continue;
            var species = SpeciesData.All[i];
            double logX = Math.Log(masses[i]) - Math.Log(species.MolecularWeight) - Math.Log(moles);
            double s0OverR = species.H(temperature) / (species.R * temperature) - species.GibbsOverRT(temperature, logT);
            entropy += masses[i] * species.R * (s0OverR - logP - logX);
        }
        return entropy;
    }

    /// <summary>Closed system with specified heat exchanges (positive into gas).
    /// Sgen = Sfinal - Sinitial - sum(Q/Tboundary). Not an open-engine entropy balance.</summary>
    public static double ClosedEntropyProduction(double initialEntropy, double finalEntropy,
        params (double HeatIntoGasJ, double BoundaryTemperatureK)[] exchanges)
    {
        if (!double.IsFinite(initialEntropy) || !double.IsFinite(finalEntropy))
            throw new ArgumentException("Invalid entropy endpoints.");
        double result = finalEntropy - initialEntropy;
        foreach (var (heat, temperature) in exchanges)
        {
            if (!double.IsFinite(heat) || !double.IsFinite(temperature) || temperature <= 0)
                throw new ArgumentException("Invalid entropy exchange.");
            result -= heat / temperature;
        }
        return result;
    }

    /// <summary>Research seed for restricted UV products: all carbon and hydrogen distributed
    /// among CO2/CO and H2O/H2. This is a feasible element-conserving seed, NOT a flame law.
    /// Uses complete oxidation when lean and partial oxidation when rich. No soot, radicals,
    /// unburned hydrocarbon pathways or kinetics. Range is an explicitly chosen research range.</summary>
    public static double[] RestrictedProductSeed(double phi)
    {
        if (!double.IsFinite(phi) || phi is < .8 or > 1.3)
            throw new ArgumentOutOfRangeException(nameof(phi), "Research seed range: 0.8 to 1.3.");
        double oxygen = 12.5 / phi;
        double deficit = Math.Max(0, 2 * (12.5 - oxygen));
        // Allocate oxygen deficit to CO first, then H2 if necessary. UV equilibrium redistributes it.
        double co = Math.Min(8, deficit), h2 = deficit - co;
        double remainingO2 = Math.Max(0, oxygen - 12.5);
        double[] molar = [0, remainingO2, oxygen * 79 / 21, 8 - co, 9 - h2, co, h2];
        var masses = molar.Select((n,i) => n * SpeciesThermodynamics.MolecularWeight(i)).ToArray();
        double total = masses.Sum();
        for (int i=0;i<masses.Length;i++) masses[i] /= total;
        return masses;
    }
}

/// <summary>Prescribed Wiebe timing, in unwrapped crank degrees. These are law-imposed phases,
/// not measured flame development; only meaningful if nonzero fuel burns.</summary>
public sealed record PrescribedBurnTiming(double StartDeg, double DurationDeg, double Ca10Deg, double Ca50Deg, double Ca90Deg)
{
    public double EndDeg => StartDeg + DurationDeg;

    public static PrescribedBurnTiming From(double advanceDeg, double delaySeconds, double durationSeconds,
        double? fixedDurationDeg, double exponent, int rpm)
    {
        double start = 360 - advanceDeg + 6 * rpm * delaySeconds;
        double duration = fixedDurationDeg ?? 6 * rpm * durationSeconds;
        if (rpm <= 0 || !double.IsFinite(start) || !double.IsFinite(duration) || duration <= 0 ||
            !double.IsFinite(exponent) || exponent <= 0)
            throw new ArgumentException("Invalid prescribed combustion timing.");
        double Phase(double fraction) => start + duration * ConditionedBurn.PhaseAtFraction(fraction, exponent);
        return new(start,duration,Phase(.1),Phase(.5),Phase(.9));
    }
}

public sealed record FrictionComponents(double ConstantPa, double PeakPressurePa,
    double LinearSpeedPa, double QuadraticSpeedPa)
{
    public double TotalPa => ConstantPa + PeakPressurePa + LinearSpeedPa + QuadraticSpeedPa;
}

/// <summary>Breakdown of existing empirical FMEP, not independently measured losses.</summary>
public static class LossDiagnostics
{
    public static FrictionComponents Decompose(MechanicalLosses losses, double peakPressure, double meanSpeed) =>
        new(losses.ConstantPa, losses.PeakPressureFactor * peakPressure,
            losses.SpeedPaPerMPerS * meanSpeed, losses.SpeedSquaredPaPerM2PerS2 * meanSpeed * meanSpeed);
}
