using Dino2.Core.FourStroke;
using System.Text.Json.Serialization;

namespace Dino2.Core.TwoStroke;

[JsonConverter(typeof(JsonStringEnumConverter<ScavengingEvidence>))]
public enum ScavengingEvidence { Measured, Derived, Estimated, Cfd }

public sealed record ScavengingProfileSource(string Reference, ScavengingEvidence Evidence,
    double StandardUncertaintySe, string? Method = null, string? Sha256 = null);

public sealed record ScavengingCurvePoint(double Sr, double Se);

/// <summary>Analytical reference closures for the equal-volume scavenging bank.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<ScavengingReferenceModel>))]
public enum ScavengingReferenceModel { PerfectMixing, PerfectDisplacement, DisplacementThenMixing }

/// <summary>
/// Explicit ideal/reference scavenging law. These limits are useful for bounds and sensitivity
/// studies; they are not a geometry-derived or experimentally validated cylinder profile.
/// </summary>
public sealed record ScavengingReference(ScavengingReferenceModel Model,
    double PerfectDisplacementSr = 0, double DirectShortCircuitFraction = 0, double MaximumSr = 2)
{
    public TwoStrokeBlairProfile BuildProfile()
    {
        if (!Enum.IsDefined(Model) || !(MaximumSr is >= .01 and <= 10) ||
            !(PerfectDisplacementSr >= 0) || !double.IsFinite(PerfectDisplacementSr) ||
            !(DirectShortCircuitFraction is >= 0 and < 1) || !double.IsFinite(DirectShortCircuitFraction))
            throw new ArgumentException("El cierre de referencia requiere parámetros finitos y dominio SR válido.");
        if (Model == ScavengingReferenceModel.DisplacementThenMixing &&
            !(PerfectDisplacementSr > 0 && PerfectDisplacementSr <= (1 - DirectShortCircuitFraction) * MaximumSr))
            throw new ArgumentException("SRpd debe ser positivo y alcanzable dentro del dominio después del cortocircuito declarado.");

        const double step = .001;
        var curve = new List<ScavengingCurvePoint>((int)Math.Ceiling(MaximumSr / step) + 1) { new(0, 0) };
        int count = (int)Math.Ceiling(MaximumSr / step);
        for (int i = 1; i <= count; i++)
        {
            double sr = Math.Min(MaximumSr, i * step);
            double effective = (1 - DirectShortCircuitFraction) * sr;
            double se = Model switch
            {
                ScavengingReferenceModel.PerfectMixing => 1 - Math.Exp(-effective),
                ScavengingReferenceModel.PerfectDisplacement => Math.Min(effective, 1),
                ScavengingReferenceModel.DisplacementThenMixing => effective <= PerfectDisplacementSr
                    ? effective
                    : 1 - (1 - PerfectDisplacementSr) * Math.Exp(-(effective - PerfectDisplacementSr)),
                _ => throw new ArgumentOutOfRangeException(nameof(Model))
            };
            curve.Add(new(sr, se));
        }
        string parameters = Model == ScavengingReferenceModel.DisplacementThenMixing
            ? FormattableString.Invariant($"; SRpd={PerfectDisplacementSr:R}; shortCircuit={DirectShortCircuitFraction:R}")
            : FormattableString.Invariant($"; shortCircuit={DirectShortCircuitFraction:R}");
        var profile = new TwoStrokeBlairProfile($"reference-{Model.ToString().ToLowerInvariant()}",
            new($"Analytical equal-volume limit ({Model}){parameters}", ScavengingEvidence.Derived, 0,
                "Closed-form benchmark; not an engine calibration or experimental uncertainty"),
            MaximumSr, Curve: curve);
        profile.Validate();
        return profile;
    }
}

/// <summary>Routing used to generate a geometric bench curve at equal volumes.</summary>
public sealed record GeometricBlairRouting(double DisplacementCapacity, double DirectBypass);

/// <summary>Auxiliary CFD observables and provenance retained alongside the directly tabulated SEv curve.</summary>
public sealed record CfdScavengingCharacterization(
    IReadOnlyList<ScavengingCurvePoint>? ExhaustPurity = null,
    IReadOnlyList<ScavengingCurvePoint>? TrappingEfficiency = null,
    IReadOnlyList<ScavengingCurvePoint>? ShortCircuit = null,
    IReadOnlyList<ScavengingCurvePoint>? TracerEvolution = null,
    string? Geometry = null, string? Conditions = null, string? ApplicationDomain = null,
    string? Uncertainty = null, string? Resolution = null, string? Verification = null,
    string? Validation = null, string? Provenance = null);

