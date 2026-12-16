using Dino2.Core.FourStroke;

using Dino2.Core.Thermochemistry;

namespace Dino2.Core.TwoStroke;

public sealed partial class TwoStrokeSimulator
{
    private sealed partial class JointCycle
    {
        private int alternatingStreak;

        internal GeneralizedTwoStrokePoint RunAccelerated(bool capture, CancellationToken token, IProgress<string>? activity)
        {
            const int blockSize = 8;
            int verification = requiredVerificationCycles;
            var state = CaptureShootingState();
            var memory = new CycleAnderson(ShootingScales(), depth: 4);
            double[]? proposal = null;
            int acceptedRestarts = 0, rejectedRestarts = 0, invalid = 0;
            bool alternating = false;
            double trialThreshold = double.PositiveInfinity;

            while (cycle < c.Numerics.MaximumCycles)
            {
                bool restart = proposal is not null;
                var start = proposal ?? state;
                var last = Diagnostic;
                var previousWork = restart ? members.Select(m => m.PreviousWork).ToArray() : [];
                int startCycle = cycle, startAccepted = accepted;
                if (restart) RestoreShootingState(start);
                proposal = null;
                int budget = Math.Min(blockSize, c.Numerics.MaximumCycles - cycle);
                GeneralizedTwoStrokePoint? point = null;
                bool rejectedTrial = false;
                try { point = RunBlock(budget, verification, capture, token, activity, shooting: true); }
                catch (WorkBudgetExceededException ex) when (restart)
                {
                    // An Anderson seed is only a proposal. If its physical integration
                    // exhausts work, return the last conventional section and charge all
                    // work spent on the discarded proposal as rejected work.
                    rejected += accepted - startAccepted;
                    accepted = startAccepted;
                    rejectedRestarts++;
                    RestoreShootingState(state);
                    for (int i = 0; i < members.Length; i++) members[i].PreviousWork = previousWork[i];
                    Diagnostic = last is null ? null : last with
                    { Shooting = new(cycle, acceptedRestarts, rejectedRestarts, invalid, alternating) };
                    memory.Clear();
                    alternatingStreak = 0;
                    var checkpoint = new MultiTwoStrokeRestartState(
                        restartFingerprintValue, rpm,
                        memberPhases, startCycle, (long)accepted + rejected,
                        accepted, rejected, state);
                    throw new WorkBudgetExceededException(ex.Message, multiRestartState: checkpoint);
                }
                catch (Exception ex) when (restart && (ex is NumericalStateException or ModelDomainException))
                {
                    rejectedTrial = true;
                }
                if (restart && (rejectedTrial || (point is null && Diagnostic!.Residual >= trialThreshold)))
                {
                    rejectedRestarts++;
                    rejected += accepted - startAccepted;
                    accepted = startAccepted;
                    RestoreShootingState(state);
                    for (int i = 0; i < members.Length; i++) members[i].PreviousWork = previousWork[i];
                    Diagnostic = last;
                    memory.Clear();
                    alternatingStreak = 0;
                    continue;
                }

                state = CaptureShootingState();
                if (restart)
                {
                    acceptedRestarts++;
                    memory.Clear();
                }
                if (point is not null)
                {
                    RecordShooting();
                    return point;
                }

                alternating |= alternatingStreak >= 2;
                if (!alternating && !restart && periodicStreak == 0 && cycle + blockSize <= c.Numerics.MaximumCycles)
                {
                    memory.Add(start, state);
                    double current = Diagnostic!.Residual;
                    double predicted = last is { Residual: > 0 } && current < last.Residual
                        ? current * (current / last.Residual) : current;
                    trialThreshold = Math.Min(.9 * current, predicted);
                    if (predicted > c.Numerics.PeriodicTolerance && memory.TryExtrapolate(out var extrapolated))
                    {
                        proposal = ValidateProposal(state, extrapolated);
                        if (proposal is null)
                        {
                            invalid++;
                            memory.Clear();
                        }
                    }
                }
            }

            RecordShooting();
            throw NoConvergence();

            void RecordShooting()
            {
                if (Diagnostic is { } diagnostic)
                    Diagnostic = diagnostic with
                    {
                        Shooting = new(cycle, acceptedRestarts, rejectedRestarts, invalid, alternating)
                    };
            }
        }

        private double[] CaptureShootingState()
        {
            var state = new double[y.Length + members.Length];
            y.CopyTo(state, 0);
            for (int i = 0; i < members.Length; i++)
                state[y.Length + i] = members[i].Cylinder.burnFuel;
            return state;
        }

