using System.Numerics;
using System.Text.Json;
using Dino2.Core.GasDynamics;

namespace Dino2.Core.Calibration;

public sealed class ObservationDomainException(string message) : ArithmeticException(message);

/// <summary>Experimental observation operators are explicit, versioned maps from a physical field to a measured channel.</summary>
public sealed record ObservationOperatorDefinition(string Id, string Route, string Component, string Plane,
    string PositionConvention, string ResponseKind, string InputUnit, string OutputUnit, string Version,
    bool RequiresPhase = false, bool RequiresDirection = false, double? MaximumKa = null);

public sealed record ObservationOperatorRequest(string OperatorId, string Route, string Component, string Plane,
    double PositionM, double PhaseRad, string Unit, string? Direction = null, string? Face = null,
    double? Ka = null, double IncidentAmplitude = 0);

public sealed class ObservationOperatorRegistry
{
    // The same operator contract may be registered once per route (e.g. combustion heat release on 4T and multi-4T);
    // the key is therefore (Id, Route), not Id alone.
    private readonly Dictionary<(string Id, string Route), ObservationOperatorDefinition> definitions = new();
    public IReadOnlyCollection<ObservationOperatorDefinition> Definitions => definitions.Values;

    public void Register(ObservationOperatorDefinition definition)
    {
        if (string.IsNullOrWhiteSpace(definition.Id) || string.IsNullOrWhiteSpace(definition.Route) ||
            string.IsNullOrWhiteSpace(definition.Component) || string.IsNullOrWhiteSpace(definition.Plane) ||
            string.IsNullOrWhiteSpace(definition.Version) || string.IsNullOrWhiteSpace(definition.InputUnit) ||
            string.IsNullOrWhiteSpace(definition.OutputUnit) || definition.MaximumKa is <= 0)
            throw new ArgumentException("Observation operator metadata is incomplete or invalid.");
        if (!definitions.TryAdd((definition.Id, definition.Route), definition))
            throw new ArgumentException($"Duplicate observation operator {definition.Id} for route {definition.Route}.");
    }

    public ObservationOperatorDefinition Resolve(ObservationOperatorRequest request)
    {
        var candidates = definitions.Values.Where(d => d.Id == request.OperatorId).ToList();
        if (candidates.Count == 0) throw new InvalidDataException($"Unknown observation operator {request.OperatorId}.");
        var d = candidates.FirstOrDefault(c => c.Route == request.Route && c.Component == request.Component && c.Plane == request.Plane) ??
            throw new InvalidDataException("Observation route, component, and plane do not match the registered operator.");
        if (!double.IsFinite(request.PositionM) || request.PositionM < 0 || !double.IsFinite(request.PhaseRad) || request.Unit != d.InputUnit)
            throw new InvalidDataException("Observation position, phase, or input unit is invalid for this operator.");
        if (d.RequiresPhase && request.PhaseRad is < -Math.PI or > Math.PI)
            throw new InvalidDataException("Phase must use the registered wrapped-radian convention [-π,π].");
        if (d.RequiresDirection && (request.Direction is not ("forward" or "reverse") || string.IsNullOrWhiteSpace(request.Face)))
            throw new InvalidDataException("This observation operator requires an explicit face and direction.");
        if (d.MaximumKa is double maxKa && (request.Ka is not double ka || !double.IsFinite(ka) || ka < 0 || ka > maxKa))
            throw new ObservationDomainException($"ka must lie in the certified operator domain [0,{maxKa:R}].");
        if (request.IncidentAmplitude < 0 || !double.IsFinite(request.IncidentAmplitude)) throw new InvalidDataException("Incident amplitude must be finite and nonnegative.");
        return d;
    }
}

public static class Dino2ExperimentalObservationOperators
{
    public const string CylinderPressureTransducer = "cylinder-pressure-transducer-v1";
    public const string FrictionWork = "friction-work-v1";
    public const string CombustionHeatRelease = "combustion-heat-release-v1";
    public static ObservationOperatorRegistry CreateRegistry()
    {
        var registry = new ObservationOperatorRegistry();
        foreach (string route in new[] { "two-stroke", "four-stroke", "multi-two-stroke", "multi-four-stroke" })
            registry.Register(new(CylinderPressureTransducer + ":" + route, route, "cylinder", "combustion-chamber-flush", "m-from-PMS-reference",
                "calibrated-first-order-transducer", "Pa", "Pa", "1", RequiresPhase: true));
        return registry;
    }

    /// <summary>Solver-derived observation operators: channels whose prediction is produced by the existing solver cycle metrics.
    /// L/T/A/J already ship through the specialized trace/acoustic channels (PhysicalTraceObservations, AcousticMouthObservation);
    /// only channels without a registered operator contract appear here.</summary>
    public static string? SolverDerivedOperatorFor(string observable) => observable switch
    {
        "friction_work_j" => FrictionWork,
        "heat_released_j" => CombustionHeatRelease,
        _ => null
    };

    public static ObservationOperatorRegistry CreateSolverDerivedRegistry()
    {
        var registry = new ObservationOperatorRegistry();
        // F: friction work scalar, produced only by the 4T solver metrics (friction_work_j).
        registry.Register(new(FrictionWork + ":friction_work_j", "four-stroke", "engine", "solver-derived", "cycle-scalar",
            "friction-work", "J", "J", "1"));
        // C: combustion heat release scalar, produced by the 4T and multi-4T solvers (heat_released_j).
        foreach (string route in new[] { "four-stroke", "multi-four-stroke" })
            registry.Register(new(CombustionHeatRelease + ":heat_released_j", route, "cylinder", "solver-derived", "cycle-scalar",
                "combustion-heat-release", "J", "J", "1"));
        return registry;
    }
}

/// <summary>Complex first-order sensor response and delay. H(s)=gain*exp(-s*delay)/(1+s*tau).</summary>
public sealed record InstrumentResponse(double Gain, double TimeConstantS, double DelayS, double PhaseOffsetRad = 0, double Offset = 0)
{
    public void Validate()
    {
        if (!(Gain > 0) || !double.IsFinite(Gain) || TimeConstantS < 0 || !double.IsFinite(TimeConstantS) ||
            DelayS < 0 || !double.IsFinite(DelayS) || !double.IsFinite(PhaseOffsetRad) || !double.IsFinite(Offset))
            throw new ArgumentException("Instrument response parameters must be finite and physically admissible.");
    }

    public Complex Transfer(double frequencyHz)
    {
        Validate();
        if (!(frequencyHz >= 0) || !double.IsFinite(frequencyHz)) throw new ArgumentOutOfRangeException(nameof(frequencyHz));
        Complex s = new(0, 2 * Math.PI * frequencyHz);
        return Gain * Complex.FromPolarCoordinates(1, PhaseOffsetRad - 2 * Math.PI * frequencyHz * DelayS) / (1 + s * TimeConstantS);
    }

