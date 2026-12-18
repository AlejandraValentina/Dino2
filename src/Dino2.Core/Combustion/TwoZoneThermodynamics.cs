using Dino2.Core.Thermochemistry;
using Dino2.Core.FourStroke;

namespace Dino2.Core.Combustion;

/// <summary>
/// Two homogeneous ideal-gas zones with common pressure and independent species
/// inventories/internal energies. Species internal energies include formation
/// enthalpy through the existing NASA thermochemistry.
/// </summary>
public sealed record TwoZoneState(double AvailableMassKg, double EntrainedMassKg, double BurnedMassKg,
    double[] UnburnedSpeciesKg, double UnburnedInternalEnergyJ,
    double[] BurnedSpeciesKg, double BurnedInternalEnergyJ, double[] PendingFreshSpeciesKg)
{
    public EntrainmentMassState EntrainmentMass => new(AvailableMassKg, EntrainedMassKg, BurnedMassKg);

    public static TwoZoneState Initialize(ReadOnlySpan<double> speciesKg, double temperatureK)
    {
        if (speciesKg.Length is not (SpeciesThermodynamics.Count or SpeciesThermodynamics.ExtendedCount) ||
            !double.IsFinite(temperatureK) || temperatureK is < 200 or > 6000)
            throw new ArgumentException("Two-zone initial state requires 5 or 7 species and 200–6000 K.");
        var fresh = speciesKg.ToArray();
        double mass = SpeciesThermodynamics.TotalMass(fresh);
        if (!(mass > 0) || fresh.Any(x => !double.IsFinite(x) || x < 0))
            throw new ArgumentException("Initial fresh-zone species masses must be nonnegative with positive total mass.");
        return new(mass, 0, 0, fresh, SpeciesThermodynamics.Energy(fresh, temperatureK),
            new double[fresh.Length], 0, new double[fresh.Length]);
    }

    /// <summary>
    /// Seeds a finite unburned kernel by transferring its clipped spherical
    /// inventory from the global fresh state. No ignition heat or burned mass is
    /// added. The requested kernel must fit within the available fresh charge.
    /// </summary>
    public static TwoZoneState InitializeWithKernel(ReadOnlySpan<double> speciesKg, double temperatureK,
        double totalVolumeM3, CylindricalChamber chamber, double centerHeightM,
        EntrainmentCouplingParameters parameters)
    {
        ArgumentNullException.ThrowIfNull(chamber); ArgumentNullException.ThrowIfNull(parameters);
        chamber.Validate(); parameters.Validate();
        if (!double.IsFinite(centerHeightM) || centerHeightM < 0 || centerHeightM > chamber.HeightM)
            throw new ArgumentOutOfRangeException(nameof(centerHeightM));
        var state = Initialize(speciesKg, temperatureK);
        double radius = parameters.KernelRadiusToBore * chamber.BoreM;
        var kernel = ConfinedFlameGeometry.Evaluate(chamber,
            new(0, 0, centerHeightM, radius), parameters.GeometryIntervals);
        var point = TwoZoneThermodynamics.Resolve(state, totalVolumeM3);
        double rho = SpeciesThermodynamics.TotalMass(speciesKg) / point.TotalVolumeM3;
        double parcelMass = rho * kernel.SweptVolumeM3;
        if (!(parcelMass > 0) || parcelMass >= state.AvailableMassKg)
            throw new NumericalStateException("El núcleo geométrico requiere más masa que la mezcla fresca disponible.");
        double fraction = parcelMass / state.AvailableMassKg;
        var parcel = speciesKg.ToArray().Select(x => x * fraction).ToArray();
        var remainder = state.UnburnedSpeciesKg.Zip(parcel, (a, b) => a - b).ToArray();
        return state with
        {
            EntrainedMassKg = parcelMass,
            UnburnedSpeciesKg = remainder,
            UnburnedInternalEnergyJ = SpeciesThermodynamics.Energy(remainder, temperatureK),
            BurnedSpeciesKg = parcel,
            BurnedInternalEnergyJ = SpeciesThermodynamics.Energy(parcel, temperatureK),
            PendingFreshSpeciesKg = parcel
        };
    }

    public void Validate()
    {
        EntrainmentMass.Validate();
        if (UnburnedSpeciesKg is null || BurnedSpeciesKg is null ||
            PendingFreshSpeciesKg is null || PendingFreshSpeciesKg.Length != UnburnedSpeciesKg.Length ||
            UnburnedSpeciesKg.Length != BurnedSpeciesKg.Length ||
            UnburnedSpeciesKg.Length is not (SpeciesThermodynamics.Count or SpeciesThermodynamics.ExtendedCount) ||
            !double.IsFinite(UnburnedInternalEnergyJ) || !double.IsFinite(BurnedInternalEnergyJ))
            throw new ArgumentException("Invalid two-zone species/energy state.");
        if (UnburnedSpeciesKg.Concat(BurnedSpeciesKg).Concat(PendingFreshSpeciesKg).Any(x => !double.IsFinite(x) || x < 0))
            throw new ArgumentException("Two-zone species masses must be finite and nonnegative.");
        double unburned = SpeciesThermodynamics.TotalMass(UnburnedSpeciesKg);
        double burned = SpeciesThermodynamics.TotalMass(BurnedSpeciesKg);
        double pending = SpeciesThermodynamics.TotalMass(PendingFreshSpeciesKg);
        double scale = Math.Max(AvailableMassKg, 1e-12);
        if (Math.Abs(unburned - (AvailableMassKg - EntrainedMassKg)) > 2e-9 * scale ||
            Math.Abs(burned - EntrainedMassKg) > 2e-9 * scale ||
            Math.Abs(pending - (EntrainedMassKg - BurnedMassKg)) > 2e-9 * scale)
            throw new ArgumentException("Zone inventories must match unentrained, entrained and pending fresh mass.");
        if ((unburned == 0 && UnburnedInternalEnergyJ != 0) ||
            (burned == 0 && BurnedInternalEnergyJ != 0))
            throw new ArgumentException("An empty zone cannot carry internal energy.");
    }
}

