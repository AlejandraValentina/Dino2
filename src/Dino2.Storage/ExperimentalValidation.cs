using System.Globalization;
using System.Security.Cryptography;
using Dino2.Core;
using Dino2.Core.FourStroke;
using Dino2.Core.TwoStroke;

namespace Dino2.Storage;

public sealed record ExperimentalCase(string Id, string Name, string Domain, string Role, string Source, string Axis, string Unit);
public sealed record ExperimentalSample(double Coordinate, double Observed, double? Predicted, string? Issue = null);
public sealed record ExperimentalMetrics(int Common, double Mae, double Rmse, double Bias, double MeanAbsoluteRelativePercent);
public sealed record ExperimentalSeries(string Name, IReadOnlyList<ExperimentalSample> Samples, ExperimentalMetrics Metrics);
public sealed record ExperimentalComparison(ExperimentalCase Case, IReadOnlyList<ExperimentalSeries> Series,
    IReadOnlyDictionary<string, double> Diagnostics, ResultProvenance? Solver);

public static class ExperimentalValidation
{
    public static IReadOnlyList<ExperimentalCase> Cases { get; } = Array.AsReadOnly(new ExperimentalCase[]
    {
        new("tcc-iii", "TCC-III · Arrastre 4T", "800 rpm · admisión 95 kPa · depósitos 0D",
            "NOT VALIDATED · presión reservada, sin ajuste", "https://doi.org/10.2516/ogst/2015028", "Ángulo desde PMS de escape [°]", "bar"),
        new("x30", "IAME X30 · Senior y Junior 2T", "6500–15500 rpm · configuraciones reconstruidas de Fig. 9",
            "NOT VALIDATED · contraste diagnóstico de Fig. 10", "https://doi.org/10.3390/en16134947", "RPM", "kW")
    });

    public static ExperimentalComparison Run(string root, string id, CancellationToken cancellation = default)
    {
        var reference = Cases.SingleOrDefault(item => item.Id == id)
            ?? throw new ArgumentException("Caso experimental desconocido: " + id);
        cancellation.ThrowIfCancellationRequested();
        return id == "tcc-iii" ? CompareTcc(root, reference, cancellation) : CompareX30(root, reference, cancellation);
    }