    public Complex Apply(double frequencyHz, Complex physicalAmplitude) => Transfer(frequencyHz) * physicalAmplitude;
    public Complex Deconvolve(double frequencyHz, Complex measuredAmplitude)
    {
        Complex h = Transfer(frequencyHz);
        if (h.Magnitude < 1e-12) throw new ObservationDomainException("Instrument response is numerically non-invertible at this frequency.");
        return measuredAmplitude / h;
    }

    public IReadOnlyList<double> ApplyTimeSeries(IReadOnlyList<double> timeS, IReadOnlyList<double> physicalSignal, double initialOutput)
    {
        Validate();
        if (PhaseOffsetRad != 0) throw new ArgumentException("A harmonic phase offset cannot be applied to a time series; use the measured sensor-clock reduction instead.");
        if (timeS.Count < 2 || timeS.Count != physicalSignal.Count || !double.IsFinite(initialOutput) ||
            timeS.Any(t => !double.IsFinite(t)) || physicalSignal.Any(v => !double.IsFinite(v)) ||
            Enumerable.Range(1, timeS.Count - 1).Any(i => timeS[i] <= timeS[i - 1]))
            throw new ArgumentException("Instrument transient requires matched finite samples on strictly increasing time.");
        double[] clock = timeS.ToArray();
        double SampleDelayed(double t)
        {
            double sourceT = t - DelayS;
            if (sourceT <= timeS[0]) return physicalSignal[0];
            if (sourceT >= timeS[^1]) return physicalSignal[^1];
            int hi = Array.BinarySearch(clock, sourceT); if (hi >= 0) return physicalSignal[hi]; hi = ~hi; int lo = hi - 1;
            double f = (sourceT - timeS[lo]) / (timeS[hi] - timeS[lo]); return physicalSignal[lo] * (1 - f) + physicalSignal[hi] * f;
        }
        var output = new double[timeS.Count]; output[0] = initialOutput;
        for (int i = 1; i < output.Length; i++)
        {
            double dt = timeS[i] - timeS[i - 1], target0 = Gain * SampleDelayed(timeS[i - 1]) + Offset,
                target1 = Gain * SampleDelayed(timeS[i]) + Offset;
            if (TimeConstantS == 0) output[i] = target1;
            else
            {
                double decay = Math.Exp(-dt / TimeConstantS);
                // Linear-ramp forcing has a closed-form first-order response.
                double slope = (target1 - target0) / dt;
                output[i] = target0 + slope * (dt - TimeConstantS) +
                    (output[i - 1] - target0 + slope * TimeConstantS) * decay;
            }
        }
        return output;
    }
}

public sealed record CdMapNode(double ApertureM, double PressureRatio, string Direction, string Face,
    double Cd, double StandardUncertainty, bool Observed = true);
public sealed record CdMapValue(double Cd, double StandardUncertainty, bool Covered, string Face, string Direction);
public sealed record CdMapCalibrationObservation(string Id, double ApertureM, double PressureRatio, string Direction,
    string Face, double MeasuredCd, double StandardUncertainty);
public sealed record CdMapCalibrationResult(DirectionalCdMap Map, CalibrationResult Fit,
    IReadOnlyDictionary<string, double> CoverageByFaceDirection, string DataClass, string SourceSha256,
    double SmoothnessPriorObjective, string Parameterization)
{
    public IReadOnlyList<CdOpeningTransformNode>? SolverOpeningTransform { get; init; }
}
public sealed record CdOpeningTransformNode(double ApertureM, double SolverOpeningFraction);
public sealed record CdMapCalibrationRequest(IReadOnlyList<CdMapCalibrationObservation> Observations,
    string SourceSha256, string DataClass, int Seed = 16016, int MaximumEvaluations = 10000,
    double? AdjacentLogSmoothnessSigma = null, IReadOnlyList<CalibrationCovarianceBlock>? LogCovarianceBlocks = null,
    IReadOnlyList<CdOpeningTransformNode>? SolverOpeningTransform = null);

public static class CdMapCalibrator
{
    private sealed record Coordinate(double Aperture, double Ratio, string Direction, string Face)
    { public string Key => $"{Direction}|{Face}|{Aperture:R}|{Ratio:R}"; }

    public static CdMapCalibrationResult Fit(CdMapCalibrationRequest request, CancellationToken cancellation = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var result = Fit(request.Observations, request.SourceSha256, request.DataClass, request.Seed,
            request.MaximumEvaluations, request.AdjacentLogSmoothnessSigma, request.LogCovarianceBlocks, cancellation);
        if (request.SolverOpeningTransform is { } transform)
        {
            ValidateOpeningTransform(transform);
            result = result with { SolverOpeningTransform = transform.ToArray() };
        }
        return result;
    }

    internal static void ValidateOpeningTransform(IReadOnlyList<CdOpeningTransformNode> transform)
    {
        if (transform.Count < 2 || transform.Any(n => !double.IsFinite(n.ApertureM) || n.ApertureM < 0 ||
            !double.IsFinite(n.SolverOpeningFraction) || n.SolverOpeningFraction is < 0 or > 1) ||
            transform.Zip(transform.Skip(1)).Any(p => p.Second.ApertureM <= p.First.ApertureM ||
                p.Second.SolverOpeningFraction < p.First.SolverOpeningFraction))
            throw new ArgumentException("Aperture transform must map strictly increasing measured apertures to nondecreasing solver opening fractions in [0,1].");
    }

