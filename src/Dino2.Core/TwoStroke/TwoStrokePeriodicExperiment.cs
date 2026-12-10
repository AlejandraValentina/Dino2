using Dino2.Core.FourStroke;
using Dino2.Core.Thermochemistry;

namespace Dino2.Core.TwoStroke;

internal sealed record CycleAccelerationResult(TwoStrokePoint? Point, double[] State,
    int Evaluations, int AcceptedRestarts, int RejectedRestarts, int InvalidProposals,
    bool PeriodTwoObserved, string? Failure, IReadOnlyList<CycleAccelerationBlock> Blocks);

internal sealed record CycleAccelerationBlock(int Evaluations, bool Restart, bool Retained,
    IReadOnlyList<TwoStrokeCycleDiagnostic> Cycles);

public sealed partial class TwoStrokeSimulator
{
    internal static (TwoStrokeConfiguration Configuration, double[] State) RefineCycleSeed(
        TwoStrokeConfiguration configuration, int rpm, double[] seed)
    {
        configuration.Validate();
        var coarse = new TwoStrokeSimulator(configuration, rpm);
        if (seed.Length != coarse.dimension) throw new ArgumentException("Dimensión incompatible del estado inicial.", nameof(seed));
        var fineConfiguration = configuration with
        {
            IntakeDuct = configuration.IntakeDuct with { Cells = 2 * configuration.IntakeDuct.Cells },
            Expansion = configuration.Expansion with { Cells = 2 * configuration.Expansion.Cells },
            IndependentTransfers = configuration.IndependentTransfers is { } transfers
                ? new TransferDuctSet(transfers.Paths.Select(p => p with
                    { Geometry = p.Geometry with { Cells = 2 * p.Geometry.Cells } }).ToArray())
                : null
        };
        fineConfiguration.Validate();
        var fine = new TwoStrokeSimulator(fineConfiguration, rpm);
        var values = new double[fine.dimension];
        seed.AsSpan(0, IntakeOffset).CopyTo(values);
        RefineRunner(coarse.inlet, fine.inlet, IntakeOffset, IntakeOffset);
        RefineRunner(coarse.outlet, fine.outlet, coarse.outletOffset, fine.outletOffset);
        int coarseOffset = coarse.transferOffset, fineOffset = fine.transferOffset;
        if (configuration.IndependentTransfers is { } set)
            foreach (var path in set.Paths)
            {
                bool wall = path.Geometry.Wall?.ThermalCapacity is not null;
                int size = path.Geometry.Cells * (Width + (wall ? 1 : 0));
                RefineDuct(path.Geometry.Cells, wall, coarseOffset, fineOffset);
                coarseOffset += size;
                fineOffset += 2 * size;
            }
        seed.AsSpan(coarse.ReedLiftIndex).CopyTo(values.AsSpan(fine.ReedLiftIndex));
        return (fineConfiguration, values);

        void RefineRunner(TwoStrokeDuct coarseDuct, TwoStrokeDuct fineDuct, int coarseAt, int fineAt)
        {
            RefineDuct(coarseDuct.Cells, coarseDuct.PipeSize > coarseDuct.GasSize, coarseAt, fineAt);
            seed.AsSpan(coarseAt + coarseDuct.PipeSize, coarseDuct.ExteriorSize)
                .CopyTo(values.AsSpan(fineAt + fineDuct.PipeSize, fineDuct.ExteriorSize));
        }

        void RefineDuct(int cells, bool wall, int coarseAt, int fineAt)
        {
            for (int cell = 0; cell < cells; cell++)
            {
                // Both child averages come from the same parent. Their volumes
                // partition the parent volume for the existing piecewise-conical mesh.
                var gas = seed.AsSpan(coarseAt + cell * Width, Width);
                gas.CopyTo(values.AsSpan(fineAt + 2 * cell * Width, Width));
                gas.CopyTo(values.AsSpan(fineAt + (2 * cell + 1) * Width, Width));
                if (wall)
                    values.AsSpan(fineAt + 2 * cells * Width + 2 * cell, 2).Fill(seed[coarseAt + cells * Width + cell]);
            }
        }
    }