/// <summary>Instantaneous common-pressure state and geometric volume partition.</summary>
public sealed record TwoZoneOperatingPoint(double PressurePa, double UnburnedTemperatureK,
    double BurnedTemperatureK, double UnburnedVolumeM3, double BurnedVolumeM3,
    double TotalVolumeM3, double TotalInternalEnergyJ, double MassResidualKg,
    double VolumeResidualM3, double PressureResidualPa);

public sealed record TwoZoneReunionDiagnostics(double VolumeM3, double MassKg, double EnergyBeforeJ,
    double EnergyAfterJ, double PressureBeforePa, double PressureAfterPa,
    double UnburnedTemperatureBeforeK, double BurnedTemperatureBeforeK, double MixedTemperatureAfterK,
    double EntropyBeforeJK, double EntropyAfterJK)
{
    public double PressureJumpPa => PressureAfterPa - PressureBeforePa;
    public double PressureJumpFraction => PressureJumpPa / PressureBeforePa;
    public double EnergyResidualJ => EnergyAfterJ - EnergyBeforeJ;
    public double EntropyChangeJK => EntropyAfterJK - EntropyBeforeJK;
}

/// <summary>
/// Closed-cylinder forcing for a single accepted time step. Heat terms are
/// positive into the indicated zone. Entrainment transfers unburned mixture
/// into the entrained zone. BurnUpTime controls first-order consumption there.
/// </summary>
public sealed record TwoZoneForcing(double VolumeM3, double VolumeRateM3PerS,
    double HeatToUnburnedW = 0, double HeatToBurnedW = 0,
    double EntrainmentRateKgPerS = 0, double BurnUpTimeS = 1e-3,
    double LaminarBurnRateKgPerS = 0)
{
    public void Validate()
    {
        if (!double.IsFinite(VolumeM3) || VolumeM3 <= 0 || !double.IsFinite(VolumeRateM3PerS) ||
            !double.IsFinite(HeatToUnburnedW + HeatToBurnedW + EntrainmentRateKgPerS + BurnUpTimeS + LaminarBurnRateKgPerS) ||
            EntrainmentRateKgPerS < 0 || BurnUpTimeS <= 0 || LaminarBurnRateKgPerS < 0 ||
            LaminarBurnRateKgPerS > EntrainmentRateKgPerS + 1e-12 * Math.Max(1, EntrainmentRateKgPerS))
            throw new ArgumentException("Invalid two-zone forcing.");
    }
}