    /// <summary>Fit positive Cd nodes in log space from independently reduced flow/pressure records.</summary>
    public static CdMapCalibrationResult Fit(IReadOnlyList<CdMapCalibrationObservation> observations, string sourceSha256,
        string dataClass, int seed = 16016, int maximumEvaluations = 10000, double? adjacentLogSmoothnessSigma = null,
        IReadOnlyList<CalibrationCovarianceBlock>? logCovarianceBlocks = null, CancellationToken cancellation = default)
    {
        if (observations.Count < 2 || string.IsNullOrWhiteSpace(sourceSha256) || dataClass is not ("synthetic" or "experimental-raw" or "experimental-digitized" or "analytical"))
            throw new ArgumentException("Cd calibration requires hash-traced data, class, and at least two observations.");
        foreach (var o in observations)
            if (string.IsNullOrWhiteSpace(o.Id) || !double.IsFinite(o.ApertureM) || o.ApertureM <= 0 ||
                !double.IsFinite(o.PressureRatio) || o.PressureRatio <= 0 || o.PressureRatio > 1 ||
                o.Direction is not ("forward" or "reverse") || string.IsNullOrWhiteSpace(o.Face) ||
                !(o.MeasuredCd > 0 && o.MeasuredCd <= 1) || !(o.StandardUncertainty > 0) || !double.IsFinite(o.MeasuredCd + o.StandardUncertainty))
                throw new ArgumentException($"Cd calibration observation {o.Id} is invalid.");
        if (observations.Select(o => o.Id).Distinct(StringComparer.Ordinal).Count() != observations.Count) throw new ArgumentException("Cd calibration observation IDs must be unique.");
        var nodes = observations.Select(o => new Coordinate(o.ApertureM, o.PressureRatio, o.Direction, o.Face))
            .DistinctBy(c => c.Key).OrderBy(c => c.Direction).ThenBy(c => c.Face).ThenBy(c => c.Aperture).ThenBy(c => c.Ratio).ToArray();
        var nodeIndex = nodes.Select((n, i) => (n.Key, i)).ToDictionary(v => v.Key, v => v.i, StringComparer.Ordinal);
        var parameters = nodes.Select((n, i) =>
        {
            double mean = observations.Where(o => new Coordinate(o.ApertureM, o.PressureRatio, o.Direction, o.Face).Key == n.Key).Average(o => Math.Log(o.MeasuredCd));
            return new CalibrationParameter($"node_{i:D4}", mean, Math.Log(1e-6), 0);
        }).ToArray();
        var rows = observations.Select(o => new CalibrationObservation(o.Id, "log_cd", Math.Log(o.MeasuredCd),
            o.StandardUncertainty / o.MeasuredCd, new Dictionary<string, double> { [parameters[nodeIndex[new Coordinate(o.ApertureM, o.PressureRatio, o.Direction, o.Face).Key]].Name] = 1 })).ToList();
        // Explicit smoothness rows are prior information and are tracked separately from observed map coverage.
        int priorCount = 0;
        if (adjacentLogSmoothnessSigma is double smooth)
        {
            if (!(smooth > 0) || !double.IsFinite(smooth)) throw new ArgumentOutOfRangeException(nameof(adjacentLogSmoothnessSigma));
            foreach (var pair in nodes.Select((n, i) => (n, i)))
            foreach (var neighbor in nodes.Select((n, i) => (n, i)).Where(q => q.i > pair.i && q.n.Direction == pair.n.Direction && q.n.Face == pair.n.Face &&
                (q.n.Aperture == pair.n.Aperture && Math.Abs(q.n.Ratio - pair.n.Ratio) > 0 || q.n.Ratio == pair.n.Ratio && Math.Abs(q.n.Aperture - pair.n.Aperture) > 0)))
            {
                var a = pair.n; var b = neighbor.n;
                bool immediate = a.Aperture == b.Aperture
                    ? !nodes.Any(n => n.Direction == a.Direction && n.Face == a.Face && n.Aperture == a.Aperture && n.Ratio > Math.Min(a.Ratio, b.Ratio) && n.Ratio < Math.Max(a.Ratio, b.Ratio))
                    : !nodes.Any(n => n.Direction == a.Direction && n.Face == a.Face && n.Ratio == a.Ratio && n.Aperture > Math.Min(a.Aperture, b.Aperture) && n.Aperture < Math.Max(a.Aperture, b.Aperture));
                if (!immediate) continue;
                string id = $"prior-smooth-{priorCount++}";
                rows.Add(new(id, "log_cd_smoothness", 0, smooth, new Dictionary<string, double> { [parameters[pair.i].Name] = 1, [parameters[neighbor.i].Name] = -1 }));
            }
        }
        var problem = new CalibrationProblem("directional-cd-map", "linear-feature", parameters, rows,
            dataClass, "Cd map records", sourceSha256, logCovarianceBlocks);
        double Predict(double[] x, CalibrationObservation o) => parameters.Select((p, i) =>
            x[i] * (o.Features.TryGetValue(p.Name, out double feature) ? feature : 0)).Sum();
        var fit = CalibrationEngine.Run(problem, Predict, seed: seed, starts: 1, maximumEvaluations: maximumEvaluations, cancellation: cancellation);
        var values = fit.Parameters.ToDictionary(p => p.Name, p => p, StringComparer.Ordinal);
        var mapNodes = nodes.Select((n, i) =>
        {
            var p = values[parameters[i].Name]; double cd = Math.Exp(p.Value);
            double sigma = p.StandardUncertainty95 is double se95 ? cd * se95 / 1.96 : double.NaN;
            bool observed = observations.Any(o => new Coordinate(o.ApertureM, o.PressureRatio, o.Direction, o.Face).Key == n.Key);
            return new CdMapNode(n.Aperture, n.Ratio, n.Direction, n.Face, cd, double.IsFinite(sigma) ? sigma : 0, observed);
        }).ToArray();
        var map = new DirectionalCdMap(mapNodes);
        var coverage = mapNodes.GroupBy(n => n.Face + "/" + n.Direction, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => map.CoverageFraction(g.First().Face, g.First().Direction), StringComparer.Ordinal);
        return new(map, fit, coverage, dataClass, sourceSha256, fit.Residuals.Where(r => r.Observable == "log_cd_smoothness").Sum(r => r.WhitenedResidual * r.WhitenedResidual),
            "log(Cd) node values with weighted least squares; optional adjacent-node smoothness is an explicit Gaussian prior and is reported separately from observed-node coverage");
    }
}

/// <summary>Strictly covered, direction/face-specific bilinear map. Interpolates log(Cd) and rejects holes/extrapolation.</summary>
public sealed class DirectionalCdMap(IReadOnlyList<CdMapNode> nodes)
{
    private readonly CdMapNode[] data = ValidateAndCopy(nodes);
    public IReadOnlyList<CdMapNode> Nodes => data;

    public CdMapValue Evaluate(double apertureM, double pressureRatio, string direction, string face)
    {
        if (!double.IsFinite(apertureM) || apertureM < 0 || !double.IsFinite(pressureRatio) || pressureRatio <= 0 || pressureRatio > 1)
            throw new ArgumentOutOfRangeException(nameof(apertureM), "Map query requires aperture ≥ 0 and pressure ratio in (0,1].");
        if (direction is not ("forward" or "reverse") || string.IsNullOrWhiteSpace(face)) throw new ArgumentException("A map query must identify face and direction.");
        if (apertureM == 0) return new(0, 0, true, face, direction);
        var plane = data.Where(n => n.Direction == direction && n.Face == face).ToArray();
        if (plane.Length == 0) throw new ObservationDomainException($"No Cd map coverage for {face}/{direction}.");
        double[] xs = plane.Select(n => n.ApertureM).Distinct().Order().ToArray();
        double[] ys = plane.Select(n => n.PressureRatio).Distinct().Order().ToArray();
        if (apertureM < xs[0] || apertureM > xs[^1] || pressureRatio < ys[0] || pressureRatio > ys[^1])
            throw new ObservationDomainException("Cd map query is outside measured coverage; extrapolation is disabled.");
        (double x0, double x1, double tx) = Bracket(xs, apertureM);
        (double y0, double y1, double ty) = Bracket(ys, pressureRatio);
        CdMapNode Find(double x, double y) => plane.SingleOrDefault(n => n.ApertureM == x && n.PressureRatio == y && n.Observed)
            ?? throw new ObservationDomainException("Cd map interpolation cell contains an unobserved node.");
        if (x0 == x1 && y0 == y1) { var n = Find(x0, y0); return new(n.Cd, n.StandardUncertainty, true, face, direction); }
        // Log interpolation is positive and preserves exact zero only through the explicit closed-aperture branch.
        var corner = new[] { Find(x0, y0), Find(x1, y0), Find(x0, y1), Find(x1, y1) };
        double[] w = [(1 - tx) * (1 - ty), tx * (1 - ty), (1 - tx) * ty, tx * ty];
        double logCd = 0, variance = 0;
        for (int i = 0; i < 4; i++) { logCd += w[i] * Math.Log(corner[i].Cd); variance += w[i] * w[i] * corner[i].StandardUncertainty * corner[i].StandardUncertainty; }
        return new(Math.Exp(logCd), Math.Sqrt(variance), true, face, direction);
    }