    private static ExperimentalComparison CompareTcc(string root, ExperimentalCase reference, CancellationToken cancellation)
    {
        string directory = Path.Combine(root, "evidence", "experimental-validation-13", "tcc-iii");
        var config = FourStrokeFiles.Load(Path.Combine(directory, "engine.json")).Current;
        const int rpm = 800;
        var observed = ReadPinned(Path.Combine(directory, "chamberPressure.txt"),
                "DF6802E2159CBF193639CEB74DEBADE9A2C58211BDB0B644411245234FDE9DA8")
            .Select(line => line.Split('\t')).Select(c => (Angle: Number(c[0]), Pressure: Number(c[1]))).ToArray();
        if (observed.Length != 1440 || observed.Where((p, i) => p.Angle != .5 * i || p.Pressure <= 0).Any())
            throw new InvalidDataException("La presión TCC-III debe cubrir 0–719,5° con incrementos de 0,5°.");
        var diagnostics = new Dictionary<string, double>();
        var series = new List<ExperimentalSeries>();
        var baseRun = FourStrokeSimulator.Run(config, cancellation);
        var baseline = GetPoint(baseRun);
        var primary = Observe("Presión", baseline);
        series.Add(primary);
        var peakObserved = primary.Samples.MaxBy(p => p.Observed)!;
        var peakPredicted = primary.Samples.MaxBy(p => p.Predicted)!;
        diagnostics["peak_observed_bar"] = peakObserved.Observed;
        diagnostics["peak_predicted_bar"] = peakPredicted.Predicted!.Value;
        diagnostics["peak_error_bar"] = peakPredicted.Predicted.Value - peakObserved.Observed;
        diagnostics["peak_phase_error_deg"] = peakPredicted.Coordinate - peakObserved.Coordinate;

        double simulated = 0, measured = 0, simulatedPump = 0, measuredPump = 0, intakeKg = 0;
        for (int i = 0; i < primary.Samples.Count; i++)
        {
            var a = primary.Samples[i];
            var b = primary.Samples[(i + 1) % primary.Samples.Count];
            double dv = SliderCrank.At(config.Geometry, b.Coordinate).VolumeM3 -
                SliderCrank.At(config.Geometry, a.Coordinate).VolumeM3;
            double modelWork = (a.Predicted!.Value + b.Predicted!.Value) * 5e4 * dv;
            double bankWork = (a.Observed + b.Observed) * 5e4 * dv;
            simulated += modelWork;
            measured += bankWork;
            if (a.Coordinate < 180 || a.Coordinate >= 540)
            {
                simulatedPump += modelWork;
                measuredPump += bankWork;
            }
        }
        for (int i = 1; i < baseline.Trace.Count; i++)
        {
            var a = baseline.Trace[i - 1];
            var b = baseline.Trace[i];
            intakeKg += (a.IntakeFlowKgPerS + b.IntakeFlowKgPerS) * .5 * (b.AngleDeg - a.AngleDeg) / (6 * rpm);
        }
        diagnostics["indicated_observed_j"] = measured;
        diagnostics["indicated_predicted_j"] = simulated;
        diagnostics["indicated_error_j"] = simulated - measured;
        diagnostics["pumping_observed_j"] = measuredPump;
        diagnostics["pumping_predicted_j"] = simulatedPump;
        diagnostics["pumping_error_j"] = simulatedPump - measuredPump;
        diagnostics["simulated_net_air_g_s"] = intakeKg * (rpm / 120.0) * 1000;
        diagnostics["simulated_periodic_error"] = baseline.PeriodicError;
        diagnostics["simulated_heat_release_j"] = baseline.HeatReleasedJ;

        var refined = config with { Solver = config.Solver with
        {
            MaximumStepDeg = config.Solver.MaximumStepDeg / 2,
            RelativeTolerance = config.Solver.RelativeTolerance / 4,
            PeriodicTolerance = config.Solver.PeriodicTolerance / 4
        } };
        var refinedSeries = Observe("Refinado", GetPoint(FourStrokeSimulator.Run(refined, cancellation)));
        diagnostics["refinement_max_delta_bar"] = refinedSeries.Samples.Zip(primary.Samples)
            .Max(pair => Math.Abs(pair.First.Predicted!.Value - pair.Second.Predicted!.Value));
        series.Add(refinedSeries);
        foreach (var (name, variant) in new[]
        {
            ("adiabático", config with { Thermal = config.Thermal with { HohenbergMultiplier = 0 } }),
            ("pared exterior", config with { Thermal = config.Thermal with { WallTemperatureK = 310.05 } }),
            ("Cd 0,60", config with { IntakeValve = config.IntakeValve with { DischargeCoefficient = .60 },
                ExhaustValve = config.ExhaustValve with { DischargeCoefficient = .60 } }),
            ("Cd 0,80", config with { IntakeValve = config.IntakeValve with { DischargeCoefficient = .80 },
                ExhaustValve = config.ExhaustValve with { DischargeCoefficient = .80 } })
        })
            series.Add(Observe(name, GetPoint(FourStrokeSimulator.Run(variant, cancellation))));
        return new(reference, series, diagnostics, baseRun.Provenance);

        static FourStrokePoint GetPoint(FourStrokeResult run) => run.Points.SingleOrDefault()
            ?? throw new InvalidDataException(run.Failures.Single().Message);

        ExperimentalSeries Observe(string name, FourStrokePoint point)
        {
            int low = 0;
            var samples = observed.Select(o =>
            {
                while (low + 1 < point.Trace.Count - 1 && point.Trace[low + 1].AngleDeg < o.Angle) low++;
                var a = point.Trace[low];
                var b = point.Trace[low + 1];
                double weight = (o.Angle - a.AngleDeg) / (b.AngleDeg - a.AngleDeg);
                if (weight is < -1e-9 or > 1.000000001)
                    throw new InvalidDataException("La traza simulada no cubre el ángulo observado.");
                return new ExperimentalSample(o.Angle, o.Pressure / 1e5,
                    (a.PressurePa + weight * (b.PressurePa - a.PressurePa)) / 1e5);
            }).ToArray();
            return Summarize(name, samples);
        }
    }