/// <summary>
/// Common two-zone thermodynamic core. The vector field conserves species and
/// total energy, transfers donor enthalpy between zones, and solves pressure
/// evolution from common pressure plus the prescribed total-volume derivative.
/// </summary>
public static class TwoZoneThermodynamics
{
    public const double UniversalGasConstantJPerMolK = 8.31446261815324;
    private const double MinimumZoneMassKg = 1e-14;

    public static TwoZoneOperatingPoint Resolve(TwoZoneState state, double volumeM3)
    {
        ArgumentNullException.ThrowIfNull(state);
        state.Validate();
        if (!double.IsFinite(volumeM3) || volumeM3 <= 0) throw new ArgumentOutOfRangeException(nameof(volumeM3));
        double mu = SpeciesThermodynamics.TotalMass(state.UnburnedSpeciesKg);
        double mb = SpeciesThermodynamics.TotalMass(state.BurnedSpeciesKg);
        double tu = mu > MinimumZoneMassKg
            ? SpeciesThermodynamics.Temperature(state.UnburnedSpeciesKg, state.UnburnedInternalEnergyJ)
            : (mb > MinimumZoneMassKg ? SpeciesThermodynamics.Temperature(state.BurnedSpeciesKg, state.BurnedInternalEnergyJ) : 300);
        double tb = mb > MinimumZoneMassKg
            ? SpeciesThermodynamics.Temperature(state.BurnedSpeciesKg, state.BurnedInternalEnergyJ) : tu;
        double nu = Moles(state.UnburnedSpeciesKg), nb = Moles(state.BurnedSpeciesKg);
        double pressure = (nu * UniversalGasConstantJPerMolK * tu + nb * UniversalGasConstantJPerMolK * tb) / volumeM3;
        if (!(pressure > 0) || !double.IsFinite(pressure)) throw new NumericalStateException("Two-zone common pressure is nonphysical.");
        double vu = nu > 0 ? nu * UniversalGasConstantJPerMolK * tu / pressure : 0;
        double vb = nb > 0 ? nb * UniversalGasConstantJPerMolK * tb / pressure : 0;
        double massResidual = mu + mb - state.AvailableMassKg;
        double volumeResidual = vu + vb - volumeM3;
        double pu = nu > 0 ? nu * UniversalGasConstantJPerMolK * tu / vu : pressure;
        double pb = nb > 0 ? nb * UniversalGasConstantJPerMolK * tb / vb : pressure;
        return new(pressure, tu, tb, vu, vb, volumeM3,
            state.UnburnedInternalEnergyJ + state.BurnedInternalEnergyJ, massResidual, volumeResidual, pu - pb);
    }