    public double CoverageFraction(string face, string direction)
    {
        var plane = data.Where(n => n.Face == face && n.Direction == direction).ToArray();
        if (plane.Length == 0) return 0;
        var grid = plane.Select(n => (n.ApertureM, n.PressureRatio)).Distinct().Count();
        return (double)plane.Count(n => n.Observed) / grid;
    }

    /// <summary>
    /// Converts one calibrated face and flow direction into the solver's native bounded Cd map.
    /// The statistical node covariance, data source and observed coverage travel with the map.
    /// Separate maps are required for forward and reverse flow, matching the certified solver contract.
    /// </summary>
    public DischargeMap ToSolverMap(CdMapCalibrationResult calibration, string face, string direction,
        string referenceArea, string pressureConvention, string compatibleModel, string source)
    {
        ArgumentNullException.ThrowIfNull(calibration);
        if (direction is not ("forward" or "reverse") || string.IsNullOrWhiteSpace(face))
            throw new ArgumentException("A solver Cd map must select one face and one direction.");
        var transform = calibration.SolverOpeningTransform
            ?? throw new ObservationDomainException("Aperture meters cannot be relabeled as solver opening fraction. Supply the measured geometry-to-opening transform in the calibration request.");
        CdMapCalibrator.ValidateOpeningTransform(transform);
        var plane = data.Where(n => n.Face == face && n.Direction == direction)
            .OrderBy(n => n.ApertureM).ThenBy(n => n.PressureRatio).ToArray();
        if (plane.Length < 4 || plane.Any(n => !n.Observed))
            throw new ObservationDomainException("Solver map installation requires a fully observed rectangular face/direction grid; uncovered cells remain rejected.");
        var apertures = plane.Select(n => n.ApertureM).Distinct().Order().ToArray();
        var ratios = plane.Select(n => n.PressureRatio).Distinct().Order().ToArray();
        if (plane.Length != apertures.Length * ratios.Length)
            throw new ObservationDomainException("Solver map installation cannot fill a sparse or nonrectangular calibration grid.");
        if (calibration.Fit.JointCovariance is not { } fullCovariance)
            throw new ObservationDomainException("Solver map installation requires a resolved joint node covariance; rank-deficient nodes cannot be assigned zero uncertainty.");

        int[] parameterIndices = plane.Select(n =>
        {
            int globalNodeIndex = Array.FindIndex(data, d => d == n);
            string name = $"node_{globalNodeIndex:D4}";
            int index = calibration.Fit.Parameters.ToList().FindIndex(p => p.Name == name);
            return index >= 0 && index < fullCovariance.Count && fullCovariance[index].Count == fullCovariance.Count
                ? index : throw new InvalidDataException($"Cd covariance is missing calibrated node {name}.");
        }).ToArray();
        var cdCovariance = new double[plane.Length][];
        for (int i = 0; i < plane.Length; i++)
        {
            cdCovariance[i] = new double[plane.Length];
            for (int j = 0; j < plane.Length; j++)
                cdCovariance[i][j] = plane[i].Cd * plane[j].Cd * fullCovariance[parameterIndices[i]][parameterIndices[j]];
            if (!(cdCovariance[i][i] >= 0) || !double.IsFinite(cdCovariance[i][i]))
                throw new ObservationDomainException("Cd node covariance is invalid; no uncertainty was written to the physical map.");
        }
        double ToOpening(double aperture)
        {
            if (aperture < transform[0].ApertureM || aperture > transform[^1].ApertureM)
                throw new ObservationDomainException("A solver map cannot extrapolate the measured geometry-to-opening transform.");
            int hi = Array.FindIndex(transform.ToArray(), node => node.ApertureM >= aperture);
            if (hi == 0) return transform[0].SolverOpeningFraction;
            if (transform[hi].ApertureM == aperture) return transform[hi].SolverOpeningFraction;
            var a = transform[hi - 1]; var b = transform[hi];
            double f = (aperture - a.ApertureM) / (b.ApertureM - a.ApertureM);
            return a.SolverOpeningFraction + f * (b.SolverOpeningFraction - a.SolverOpeningFraction);
        }
        double[] pointsOpening = plane.Select(n => ToOpening(n.ApertureM)).ToArray();
        var points = plane.Select((n, i) => new DischargeMapPoint(pointsOpening[i], n.PressureRatio, n.Cd)).ToArray();
        var diagnostics = new
        {
            format = "cd-node-covariance-v1",
            dataClass = calibration.DataClass,
            source = calibration.SourceSha256,
            face,
            direction,
            points = plane.Select((n, i) => new { n.ApertureM, SolverOpeningFraction = pointsOpening[i], n.PressureRatio, n.Cd, StandardUncertainty = Math.Sqrt(cdCovariance[i][i]), n.Observed }).ToArray(),
            covariance = cdCovariance,
            parameterNames = parameterIndices.Select(i => calibration.Fit.Parameters[i].Name).ToArray()
        };
        double coverage = calibration.CoverageByFaceDirection.TryGetValue(face + "/" + direction, out double value) ? value : CoverageFraction(face, direction);
        var metadata = new DischargeMapMetadata(referenceArea, pressureConvention, direction,
            "opening_fraction,pressure_ratio,dimensionless", source, compatibleModel, calibration.DataClass)
        {
            DataSha256 = calibration.SourceSha256,
            ObservedCoverageFraction = coverage,
            NodeDiagnosticsJson = JsonSerializer.Serialize(diagnostics)
        };
        return new DischargeMap(metadata, points);
    }