    // Experimental entry point. Each block starts at EVO with combustion bookkeeping reset.
    // A rejected probe cannot replace the last retained integration endpoint.
    internal static CycleAccelerationResult ExplorePeriodicAcceleration(TwoStrokeConfiguration configuration, int rpm,
        double[]? seed, bool accelerate, CancellationToken token = default, int verificationCycles = 8)
    {
        configuration.Validate();
        configuration.ValidateOperatingPoint(rpm);
        if (verificationCycles < 2 || verificationCycles > configuration.Numerics.MaximumCycles)
            throw new ArgumentOutOfRangeException(nameof(verificationCycles));
        return new TwoStrokeSimulator(configuration, rpm).RunPeriodicExperiment(seed, accelerate, token, verificationCycles);
    }

    private CycleAccelerationResult RunPeriodicExperiment(double[]? seed, bool accelerate, CancellationToken token,
        int verificationCycles)
    {
        int blockSize = Math.Max(12, verificationCycles);
        var state = seed is null ? new double[dimension] : (double[])seed.Clone();
        if (seed is null) Initialize(state);
        if (state.Length != dimension) throw new ArgumentException("Dimensión incompatible del estado inicial.", nameof(seed));
        ValidateAccepted(open, state);

        var blocks = new List<CycleAccelerationBlock>();
        var memory = new CycleAnderson(AccelerationScales(state), depth: 4);
        double[]? proposal = null;
        double retainedResidual = double.PositiveInfinity;
        int evaluations = 0, accepted = 0, rejected = 0, invalid = 0;
        bool periodTwo = false;
        while (evaluations < c.Numerics.MaximumCycles)
        {
            token.ThrowIfCancellationRequested();
            bool restart = proposal is not null;
            var start = proposal ?? state;
            proposal = null;
            int budget = Math.Min(blockSize, c.Numerics.MaximumCycles - evaluations);
            TwoStrokeConvergence? diagnostic = null;
            double[]? endpoint = null;
            TwoStrokePoint? point = null;
            string? failure = null;
            try
            {
                point = Run(true, token, start, out endpoint, out diagnostic, budget, verificationCycles);
            }
            catch (CycleConvergenceException) { }
            catch (ArithmeticException ex) { failure = ex.Message; }
            // A failed block can have one partially executed operator evaluation.
            int completed = diagnostic?.Cycles ?? 0;
            evaluations += completed + (failure is null ? 0 : 1);
            bool keep = failure is null && (!restart || point is not null ||
                diagnostic!.Residual < .9 * retainedResidual);
            blocks.Add(new(evaluations, restart, keep, diagnostic?.History ?? []));
            if (!restart && failure is not null)
                return new(null, endpoint ?? state, evaluations, accepted, rejected, invalid, periodTwo, failure, blocks);
            if (!keep)
            {
                rejected++;
                memory.Clear();
                continue;
            }

            state = endpoint!;
            if (restart)
            {
                accepted++;
                memory.Clear();
            }
            if (point is not null)
                return new(point, state, evaluations, accepted, rejected, invalid, periodTwo, null, blocks);

            retainedResidual = diagnostic!.Residual;
            var history = diagnostic.History;
            double tolerance = c.Numerics.PeriodicTolerance;
            periodTwo |= history.TakeLast(2).Count(row =>
                row.PeriodTwoResidual <= tolerance && row.Residual > tolerance) == 2;

            if (!accelerate || periodTwo || restart || budget != blockSize ||
                c.Numerics.MaximumCycles - evaluations < blockSize || retainedResidual <= tolerance)
                continue;

            memory.Add(start, state);
            if (memory.TryExtrapolate(out var extrapolated))
            {
                proposal = AdmissibleProposal(state, extrapolated);
                if (proposal is null)
                {
                    invalid++;
                    memory.Clear();
                }
            }
        }
        return new(null, state, evaluations, accepted, rejected, invalid, periodTwo, null, blocks);
    }