    public static TwoZoneReunionDiagnostics MeasureConservativeReunion(TwoZoneState state, double volumeM3)
    {
        var before = Resolve(state, volumeM3);
        var species = new double[state.UnburnedSpeciesKg.Length];
        for (int i = 0; i < species.Length; i++) species[i] = state.UnburnedSpeciesKg[i] + state.BurnedSpeciesKg[i];
        double energy = state.UnburnedInternalEnergyJ + state.BurnedInternalEnergyJ;
        double mass = SpeciesThermodynamics.TotalMass(species);
        double mixedTemperature = SpeciesThermodynamics.Temperature(species, energy,
            (before.UnburnedTemperatureK + before.BurnedTemperatureK) / 2);
        double pressureAfter = mass * SpeciesThermodynamics.GasConstant(species) * mixedTemperature / volumeM3;
        static double ZoneEntropy(double[] masses, double temperature, double pressure)
        {
            double mass = SpeciesThermodynamics.TotalMass(masses);
            if (mass <= 0) return 0;
            var fractions = new double[SpeciesThermodynamics.ExtendedCount];
            for (int i = 0; i < masses.Length; i++) fractions[i] = masses[i] / mass;
            return mass * SpeciesThermodynamics.FrozenEntropy(fractions, temperature, pressure);
        }
        double entropyBefore = ZoneEntropy(state.UnburnedSpeciesKg, before.UnburnedTemperatureK, before.PressurePa) +
            ZoneEntropy(state.BurnedSpeciesKg, before.BurnedTemperatureK, before.PressurePa);
        var mixedFractions = new double[SpeciesThermodynamics.ExtendedCount];
        for (int i = 0; i < species.Length; i++) mixedFractions[i] = species[i] / mass;
        double entropyAfter = mass * SpeciesThermodynamics.FrozenEntropy(mixedFractions, mixedTemperature, pressureAfter);
        return new(volumeM3, mass, energy, energy, before.PressurePa, pressureAfter,
            before.UnburnedTemperatureK, before.BurnedTemperatureK, mixedTemperature, entropyBefore, entropyAfter);
    }

    /// <summary>Returns the derivative of species masses, zone energies and Me/Mb.</summary>
    public static double[] Evaluate(TwoZoneState state, TwoZoneForcing forcing)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(forcing);
        state.Validate(); forcing.Validate();
        var point = Resolve(state, forcing.VolumeM3);
        int count = state.UnburnedSpeciesKg.Length;
        int dimension = 3 * count + 4;
        var derivative = new double[dimension];
        Span<double> dmU = stackalloc double[SpeciesThermodynamics.ExtendedCount];
        Span<double> dmB = stackalloc double[SpeciesThermodynamics.ExtendedCount];
        Span<double> dmPending = stackalloc double[SpeciesThermodynamics.ExtendedCount];

        double massU = SpeciesThermodynamics.TotalMass(state.UnburnedSpeciesKg);
        double massB = SpeciesThermodynamics.TotalMass(state.BurnedSpeciesKg);
        double rateE = massU <= MinimumZoneMassKg ? 0 : forcing.EntrainmentRateKgPerS;
        if (state.EntrainedMassKg >= state.AvailableMassKg - 1e-9 * Math.Max(1e-12, state.AvailableMassKg)) rateE = 0;
        double pending = SpeciesThermodynamics.TotalMass(state.PendingFreshSpeciesKg);
        double rateB = (pending > MinimumZoneMassKg ? pending / forcing.BurnUpTimeS : 0) +
            forcing.LaminarBurnRateKgPerS;
        double sourceMass = pending > MinimumZoneMassKg ? pending : massU;
        double fuelFraction = sourceMass > MinimumZoneMassKg
            ? (pending > MinimumZoneMassKg ? state.PendingFreshSpeciesKg[0] : state.UnburnedSpeciesKg[0]) / sourceMass : 0;
        double oxygenPerFuel = -SpeciesThermodynamics.ReactionMassRatio(1);
        if (rateB > 0 && fuelFraction > 0 && massB > MinimumZoneMassKg)
        {
            double fuelB = state.BurnedSpeciesKg[0];
            double oxygenB = state.BurnedSpeciesKg[1];
            rateB = Math.Min(rateB, Math.Max(0, fuelB) / (fuelFraction * forcing.BurnUpTimeS) +
                forcing.LaminarBurnRateKgPerS);
            rateB = Math.Min(rateB, Math.Max(0, oxygenB) /
                (fuelFraction * oxygenPerFuel * forcing.BurnUpTimeS) + forcing.LaminarBurnRateKgPerS);
        }
        else rateB = 0;

        for (int i = 0; i < count; i++)
        {
            double y = massU > 0 ? state.UnburnedSpeciesKg[i] / massU : 0;
            double transfer = rateE * y;
            dmU[i] -= transfer;
            dmB[i] += transfer;
            double reactingFraction = pending > MinimumZoneMassKg
                ? state.PendingFreshSpeciesKg[i] / pending
                : (massU > MinimumZoneMassKg ? state.UnburnedSpeciesKg[i] / massU : 0);
            dmPending[i] += transfer - rateB * reactingFraction;
        }
        double fuelRate = rateB * fuelFraction;
        for (int i = 0; i < count; i++)
            dmB[i] += fuelRate * SpeciesThermodynamics.ReactionMassRatio(i);