    private static (double Low, double High, double T) Bracket(double[] grid, double value)
    {
        int hi = Array.BinarySearch(grid, value);
        if (hi >= 0) return (grid[hi], grid[hi], 0);
        hi = ~hi; int lo = hi - 1;
        if (lo < 0 || hi >= grid.Length) throw new ObservationDomainException("Map query is outside coverage.");
        return (grid[lo], grid[hi], (value - grid[lo]) / (grid[hi] - grid[lo]));
    }

    private static CdMapNode[] ValidateAndCopy(IReadOnlyList<CdMapNode> nodes)
    {
        if (nodes.Count == 0 || nodes.Any(n => !double.IsFinite(n.ApertureM) || n.ApertureM < 0 ||
            !double.IsFinite(n.PressureRatio) || n.PressureRatio <= 0 || n.PressureRatio > 1 ||
            !double.IsFinite(n.Cd) || n.Cd <= 0 || n.Cd > 1 || !(n.StandardUncertainty >= 0) || !double.IsFinite(n.StandardUncertainty) ||
            string.IsNullOrWhiteSpace(n.Face) || n.Direction is not ("forward" or "reverse")))
            throw new ArgumentException("Cd map nodes require physical coordinates, 0<Cd≤1, uncertainty ≥0, face and direction.");
        if (nodes.GroupBy(n => (n.ApertureM, n.PressureRatio, n.Direction, n.Face)).Any(g => g.Count() > 1)) throw new ArgumentException("Cd map node coordinates must be unique.");
        return nodes.ToArray();
    }
}

public sealed record GeometryMeasurement(string Name, double Value, string Unit);
public sealed record GeometryUncertaintyResult(IReadOnlyList<string> OutputNames, IReadOnlyList<double> Means,
    IReadOnlyList<IReadOnlyList<double>> Covariance, IReadOnlyList<IReadOnlyList<double>> Sensitivity,
    string Method, int Samples, int Seed);

public static class GeometryUncertaintyPropagation
{
    public static GeometryUncertaintyResult Linearize(IReadOnlyList<GeometryMeasurement> inputs, double[,] inputCovariance,
        Func<double[], double[]> map, IReadOnlyList<string> outputNames)
    {
        int n = inputs.Count; if (inputCovariance.GetLength(0) != n || inputCovariance.GetLength(1) != n) throw new ArgumentException("Geometry covariance dimension mismatch.");
        _ = CovarianceSubspace.Factor(inputCovariance);
        double[] x = inputs.Select(i => i.Value).ToArray(); double[] y = map(x);
        if (y.Length != outputNames.Count || y.Any(v => !double.IsFinite(v))) throw new ArgumentException("Geometry operator returned invalid outputs.");
        var j = new double[y.Length, n];
        for (int k = 0; k < n; k++)
        {
            double h = Math.Max(Math.Abs(x[k]) * 1e-5, 1e-9); double[] xp = (double[])x.Clone(), xm = (double[])x.Clone(); xp[k] += h; xm[k] -= h;
            double[] yp = map(xp), ym = map(xm);
            for (int r = 0; r < y.Length; r++) j[r, k] = (yp[r] - ym[r]) / (2 * h);
        }
        var cov = Multiply(Multiply(j, inputCovariance), Transpose(j));
        return new(outputNames, y, ToRows(cov), ToRows(j), "first-order covariance propagation JΣJᵀ", 0, 0);
    }

    public static GeometryUncertaintyResult MonteCarlo(IReadOnlyList<GeometryMeasurement> inputs, double[,] inputCovariance,
        Func<double[], double[]> map, IReadOnlyList<string> outputNames, int samples = 50000, int seed = 16016)
    {
        int n = inputs.Count; if (inputCovariance.GetLength(0) != n || inputCovariance.GetLength(1) != n || samples < 100) throw new ArgumentException("Invalid Monte Carlo dimensions or sample count.");
        var factor = CovarianceSubspace.Factor(inputCovariance); var rng = new Random(seed);
        double[] mean = new double[outputNames.Count]; var acc = new double[outputNames.Count, outputNames.Count];
        double[] x = inputs.Select(i => i.Value).ToArray(); int accepted = 0;
        for (int s = 0; s < samples; s++)
        {
            double[] z = Enumerable.Range(0, factor.Rank).Select(_ => Normal(rng)).ToArray(); double[] perturbation = factor.TransformStandardNormal(z); double[] draw = (double[])x.Clone();
            for (int i = 0; i < n; i++) draw[i] += perturbation[i];
            double[] y; try { y = map(draw); } catch (ObservationDomainException) { continue; }
            if (y.Length != outputNames.Count || y.Any(v => !double.IsFinite(v))) continue;
            accepted++;
            for (int i = 0; i < y.Length; i++) mean[i] += (y[i] - mean[i]) / accepted;
            for (int i = 0; i < y.Length; i++) for (int k = 0; k < y.Length; k++) acc[i, k] += (y[i] - mean[i]) * (y[k] - mean[k]);
        }
        if (accepted < samples * .95) throw new ObservationDomainException($"Geometry uncertainty propagation rejected {samples - accepted}/{samples} draws at physical domain boundaries.");
        var covariance = new double[outputNames.Count, outputNames.Count];
        for (int i = 0; i < mean.Length; i++) for (int j = 0; j < mean.Length; j++) covariance[i, j] = acc[i, j] / (accepted - 1);
        return new(outputNames, mean, ToRows(covariance), [], "seeded multivariate-normal Monte Carlo", accepted, seed);
    }

    private static double Normal(Random r) { double u1 = 1 - r.NextDouble(), u2 = 1 - r.NextDouble(); return Math.Sqrt(-2 * Math.Log(u1)) * Math.Cos(2 * Math.PI * u2); }
    private static double[,] Multiply(double[,] a, double[,] b) { var c=new double[a.GetLength(0),b.GetLength(1)]; for(int i=0;i<c.GetLength(0);i++)for(int k=0;k<a.GetLength(1);k++)for(int j=0;j<c.GetLength(1);j++)c[i,j]+=a[i,k]*b[k,j]; return c; }
    private static double[,] Transpose(double[,] a) { var b=new double[a.GetLength(1),a.GetLength(0)]; for(int i=0;i<a.GetLength(0);i++)for(int j=0;j<a.GetLength(1);j++)b[j,i]=a[i,j];return b; }
    private static IReadOnlyList<IReadOnlyList<double>> ToRows(double[,] a) => Enumerable.Range(0,a.GetLength(0)).Select(i=>(IReadOnlyList<double>)Enumerable.Range(0,a.GetLength(1)).Select(j=>a[i,j]).ToArray()).ToArray();
}