    private double[] AccelerationScales(ReadOnlySpan<double> state)
    {
        var scales = new double[dimension];
        double density = c.Intake.PressurePa /
            (SpeciesThermodynamics.GasConstant(freshMixture) * c.Intake.TemperatureK);
        double mass = density * c.Geometry.DisplacementM3;
        double specificEnergy = 1e6;
        double momentumDensity = density * Math.Sqrt(1.4 * c.Intake.PressurePa / density);
        for (int i = 0; i < Wc; i++) scales[i] = i is Uc or Uk ? mass * specificEnergy : mass;
        for (int i = IntakeOffset; i < ReedLiftIndex; i++)
            scales[i] = IsDuctWallState(i) ? 300 : DuctGasField(i) switch
            {
                N => momentumDensity,
                N + 1 => density * specificEnergy,
                _ => density
            };
        if (c.Reed.DynamicLeaf is { } leaf)
        {
            scales[ReedLiftIndex] = leaf.LimitM;
            scales[ReedVelocityIndex] = leaf.LimitM * 2 * Math.PI * leaf.NaturalFrequencyHz;
        }
        if (HasScavengingZones)
        {
            scales.AsSpan(JetOffset, 2 * N).Fill(mass);
            scales[JetEnergyIndex] = mass * specificEnergy;
        }
        if (blairParameters is not null) scales[BlairProgressIndex] = 1;
        if (HasRadiatingExhaust) scales[RadiationStateIndex] = 1e-4;
        for (int i = 0; i < dimension; i++)
            if (scales[i] > 0) scales[i] = Math.Max(scales[i], Math.Abs(state[i]));
        return scales;
    }

    private void ScaleInitialGas(Span<double> state, double factor)
    {
        for (int i = 0; i < Wc; i++) state[i] *= factor;
        for (int i = IntakeOffset; i < ReedLiftIndex; i++)
            if (!IsDuctWallState(i)) state[i] *= factor;
    }

    internal void ScaleInitialGasTemperature(Span<double> state, double factor)
    {
        if (!(factor is >= .8 and <= 1.2) || !double.IsFinite(factor))
            throw new ArgumentOutOfRangeException(nameof(factor));
        state[Uc] *= factor;
        state[Uk] *= factor;
    }

    private double[]? AdmissibleProposal(double[] endpoint, double[] extrapolated)
    {
        for (double fraction = 1; fraction >= 1.0 / 64; fraction *= .5)
        {
            var trial = new double[dimension];
            for (int i = 0; i < dimension; i++)
                trial[i] = endpoint[i] + fraction * (extrapolated[i] - endpoint[i]);
            if (!HasPhysicalInventories(trial)) continue;
            try
            {
                burning = false;
                burnFuel = 0;
                ValidateAccepted(open, trial);
                return trial;
            }
            catch (Exception ex) when (ex is NumericalStateException or ModelDomainException) { }
        }
        return null;
    }

    private bool HasPhysicalInventories(Span<double> trial) =>
        Nonnegative(trial[..(2 * N)]) &&
        TaggedInventory(trial.Slice(Case, N), ref trial[CaseTag]) && DuctInventories(trial);

    private bool DuctInventories(Span<double> trial)
    {
        for (int offset = IntakeOffset; offset < ReedLiftIndex; offset++)
            if (!IsDuctWallState(offset) && DuctGasField(offset) == 0 &&
                !TaggedInventory(trial.Slice(offset, N), ref trial[offset + gas.Tag])) return false;
        return true;
    }

    internal static bool TaggedInventory(ReadOnlySpan<double> species, ref double marker)
    {
        if (!Nonnegative(species)) return false;
        double total = SpeciesThermodynamics.TotalMass(species);
        // A fully tagged duct can differ from the sum of its species after
        // thousands of independent floating-point updates. Repair only the
        // numerical seed, and only for violations at this roundoff scale.
        double margin = total * 1e-10;
        if (!(marker >= -margin && marker <= total + margin)) return false;
        marker = Math.Clamp(marker, 0, total);
        return true;
    }

    private static bool Nonnegative(ReadOnlySpan<double> values)
    {
        foreach (double value in values)
            if (!(value >= 0 && double.IsFinite(value))) return false;
        return true;
    }
}