        for (int i = 0; i < count; i++)
        {
            derivative[i] = dmU[i];
            derivative[count + 1 + i] = dmB[i];
            derivative[2 * count + 2 + i] = dmPending[i];
        }
        double nu = Moles(state.UnburnedSpeciesKg), nb = Moles(state.BurnedSpeciesKg);
        double tu = point.UnburnedTemperatureK, tb = point.BurnedTemperatureK, p = point.PressurePa;
        double cvU = ZoneCv(state.UnburnedSpeciesKg, tu), cvB = ZoneCv(state.BurnedSpeciesKg, tb);
        double uMassRate = 0, bMassRate = 0, nDotU = 0, nDotB = 0;
        double hu = 0;
        for (int i = 0; i < count; i++)
        {
            uMassRate += SpeciesThermodynamics.U(i, tu) * dmU[i];
            bMassRate += SpeciesThermodynamics.U(i, tb) * dmB[i];
            double mw = SpeciesThermodynamics.MolecularWeight(i);
            nDotU += dmU[i] / mw;
            nDotB += dmB[i] / mw;
            hu += (massU > 0 ? state.UnburnedSpeciesKg[i] / massU : 0) * SpeciesThermodynamics.H(i, tu);
        }
        double hTransfer = rateE * hu;
        double rhsU = forcing.HeatToUnburnedW - hTransfer - uMassRate -
            UniversalGasConstantJPerMolK * tu * nDotU;
        double rhsB = forcing.HeatToBurnedW + hTransfer - bMassRate -
            UniversalGasConstantJPerMolK * tb * nDotB;
        double au = cvU + (massU > MinimumZoneMassKg ? p * point.UnburnedVolumeM3 / tu : 0);
        double ab = cvB + (massB > MinimumZoneMassKg ? p * point.BurnedVolumeM3 / tb : 0);
        double vu = point.UnburnedVolumeM3, vb = point.BurnedVolumeM3;
        double sumV = vu + vb;
        double volumeRhs = forcing.VolumeRateM3PerS -
            UniversalGasConstantJPerMolK * tu / p * nDotU -
            UniversalGasConstantJPerMolK * tb / p * nDotB;
        double couplingU = au > 0 ? vu * rhsU / (tu * au) : 0;
        double couplingB = ab > 0 ? vb * rhsB / (tb * ab) : 0;
        double pressureCoefficient = (au > 0 ? vu * vu / (tu * au) : 0) +
            (ab > 0 ? vb * vb / (tb * ab) : 0) - sumV / p;
        if (!double.IsFinite(pressureCoefficient) || Math.Abs(pressureCoefficient) < 1e-24)
            throw new NumericalStateException("Two-zone pressure derivative system is singular.");
        double pressureRate = (volumeRhs - couplingU - couplingB) / pressureCoefficient;
        double tempRateU = au > 0 ? (rhsU + vu * pressureRate) / au : 0;
        double tempRateB = ab > 0 ? (rhsB + vb * pressureRate) / ab : tempRateU;
        double vRateU = UniversalGasConstantJPerMolK * tu / p * nDotU +
            vu * (tempRateU / tu - pressureRate / p);
        double vRateB = UniversalGasConstantJPerMolK * tb / p * nDotB +
            vb * (tempRateB / tb - pressureRate / p);
        derivative[count] = forcing.HeatToUnburnedW - hTransfer - p * vRateU;
        derivative[2 * count + 1] = forcing.HeatToBurnedW + hTransfer - p * vRateB;
        derivative[3 * count + 2] = rateE;
        derivative[3 * count + 3] = rateB;
        if (!double.IsFinite(pressureRate + tempRateU + tempRateB + vRateU + vRateB))
            throw new NumericalStateException("Two-zone derivative is nonfinite.");
        return derivative;
    }

    /// <summary>One classical RK4 step. Caller controls accepted/rejected steps and refinement.</summary>
    public static TwoZoneState AdvanceRk4(TwoZoneState state, TwoZoneForcing forcing, double dtSeconds)
        => AdvanceRk4Variable(state, (_, _) => forcing, dtSeconds);

    /// <summary>RK4 step with state/time dependent cylinder and entrainment forcing at every stage.</summary>
    public static TwoZoneState AdvanceRk4Variable(TwoZoneState state,
        Func<double, TwoZoneState, TwoZoneForcing> forcingAt, double dtSeconds)
    {
        ArgumentNullException.ThrowIfNull(state); ArgumentNullException.ThrowIfNull(forcingAt);
        state.Validate();
        if (!double.IsFinite(dtSeconds) || dtSeconds <= 0) throw new ArgumentOutOfRangeException(nameof(dtSeconds));
        double[] y = Pack(state);
        var f1 = forcingAt(0, state); f1.Validate();
        double[] k1 = Evaluate(state, f1);
        var s2 = Unpack(Add(y, k1, dtSeconds / 2), state);
        var f2 = forcingAt(dtSeconds / 2, s2); f2.Validate();
        double[] k2 = Evaluate(s2, f2);
        var s3 = Unpack(Add(y, k2, dtSeconds / 2), state);
        var f3 = forcingAt(dtSeconds / 2, s3); f3.Validate();
        double[] k3 = Evaluate(s3, f3);
        var s4 = Unpack(Add(y, k3, dtSeconds), state);
        var f4 = forcingAt(dtSeconds, s4); f4.Validate();
        double[] k4 = Evaluate(s4, f4);
        for (int i = 0; i < y.Length; i++) y[i] += dtSeconds / 6 * (k1[i] + 2 * k2[i] + 2 * k3[i] + k4[i]);
        var next = Unpack(y, state);
        next.Validate();
        _ = Resolve(next, f4.VolumeM3);
        return next;
    }

    private static double[] Add(double[] state, double[] rate, double dt)
    {
        var next = new double[state.Length];
        for (int i = 0; i < next.Length; i++) next[i] = state[i] + dt * rate[i];
        return next;
    }

    private static double[] Pack(TwoZoneState state)
    {
        int count = state.UnburnedSpeciesKg.Length;
        var vector = new double[3 * count + 4];
        state.UnburnedSpeciesKg.CopyTo(vector, 0);
        vector[count] = state.UnburnedInternalEnergyJ;
        state.BurnedSpeciesKg.CopyTo(vector, count + 1);
        vector[2 * count + 1] = state.BurnedInternalEnergyJ;
        state.PendingFreshSpeciesKg.CopyTo(vector, 2 * count + 2);
        vector[3 * count + 2] = state.EntrainedMassKg;
        vector[3 * count + 3] = state.BurnedMassKg;
        return vector;
    }

    private static TwoZoneState Unpack(double[] vector, TwoZoneState template)
    {
        int count = template.UnburnedSpeciesKg.Length;
        return template with
        {
            UnburnedSpeciesKg = vector[..count], UnburnedInternalEnergyJ = vector[count],
            BurnedSpeciesKg = vector[(count + 1)..(2 * count + 1)],
            BurnedInternalEnergyJ = vector[2 * count + 1],
            PendingFreshSpeciesKg = vector[(2 * count + 2)..(3 * count + 2)],
            EntrainedMassKg = vector[3 * count + 2], BurnedMassKg = vector[3 * count + 3]
        };
    }

    private static double Moles(ReadOnlySpan<double> masses)
    {
        double result = 0;
        for (int i = 0; i < masses.Length; i++) result += masses[i] / SpeciesThermodynamics.MolecularWeight(i);
        return result;
    }

    private static double ZoneCv(ReadOnlySpan<double> masses, double temperature)
    {
        double cv = 0;
        for (int i = 0; i < masses.Length; i++)
            cv += masses[i] * (SpeciesThermodynamics.Cp(i, temperature) -
                UniversalGasConstantJPerMolK / SpeciesThermodynamics.MolecularWeight(i));
        return cv;
    }
}