public sealed record ThermalStep(double DurationS, double GasTemperatureK, double AmbientTemperatureK, double? MeasuredHeatJ = null);
public sealed record ThermalParameters(double GasConductanceWPerK, double AmbientConductanceWPerK, double WallCapacityJPerK)
{
    public void Validate() { if (!(GasConductanceWPerK > 0) || !(AmbientConductanceWPerK > 0) || !(WallCapacityJPerK > 0) || !double.IsFinite(GasConductanceWPerK + AmbientConductanceWPerK + WallCapacityJPerK)) throw new ArgumentException("Thermal conductances and capacity must be positive and finite."); }
}
public sealed record ThermalPrediction(IReadOnlyList<double> WallTemperaturesK, IReadOnlyList<double> GasHeatJ, double EnergyResidualJ);

/// <summary>Exact piecewise-constant solution of C dTw/dt = Gi(Tg-Tw)-Ga(Tw-Ta).</summary>
public static class LumpedThermalOperator
{
    public static ThermalPrediction Predict(double initialWallTemperatureK, ThermalParameters p, IReadOnlyList<ThermalStep> steps)
    {
        p.Validate(); if (!(initialWallTemperatureK > 0) || steps.Count == 0) throw new ArgumentException("A measured positive initial wall temperature and at least one interval are required.");
        double tw = initialWallTemperatureK, heat = 0, energyResidual = 0; var temperatures = new List<double>(); var heats = new List<double>();
        foreach (var s in steps)
        {
            if (!(s.DurationS > 0) || !(s.GasTemperatureK > 0) || !(s.AmbientTemperatureK > 0) || !double.IsFinite(s.DurationS + s.GasTemperatureK + s.AmbientTemperatureK)) throw new ArgumentException("Thermal steps need positive, finite duration and temperatures.");
            double conductance = p.GasConductanceWPerK + p.AmbientConductanceWPerK;
            double equilibrium = (p.GasConductanceWPerK * s.GasTemperatureK + p.AmbientConductanceWPerK * s.AmbientTemperatureK) / conductance;
            double next = equilibrium + (tw - equilibrium) * Math.Exp(-conductance * s.DurationS / p.WallCapacityJPerK);
            double deltaStored = p.WallCapacityJPerK * (next - tw);
            double qGas = p.GasConductanceWPerK * ((s.GasTemperatureK - equilibrium) * s.DurationS -
                (tw - equilibrium) * p.WallCapacityJPerK / conductance * (1 - Math.Exp(-conductance * s.DurationS / p.WallCapacityJPerK)));
            double qAmbient = p.AmbientConductanceWPerK * ((equilibrium - s.AmbientTemperatureK) * s.DurationS +
                (tw - equilibrium) * p.WallCapacityJPerK / conductance * (1 - Math.Exp(-conductance * s.DurationS / p.WallCapacityJPerK)));
            heat += qGas; energyResidual += qGas - qAmbient - deltaStored;
            if (s.MeasuredHeatJ is double measured && !double.IsFinite(measured)) throw new ArgumentException("Measured thermal energy must be finite.");
            temperatures.Add(next); heats.Add(qGas); tw = next;
        }
        return new(temperatures, heats, energyResidual);
    }

    public static double SteadyWallTemperature(double gasTemperatureK, double ambientTemperatureK, ThermalParameters p)
    { p.Validate(); return (p.GasConductanceWPerK * gasTemperatureK + p.AmbientConductanceWPerK * ambientTemperatureK) / (p.GasConductanceWPerK + p.AmbientConductanceWPerK); }
}

public sealed record ThermalCalibrationRequest(string Name, double InitialWallTemperatureK,
    IReadOnlyList<ThermalStep> Steps, double TemperatureStandardUncertaintyK, double HeatStandardUncertaintyJ,
    ThermalParameters Initial, ThermalParameters Lower, ThermalParameters Upper, int Seed = 16016,
    int Starts = 8, int MaximumEvaluations = 5000, string DataClass = "analytical", string Source = "closed-form thermal bank",
    IReadOnlyList<double>? MeasuredWallTemperaturesK = null, string? SourceSha256 = null);
public sealed record ThermalCalibrationResult(CalibrationResult Fit, ThermalPrediction AtFit, int TemperatureObservations,
    int HeatObservations, string Interpretation, string? SourceSha256);

public static class LumpedThermalCalibrator
{
    public static ThermalCalibrationResult Fit(ThermalCalibrationRequest request, CancellationToken cancellation = default)
    {
        if (!(request.TemperatureStandardUncertaintyK > 0) || !(request.HeatStandardUncertaintyJ > 0) ||
            request.Steps.Count < 2 || request.Steps.Any(s => s.MeasuredHeatJ is null) ||
            request.MeasuredWallTemperaturesK is null || request.MeasuredWallTemperaturesK.Count != request.Steps.Count ||
            request.MeasuredWallTemperaturesK.Any(t => !(t > 0) || !double.IsFinite(t)))
            throw new ArgumentException("Thermal identification requires ≥2 transient intervals with wall-temperature and independent heat observations.");
        var names = new[] { "gasConductanceWPerK", "ambientConductanceWPerK", "wallCapacityJPerK" };
        var initials = new[] { request.Initial.GasConductanceWPerK, request.Initial.AmbientConductanceWPerK, request.Initial.WallCapacityJPerK };
        var lowers = new[] { request.Lower.GasConductanceWPerK, request.Lower.AmbientConductanceWPerK, request.Lower.WallCapacityJPerK };
        var uppers = new[] { request.Upper.GasConductanceWPerK, request.Upper.AmbientConductanceWPerK, request.Upper.WallCapacityJPerK };
        var parameters = names.Select((n, i) => new CalibrationParameter(n, initials[i], lowers[i], uppers[i])).ToArray();
        var observations = new List<CalibrationObservation>();
        for (int i = 0; i < request.Steps.Count; i++)
        {
            observations.Add(new($"interval:{i:D4}", "wall_temperature_k", 0, request.TemperatureStandardUncertaintyK, new Dictionary<string, double>()));
            observations.Add(new($"interval:{i:D4}", "gas_heat_j", request.Steps[i].MeasuredHeatJ!.Value, request.HeatStandardUncertaintyJ, new Dictionary<string, double>()));
        }
        var problem = new CalibrationProblem(request.Name, "physical-solver", parameters, observations,
            request.DataClass, request.Source);
        ThermalPrediction PredictAll(double[] x) => LumpedThermalOperator.Predict(request.InitialWallTemperatureK,
            new ThermalParameters(x[0], x[1], x[2]), request.Steps);
        double Predict(double[] x, CalibrationObservation o)
        {
            int i = int.Parse(o.Condition.AsSpan("interval:".Length), System.Globalization.CultureInfo.InvariantCulture);
            var result = PredictAll(x);
            return o.Observable == "wall_temperature_k" ? result.WallTemperaturesK[i] : result.GasHeatJ[i];
        }
        var measured = problem with { Observations = observations.Select(o => o.Observable == "wall_temperature_k"
            ? o with { Measured = request.MeasuredWallTemperaturesK[int.Parse(o.Condition.AsSpan("interval:".Length), System.Globalization.CultureInfo.InvariantCulture)] }
            : o).ToArray() };
        var fit = CalibrationEngine.Run(measured, Predict, request.Seed, request.Starts, request.MaximumEvaluations, cancellation: cancellation);
        var xfit = fit.Parameters.ToDictionary(p => p.Name, p => p.Value, StringComparer.Ordinal);
        var atFit = LumpedThermalOperator.Predict(request.InitialWallTemperatureK,
            new(xfit[names[0]], xfit[names[1]], xfit[names[2]]), request.Steps);
        return new(fit, atFit, request.Steps.Count, request.Steps.Count,
            "Stationary temperature identifies only Gi*Ga/(Gi+Ga). Independent heat plus transient wall thermometry can identify conductances and capacity, conditional on measured initial state and the lumped model.", request.SourceSha256);
    }
}

