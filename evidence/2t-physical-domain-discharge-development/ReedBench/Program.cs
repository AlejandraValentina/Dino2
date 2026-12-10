using Dino2.Core.TwoStroke;
using Dino2.Storage;

// Usage: ReedBench <project.json> <history.csv> [firstCycle]
// Runs the public sweep and dumps per-cycle convergence diagnostics so a
// non-periodic dynamic reed can be classified (slow transient, period-2
// oscillation, or chaotic flutter) instead of only seeing the final residual.
var project = TwoStrokeFiles.Load(args[0]);
int firstCycle = args.Length > 2 ? int.Parse(args[2]) : 1;
var sweep = TwoStrokeSimulator.Sweep(project.Current, trace: false);
var run = sweep.Runs[0];
Console.WriteLine($"status={run.Status} failure={run.Failure}");
using var writer = new StreamWriter(args[1]);
writer.WriteLine("cycle,residual,period_two_residual,dominant,reed_stored_delta_j,reed_viscous_j,reed_impact_j,reed_projection_j,reed_projection_signed_j,energy_residual_uncorrected_j,energy_residual_j,escape_energy_rel_delta,escape_worst_cell");
if (run.Convergence is { } convergence)
{
    foreach (var h in convergence.History.Where(h => h.Cycle >= firstCycle))
    {
        writer.WriteLine(FormattableString.Invariant(
            $"{h.Cycle},{h.Residual:E6},{h.PeriodTwoResidual:E6},{h.Dominant},{h.ReedStoredEnergyDeltaJ:E6},{h.ReedViscousDissipationJ:E6},{h.ReedImpactDissipationJ:E6},{h.ReedEnergyProjectionJ:E6},{h.ReedEnergyProjectionSignedJ:E6},{h.WholeSystemEnergyResidualUncorrectedJ:E6},{h.WholeSystemEnergyResidualJ:E6},{h.MaximumEscapeEnergyRelativeDelta:E6},{h.EscapeEnergyWorstCell}"));
    }
}
Console.WriteLine($"wrote {args[1]}");