    private static ExperimentalComparison CompareX30(string root, ExperimentalCase reference, CancellationToken cancellation)
    {
        string directory = Path.Combine(root, "evidence", "real-engines");
        var measurements = ReadPinned(Path.Combine(directory, "x30-measured.csv"),
                "30C35A68ADE8728410F019A518D3C142FB0E3EB5EA1B010C04896EE8046AAB79")
            .Skip(1).Select(line => line.Split(',')).Where(c => Number(c[1]) <= 15500).ToLookup(c => c[0]);
        var runs = new Dictionary<string, TwoStrokeSweep>();
        var series = new List<ExperimentalSeries>();
        foreach (string label in new[] { "Senior", "Junior" })
        {
            var config = TwoStrokeFiles.Load(Path.Combine(directory, "configurations", $"X30-{label}-trazado-fig9-sweep.json")).Current;
            var run = TwoStrokeSimulator.Sweep(config with { Speeds = config.Speeds with { End = 15500 } },
                trace: false, cancellation: cancellation);
            runs.Add(label, run);
            var byRpm = run.Runs.ToDictionary(p => p.Rpm);
            var samples = measurements[label].Select(c =>
            {
                int rpm = int.Parse(c[1], CultureInfo.InvariantCulture);
                var result = byRpm[rpm];
                return new ExperimentalSample(rpm, Number(c[2]), result.Point?.ShaftPowerW / 1000,
                    result.Point is null ? $"{result.Status}: {result.Failure}" : null);
            }).ToArray();
            series.Add(Summarize(label, samples));
        }
        var pair = series[0].Samples.Zip(series[1].Samples).Select(p =>
        {
            if (p.First.Coordinate != p.Second.Coordinate)
                throw new InvalidDataException("Los regímenes Senior y Junior no están emparejados.");
            return new ExperimentalSample(p.First.Coordinate, p.First.Observed - p.Second.Observed,
                p.First.Predicted - p.Second.Predicted, p.First.Issue ?? p.Second.Issue);
        }).ToArray();
        series.Add(Summarize("Senior − Junior", pair));
        var diagnostics = new Dictionary<string, double>();
        foreach (var curve in series.Take(2))
        {
            var at = curve.Samples.Single(p => p.Coordinate == 11500);
            if (at.Predicted is double predicted)
                diagnostics[$"{curve.Name}_deficit_11500_j"] = (at.Observed - predicted) * 60000 / at.Coordinate;
            var torque = curve.Samples.Select(p => p with
            {
                Observed = p.Observed * 30000 / (Math.PI * p.Coordinate),
                Predicted = p.Predicted * 30000 / (Math.PI * p.Coordinate)
            }).ToArray();
            if (torque.Any(p => p.Predicted.HasValue))
                diagnostics[$"{curve.Name}_torque_rmse_nm"] = Summarize(curve.Name, torque).Metrics.Rmse;
        }
        diagnostics["paired_exceeds_reading_bound_7000_10000"] = pair.Count(p =>
            p.Coordinate is >= 7000 and <= 10000 && p.Predicted - p.Observed > .4);
        return new(reference, series, diagnostics, runs["Senior"].Provenance);
    }

    private static ExperimentalSeries Summarize(string name, IReadOnlyList<ExperimentalSample> samples)
    {
        var common = samples.Where(p => p.Predicted.HasValue).ToArray();
        if (common.Length == 0) throw new InvalidDataException("Sin puntos comparables: " + name);
        var error = common.Select(p => p.Predicted!.Value - p.Observed).ToArray();
        double[] relative = common.Where(p => p.Observed != 0)
            .Select(p => Math.Abs((p.Predicted!.Value - p.Observed) / p.Observed)).ToArray();
        return new(name, samples, new(common.Length, error.Average(Math.Abs), Math.Sqrt(error.Average(e => e * e)),
            error.Average(), relative.Length == 0 ? 0 : 100 * relative.Average()));
    }

    private static string[] ReadPinned(string path, string checksum)
    {
        byte[] bytes = File.ReadAllBytes(path);
        // Git may convert line endings on checkout. Normalize only CRLF before verifying the known ASCII data.
        string contents = System.Text.Encoding.UTF8.GetString(bytes).Replace("\r\n", "\n", StringComparison.Ordinal);
        string actual = Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(contents)));
        if (actual != checksum) throw new InvalidDataException("Huella SHA-256 inesperada: " + Path.GetFileName(path));
        return contents.Split('\n', StringSplitOptions.RemoveEmptyEntries);
    }

    private static double Number(string value) => double.Parse(value, CultureInfo.InvariantCulture);
}