public sealed record ReedModalResponse(double NaturalFrequencyHz, double DampedFrequencyHz,
    Complex ComplianceMPerN, double StoredEnergyJ, double DissipatedEnergyJ, bool ContactFree);
public static class ReedModalOperator
{
    public static ReedModalResponse Harmonic(double massKg, double stiffnessNPerM, double dampingRatio,
        double frequencyHz, double forceAmplitudeN, double excitationCycles = 1, double maximumLiftM = double.PositiveInfinity)
    {
        if (!(massKg > 0) || !(stiffnessNPerM > 0) || dampingRatio < 0 || dampingRatio >= 1 || frequencyHz < 0 ||
            forceAmplitudeN < 0 || !(excitationCycles > 0) || !(maximumLiftM > 0) ||
            !double.IsFinite(massKg + stiffnessNPerM + dampingRatio + frequencyHz + forceAmplitudeN + excitationCycles))
            throw new ArgumentException("Leaf modal inputs must be finite and within the underdamped linear domain.");
        double omegaN = Math.Sqrt(stiffnessNPerM / massKg), omega = 2 * Math.PI * frequencyHz;
        double damping = 2 * dampingRatio * Math.Sqrt(massKg * stiffnessNPerM);
        Complex compliance = 1 / new Complex(stiffnessNPerM - massKg * omega * omega, damping * omega);
        double lift = (compliance * forceAmplitudeN).Magnitude;
        bool contactFree = lift < maximumLiftM;
        if (!contactFree) throw new ObservationDomainException("Linear reed modal operator is invalid after seat/stop contact.");
        double duration = excitationCycles / Math.Max(frequencyHz, 1e-30);
        double stored = .5 * stiffnessNPerM * lift * lift;
        double dissipated = Math.PI * damping * omega * lift * lift * duration;
        return new(omegaN / (2 * Math.PI), omegaN * Math.Sqrt(1 - dampingRatio * dampingRatio) / (2 * Math.PI),
            compliance, stored, dissipated, contactFree);
    }
}

public sealed record AcousticImpedance(double ReferenceImpedance, Complex LoadImpedance, Complex ReflectionCoefficient,
    double Ka, bool Passive);
public static class SinglePoleAcousticOperator
{
    public static AcousticImpedance Evaluate(double rhoKgM3, double soundSpeedMPerS, double areaM2,
        double ka, double delta, double beta, double maximumKa = .25)
    {
        if (!(rhoKgM3 > 0) || !(soundSpeedMPerS > 0) || !(areaM2 > 0) || !double.IsFinite(rhoKgM3 + soundSpeedMPerS + areaM2) ||
            !(delta > 0) || !(beta > 0) || !double.IsFinite(delta + beta) ||
            !double.IsFinite(ka) || !(maximumKa > 0 && maximumKa <= .25) || ka < 0 || ka > maximumKa)
            throw new ObservationDomainException("Acoustic load lies outside its positive-parameter or certified ka domain.");
        double radius = Math.Sqrt(areaM2 / Math.PI);
        var load = new LowFrequencyRadiationLoad(radius, rhoKgM3, soundSpeedMPerS, delta, beta);
        double z0 = load.CharacteristicImpedance;
        Complex z = load.ImpedanceAtAngularFrequency(ka * soundSpeedMPerS / radius);
        Complex gamma = AcousticModels.PressureReflectionCoefficient(z / z0);
        bool passive = z.Real >= -1e-12 * z0 && gamma.Magnitude <= 1 + 1e-12;
        return new(z0, z, gamma, ka, passive);
    }
}

public sealed record AcousticCalibrationObservation(string Id, double Ka, double ReflectionMagnitude,
    double EndCorrection, double MagnitudeUncertainty = .003, double EndCorrectionUncertainty = .020);
public sealed record AcousticCalibrationResult(CalibrationResult Fit, string SourceSha256,
    string DataClass, double MaximumKa, double CommonCorrelation, string Convention);
public sealed record AcousticCalibrationDataset(IReadOnlyList<AcousticCalibrationObservation> Observations, string SourceSha256);

public static class AcousticCalibrationCsv
{
    public static AcousticCalibrationDataset Read(string path, double maximumKa = .25)
    {
        var lines = File.ReadAllLines(path).Where(l => !string.IsNullOrWhiteSpace(l)).ToArray();
        if (lines.Length < 4 || !(maximumKa > 0 && maximumKa <= .25)) throw new InvalidDataException("Acoustic CSV is empty or outside the certified ka interval.");
        var headers = lines[0].Split(',').Select(h => h.Trim()).ToArray();
        int Index(string name) => Array.FindIndex(headers, h => h.Equals(name, StringComparison.OrdinalIgnoreCase));
        int ika = Index("ka"), imag = Index("modulo_R"), idelta = Index("delta_sobre_a"), isigMag = Index("sigma_digit_modulo"), isigDelta = Index("sigma_digit_delta_a");
        if (new[] { ika, imag, idelta, isigMag, isigDelta }.Any(i => i < 0)) throw new InvalidDataException("Acoustic CSV lacks ka, reflection magnitude, end correction, or digitization uncertainty columns.");
        double Number(string[] c, int i) => double.Parse(c[i], System.Globalization.CultureInfo.InvariantCulture);
        var obs = lines.Skip(1).Select((line, i) => (Cells: line.Split(',').Select(v => v.Trim()).ToArray(), Index: i))
            .Where(row => Number(row.Cells, ika) >= .03 && Number(row.Cells, ika) <= maximumKa)
            .Select(row => new AcousticCalibrationObservation($"point:{row.Index:D4}", Number(row.Cells, ika), Number(row.Cells, imag), Number(row.Cells, idelta),
                Math.Sqrt(Math.Pow(Number(row.Cells, ika) < .1 ? .001 : .003, 2) + Math.Pow(Number(row.Cells, isigMag), 2)),
                Math.Sqrt(.02 * .02 + Math.Pow(Number(row.Cells, isigDelta), 2)))).ToArray();
        return new(obs, Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(path))));
    }
}