        private void RestoreShootingState(double[] state)
        {
            state.AsSpan(0, y.Length).CopyTo(y);
            for (int i = 0; i < members.Length; i++)
            {
                var m = members[i];
                m.Cylinder.burnFuel = state[y.Length + i];
                m.Cylinder.burning = m.Cylinder.burnFuel > 0;
                m.PreviousWork = double.NaN;
            }
            alternatingStreak = 0;
            periodicStreak = continuousCycles = 0;
        }

        private double[] ShootingScales()
        {
            var scales = new double[y.Length + members.Length];
            for (int i = 0; i < members.Length; i++)
            {
                var m = members[i];
                m.Cylinder.AccelerationScales(m.State(y)).AsSpan().CopyTo(m.State(scales));
                scales[y.Length + i] = Math.Max(1e-7, m.State(scales)[Old]);
            }
            for (int g = 0; g < intakeVolumes.Length; g++) intakeVolumes[g].ShootingScales(Intake(scales, g));
            for (int g = 0; g < exhaustVolumes.Length; g++) exhaustVolumes[g].ShootingScales(Exhaust(scales, g));
            if (sharedCrankcase)
            {
                var common = SharedCase(y);
                var commonScale = SharedCase(scales);
                for (int i = 0; i < N; i++) commonScale[i] = Math.Max(1e-7, Math.Abs(common[i]));
                commonScale[gas.Momentum] = 1;
                commonScale[gas.Energy] = Math.Max(1, Math.Abs(common[gas.Energy]));
                commonScale[gas.Tag] = Math.Max(1e-7, Math.Abs(common[gas.Tag]));
            }
            return scales;
        }

        private double[]? ValidateProposal(double[] endpoint, double[] extrapolated)
        {
            var trial = new double[endpoint.Length];
            for (double fraction = 1; fraction >= 1.0 / 64; fraction *= .5)
            {
                for (int i = 0; i < trial.Length; i++)
                    trial[i] = endpoint[i] + fraction * (extrapolated[i] - endpoint[i]);
                try
                {
                    if (ValidMembers(trial, endpoint) &&
                        (!sharedCrankcase || ValidSharedCaseSeed(trial)) &&
                        intakeVolumes.Select((v, g) => v.IsAdmissibleSeed(Intake(trial, g))).All(ok => ok) &&
                        exhaustVolumes.Select((v, g) => v.IsAdmissibleSeed(Exhaust(trial, g))).All(ok => ok))
                        return trial;
                }
                catch (Exception ex) when (ex is NumericalStateException or ModelDomainException) { }
            }
            return null;
        }

        private bool ValidMembers(double[] trial, double[] endpoint)
        {
            for (int i = 0; i < members.Length; i++)
            {
                var member = members[i];
                var model = member.Cylinder;
                var state = member.State(trial);
                double fuel = trial[y.Length + i];
                double fuelLimit = model.c.Combustion.BurnFraction * Math.Min(state[Old],
                    state[Old + 1] / -Thermochemistry.SpeciesThermodynamics.ReactionMassRatio(1));
                if (!(fuel >= 0 && fuel <= fuelLimit) || (fuel > 0) != (endpoint[y.Length + i] > 0) ||
                    !model.HasPhysicalInventories(state)) return false;
                if (model.c.Scavenging is not null &&
                    (!Nonnegative(state.Slice(model.JetOffset, 2 * N)) || !double.IsFinite(state[model.JetEnergyIndex])))
                    return false;
                var currentFuel = model.burnFuel;
                var burning = model.burning;
                try
                {
                    model.burnFuel = fuel;
                    model.burning = fuel > 0;
                    model.ValidateAccepted(member.Local(0), state);
                }
                finally
                {
                    model.burnFuel = currentFuel;
                    model.burning = burning;
                }
            }
            return true;
        }

        private bool ValidSharedCaseSeed(double[] trial)
        {
            var common = SharedCase(trial);
            bool invalidSpecies = false;
            for (int i = 0; i < N; i++) invalidSpecies |= !double.IsFinite(common[i]) || common[i] < 0;
            if (invalidSpecies || !double.IsFinite(common[gas.Energy]) ||
                !double.IsFinite(common[gas.Tag]) || common[gas.Tag] < 0)
                return false;
            try
            {
                _ = SpeciesThermodynamics.Temperature(common[..N], common[gas.Energy], c.Intake.TemperatureK);
                return SharedCrankcaseVolumeAt(segmentGlobalStart) > 0;
            }
            catch (Exception ex) when (ex is NumericalStateException or ModelDomainException) { return false; }
        }
    }
}