/// <summary>Frozen cylinder characterization. A table uses direct bypass and a protected displacement
/// inventory as its conservative realization in the equal-volume rig.</summary>
public sealed record TwoStrokeBlairProfile(string Id, ScavengingProfileSource Source, double MaximumSr,
    Blair1990Scavenging.Parameters? Incremental = null, IReadOnlyList<ScavengingCurvePoint>? Curve = null,
    CfdScavengingCharacterization? Cfd = null)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public GeometricBlairRouting? GeometricRouting { get; init; }
    public static TwoStrokeBlairProfile Yamaha14 => new("yamaha14-muse",
        new("Blair 1996 Fig. 3.16 and Muse profile_db.py", ScavengingEvidence.Derived, .02,
            "Constrained Blair 1990 reconstruction; rounded SRM and SCPD from the profile bank"), 1.8,
        new Blair1990Scavenging.Parameters(.927, 0, .116, 0, 1));

    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(Id) || Source is null || string.IsNullOrWhiteSpace(Source.Reference) ||
            !Enum.IsDefined(Source.Evidence) || !(Source.StandardUncertaintySe >= 0 && Source.StandardUncertaintySe <= 1) ||
            !(MaximumSr >= .01 && MaximumSr <= 10) || (Incremental is null) == (Curve is null))
            throw new ArgumentException("El perfil de barrido requiere procedencia, incertidumbre, dominio y una representación.");
        if (Source.Sha256 is { } digest && (digest.Length != 64 || !digest.All(Uri.IsHexDigit)))
            throw new ArgumentException("SHA-256 del perfil de barrido inválido.");
        if (GeometricRouting is { } route && (Curve is null ||
            !(route.DisplacementCapacity is >= 0 and <= 1 && route.DirectBypass is >= 0 and < 1 &&
              route.DirectBypass <= route.DisplacementCapacity)))
            throw new ArgumentException("La ruta geométrica requiere una curva y accesos válidos.");
        if (Incremental is { } parameters)
        {
            // S is piecewise affine, so its maximum is attained at an endpoint of one of its segments.
            if (Blair1990Scavenging.PlanIncrement(parameters, MaximumSr, 1).ShortCircuitFraction > 1)
                throw new ArgumentException("La ley de cortocircuito supera el suministro en el dominio declarado.");
            var states = Blair1990Scavenging.Integrate(parameters, .001, MaximumSr);
            if (states.Any(s => !(s.ExhaustFreshPurity is >= -1e-12 and <= 1.000000000001) ||
                s.ScavengingEfficiency < -1e-12 || s.ScavengingEfficiency > Math.Min(1, s.ScavengeRatio) + 1e-12))
                throw new ArgumentException("El perfil incremental produce inventarios o purezas inadmisibles.");
            return;
        }
        if (Curve is not { Count: >= 2 } curve || curve[0] != new ScavengingCurvePoint(0, 0) ||
            curve[^1].Sr != MaximumSr)
            throw new ArgumentException("La curva requiere origen residual puro y cobertura de todo el dominio.");
        for (int i = 1; i < curve.Count; i++)
        {
            var a = curve[i - 1];
            var b = curve[i];
            double delta = b.Se - a.Se;
            if (!(b.Sr > a.Sr && b.Se <= 1 && delta >= 0 && delta <= b.Sr - a.Sr))
                throw new ArgumentException("La curva SEv requiere inventarios positivos y pureza saliente entre cero y uno.");
        }
        if (Cfd is { } cfd)
        {
            ValidateObservable(cfd.ExhaustPurity, "pureza", 0, 1, monotone: false);
            ValidateObservable(cfd.TrappingEfficiency, "eficiencia de atrapamiento", 0, 1, monotone: false);
            ValidateObservable(cfd.ShortCircuit, "cortocircuito", 0, 1, monotone: false);
            ValidateObservable(cfd.TracerEvolution, "evolución del trazador", 0, 1, monotone: false);
        }
    }

    private static void ValidateObservable(IReadOnlyList<ScavengingCurvePoint>? points, string name,
        double minimum, double maximum, bool monotone)
    {
        if (points is null) return;
        if (points.Count == 0) throw new ArgumentException($"La tabla de {name} está vacía.");
        for (int i = 0; i < points.Count; i++)
        {
            var p = points[i];
            if (!double.IsFinite(p.Sr + p.Se) || p.Sr < 0 || p.Se < minimum || p.Se > maximum ||
                (i > 0 && (p.Sr <= points[i - 1].Sr || (monotone && p.Se < points[i - 1].Se))))
                throw new ArgumentException($"Tabla de {name}: dato inválido en la fila {i + 1}; se preservan los datos originales y no se corrigen automáticamente.");
        }
    }

    internal (double Displacement, double Bypass) Route(double sr)
    {
        if (!(sr >= 0 && sr <= MaximumSr))
            throw new ModelDomainException($"Perfil {Id}: SR={sr:G6} fuera del dominio [0, {MaximumSr:G6}].");
        if (Incremental is { } parameters)
        {
            var plan = Blair1990Scavenging.PlanIncrement(parameters, sr, 1);
            return (plan.DisplacementFraction, plan.ShortCircuitFraction);
        }
        var curve = Curve!;
        int lo = 0, hi = curve.Count - 1;
        while (hi - lo > 1)
        {
            int mid = (hi + lo) / 2;
            if (curve[mid].Sr <= sr) lo = mid; else hi = mid;
        }
        double interval = curve[hi].Sr - curve[lo].Sr;
        if (GeometricRouting is { } routing)
        {
            double fraction = 1 - routing.DirectBypass;
            double remaining = routing.DisplacementCapacity - fraction * curve[lo].Sr;
            return (Math.Clamp(remaining / (fraction * interval), 0, 1), routing.DirectBypass);
        }
        return (1, 1 - (curve[hi].Se - curve[lo].Se) / interval);
    }

    /// <summary>Fits the same two-parameter family as Muse on a declared, admissible B96 interval.</summary>
    public static TwoStrokeBlairProfile Reconstruct(string id, string reference, double k0, double k1, double k2,
        double fitMinimumSr, double fitMaximumSr, double maximumSr, double standardUncertaintySe)
    {
        if (!(fitMinimumSr >= 0 && fitMinimumSr < fitMaximumSr && fitMaximumSr <= maximumSr && maximumSr <= 10))
            throw new ArgumentException("Intervalo de reconstrucción inválido.");
        const double step = .005;
        var samples = Enumerable.Range(0, (int)Math.Floor(fitMaximumSr / step))
            .Select(i => (i + 1) * step).Where(sr => sr >= fitMinimumSr).Select(sr =>
            {
                double residual = Math.Exp(k0 + k1 * sr + k2 * sr * sr);
                double se = 1 - residual;
                double purity = 1 + (k1 + 2 * k2 * sr) * residual;
                if (!(se >= 0 && se <= Math.Min(1, sr) && purity >= 0 && purity <= 1))
                    throw new ArgumentException($"Ajuste Blair 1996 fuera del dominio físico en SR={sr:G6}.");
                return (Index: (int)Math.Round(sr / step) - 1, Se: se);
            }).ToArray();
        if (samples.Length < 3) throw new ArgumentException("Intervalo insuficiente para reconstruir el perfil.");
        static Blair1990Scavenging.Parameters Params(double m, double s) => new(m, 0, s, 0, 1);
        double Error(double m, double s)
        {
            if (m is < .2 or > 1.8 || s is < 0 or > .6) return double.PositiveInfinity;
            var states = Blair1990Scavenging.Integrate(Params(m, s), step, fitMaximumSr);
            return samples.Average(point => Math.Pow(states[point.Index].ScavengingEfficiency - point.Se, 2));
        }
        double bestM = .8, bestS = .05, error = Error(bestM, bestS);
        for (double increment = .1; increment >= .0005; increment *= .5)
        {
            bool improved;
            do
            {
                improved = false;
                double centerM = bestM, centerS = bestS;
                for (int i = -1; i <= 1; i++)
                    for (int j = -1; j <= 1; j++)
                    {
                        double m = centerM + i * increment, s = centerS + j * increment;
                        double candidate = Error(m, s);
                        if (candidate >= error) continue;
                        (bestM, bestS, error, improved) = (m, s, candidate, true);
                    }
            } while (improved);
        }
        var profile = new TwoStrokeBlairProfile(id,
            new(reference, ScavengingEvidence.Derived, standardUncertaintySe,
                FormattableString.Invariant($"B96 to B90; fit SR {fitMinimumSr:R}–{fitMaximumSr:R}; SEv RMSE {Math.Sqrt(error):G6}")),
            maximumSr, Params(bestM, bestS));
        profile.Validate();
        return profile;
    }
}