public static class SinglePoleAcousticCalibrator
{
    public static AcousticCalibrationResult Fit(IReadOnlyList<AcousticCalibrationObservation> source,
        string sourceSha256, string dataClass = "experimental-digitized", double maximumKa = .25,
        double commonCorrelation = .5, bool fitMagnitudeBias = true, int seed = 16016, int starts = 8,
        int maximumEvaluations = 20000, CancellationToken cancellation = default)
    {
        if (source.Count < 3 || sourceSha256.Length != 64 || dataClass is not ("synthetic" or "experimental-raw" or "experimental-digitized" or "analytical") ||
            !(maximumKa > 0 && maximumKa <= .25) || commonCorrelation is < 0 or >= 1 ||
            source.Any(o => string.IsNullOrWhiteSpace(o.Id) || !(o.Ka >= .03 && o.Ka <= maximumKa) ||
                !double.IsFinite(o.Ka + o.ReflectionMagnitude + o.EndCorrection) || !(o.ReflectionMagnitude >= 0 && o.ReflectionMagnitude <= 1.1) ||
                !(o.MagnitudeUncertainty > 0) || !(o.EndCorrectionUncertainty > 0)))
            throw new ArgumentException("Acoustic calibration data or certified domain is invalid.");
        var parameters = new List<CalibrationParameter>
        {
            new("beta", .25, .005, 1.5), new("delta", .6133, .3, 1.1)
        };
        if (fitMagnitudeBias) parameters.Add(new("magnitudeBias", 0, -.02, .02));
        var observations = new List<CalibrationObservation>();
        foreach (var o in source)
        {
            observations.Add(new(o.Id, "reflectionMagnitude", o.ReflectionMagnitude, o.MagnitudeUncertainty, new Dictionary<string, double>()));
            observations.Add(new(o.Id, "endCorrection", o.EndCorrection, o.EndCorrectionUncertainty, new Dictionary<string, double>()));
        }
        CalibrationCovarianceBlock Block(string observable, Func<AcousticCalibrationObservation, double> sigma)
        {
            double[] s = source.Select(sigma).ToArray(); int n = s.Length;
            var matrix = Enumerable.Range(0, n).Select(i => (IReadOnlyList<double>)Enumerable.Range(0, n)
                .Select(j => s[i] * s[j] * (i == j ? 1 : commonCorrelation)).ToArray()).ToArray();
            return new("acoustic-common-" + observable, source.Select(o => new CalibrationCovarianceKey(o.Id, observable)).ToArray(), matrix);
        }
        var problem = new CalibrationProblem("single-pole-acoustic-load", "physical-solver", parameters, observations,
            dataClass, "complex acoustic reflection series", sourceSha256,
            [Block("reflectionMagnitude", o => o.MagnitudeUncertainty), Block("endCorrection", o => o.EndCorrectionUncertainty)]);
        double Predict(double[] x, CalibrationObservation o)
        {
            var record = source.Single(v => v.Id == o.Condition);
            double beta = x[0], delta = x[1], ka = record.Ka;
            Complex zn = Complex.ImaginaryOne * delta * ka / (1 + Complex.ImaginaryOne * beta * ka / delta);
            Complex gamma = (zn - 1) / (zn + 1);
            return o.Observable == "reflectionMagnitude" ? gamma.Magnitude + (fitMagnitudeBias ? x[2] : 0) : -Complex.Log(-gamma).Imaginary / (2 * ka);
        }
        var fit = CalibrationEngine.Run(problem, Predict, seed, starts, maximumEvaluations, cancellation: cancellation);
        return new(fit, sourceSha256, dataClass, maximumKa, commonCorrelation,
            "Z/Z0=i*delta*ka/(1+i*beta*ka/delta); Gamma=(Z-Z0)/(Z+Z0); fitted reflection magnitude and nondimensional end correction; low-k cutoff 0.03");
    }
}

public sealed record RefinementRun(string Label, string SpatialResolution, string TemporalResolution,
    string PeriodicTolerance, IReadOnlyDictionary<string, double> Observables);
public sealed record ObservableRefinement(string Observable, double ReferenceValue,
    IReadOnlyDictionary<string, double> Deviations, double MaximumPairwiseNumericalDifference,
    double ExperimentalStandardUncertainty, double NumericalToExperimentalRatio);
public sealed record RefinementCampaignResult(IReadOnlyList<ObservableRefinement> Observables,
    IReadOnlyDictionary<string, double> PerObservableBudgetSigma, string Method);

public static class RefinementCampaigns
{
    /// <summary>Separates numerical spread over declared discretization/periodicity runs from measurement uncertainty.</summary>
    public static RefinementCampaignResult Compare(IReadOnlyList<RefinementRun> runs,
        IReadOnlyDictionary<string, double> experimentalStandardUncertainties, IReadOnlyDictionary<string, double>? maximumNumericalBudgetSigma = null)
    {
        if (runs.Count < 2 || runs.Select(r => r.Label).Distinct(StringComparer.Ordinal).Count() != runs.Count)
            throw new ArgumentException("A refinement comparison requires at least two uniquely named runs.");
        string[] common = runs.SelectMany(r => r.Observables.Keys).Distinct(StringComparer.Ordinal)
            .Where(k => runs.All(r => r.Observables.ContainsKey(k))).Order(StringComparer.Ordinal).ToArray();
        var outputs = new List<ObservableRefinement>(); var budget = new Dictionary<string, double>(StringComparer.Ordinal);
        foreach (string key in common)
        {
            double[] values = runs.Select(r => r.Observables[key]).ToArray();
            if (values.Any(v => !double.IsFinite(v)) || !experimentalStandardUncertainties.TryGetValue(key, out double sigma) || !(sigma > 0) || !double.IsFinite(sigma))
                throw new ArgumentException($"Observable {key} has nonfinite runs or lacks its independent experimental uncertainty.");
            double reference = values[^1]; var deviations = runs.Select((r, i) => (r.Label, D: values[i] - reference)).ToDictionary(q => q.Label, q => q.D, StringComparer.Ordinal);
            double spread = values.Max() - values.Min(); double ratio = spread / sigma;
            outputs.Add(new(key, reference, deviations, spread, sigma, ratio));
            budget[key] = maximumNumericalBudgetSigma is not null && maximumNumericalBudgetSigma.TryGetValue(key, out double limit) ? limit : 0.3;
        }
        if (outputs.Count == 0) throw new ArgumentException("Refinement runs have no common observables.");
        return new(outputs, budget, "Maximum pairwise spread across explicit spatial, temporal, periodic, and joint refinement runs; experimental uncertainty remains a separate declared input.");
    }
}
