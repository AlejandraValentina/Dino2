namespace Dino2.Core.TwoStroke;

/// <summary>Conservative fixed-volume reproduction of Blair 1990 ProgList 3.2.</summary>
public static class Blair1990Scavenging
{
    private const double CurveStep = .001;
    public readonly record struct Parameters(double ScavengeRatioAtZeroDisplacement, double PerfectDisplacementPeriod,
        double ShortCircuitAtPerfectDisplacementEnd, double ShortCircuitAtOne, double MaximumDisplacement);

    public readonly record struct State(double ScavengeRatio, double FreshVolume, double MixedVolume,
        double DisplacementVolume, double CumulativeFreshExhaust, double CumulativeShortCircuit,
        double ScavengingEfficiency, double TrappingEfficiency, double ExhaustFreshPurity,
        double DisplacementFraction, double ShortCircuitFraction);

    public readonly record struct MechanismIncrement(double SuppliedVolume, double ShortCircuitVolume,
        double RemainingVolume, double DisplacementVolume, double MixingInputVolume,
        double DisplacementFraction, double ShortCircuitFraction);

    public static Parameters Scre { get; } = new(.74, 0, 0, 0, 1);
    public static Parameters Yamaha6 { get; } = new(.68, 0, .17, 0, 1);
    private static readonly Lazy<State[]> ScreCurve = new(() => Integrate(Scre, CurveStep, 3).ToArray());
    private static readonly Lazy<State[]> Yamaha6Curve = new(() => Integrate(Yamaha6, CurveStep, 3).ToArray());

    /// <summary>Piecewise-linear look-up of the original isobaric/isothermal incremental-bank exhaust purity.</summary>
    public static double ExhaustFreshVolumePurityAt(Parameters p, double scavengeRatio)
    {
        if (!double.IsFinite(scavengeRatio)) throw new ArgumentOutOfRangeException(nameof(scavengeRatio));
        if (scavengeRatio <= 0) return 0;
        State[] curve = p == Scre ? ScreCurve.Value : p == Yamaha6 ? Yamaha6Curve.Value :
            Integrate(p, CurveStep, 3).ToArray();
        if (scavengeRatio > curve[^1].ScavengeRatio)
            throw new ArgumentOutOfRangeException(nameof(scavengeRatio), "The Blair 1990 bank is tabulated only through SR=3.");
        int lower = Math.Clamp((int)Math.Floor(scavengeRatio / CurveStep) - 1, 0, curve.Length - 1);
        State a = curve[lower];
        if (scavengeRatio <= a.ScavengeRatio) return a.ExhaustFreshPurity;
        State b = curve[lower + 1];
        double weight = (scavengeRatio - a.ScavengeRatio) / (b.ScavengeRatio - a.ScavengeRatio);
        return a.ExhaustFreshPurity + weight * (b.ExhaustFreshPurity - a.ExhaustFreshPurity);
    }

    /// <summary>Converts fresh exhaust volume purity to mass share from the two donor states at common pressure.</summary>
    public static double VolumePurityToMassShare(double freshVolumePurity, double freshGasConstant,
        double freshTemperatureK, double residualGasConstant, double residualTemperatureK)
    {
        if (freshVolumePurity is < 0 or > 1 || !(freshGasConstant > 0) || !(residualGasConstant > 0) ||
            !(freshTemperatureK > 0) || !(residualTemperatureK > 0) ||
            !double.IsFinite(freshVolumePurity + freshGasConstant + residualGasConstant + freshTemperatureK + residualTemperatureK))
            throw new ArgumentOutOfRangeException(nameof(freshVolumePurity));
        double freshDensityFactor = freshVolumePurity / (freshGasConstant * freshTemperatureK);
        double residualDensityFactor = (1 - freshVolumePurity) / (residualGasConstant * residualTemperatureK);
        return freshDensityFactor / (freshDensityFactor + residualDensityFactor);
    }

    public static MechanismIncrement PlanIncrement(Parameters p, double scavengeRatio,
        double increment, bool reproduceBasicRegularization = true)
    {
        Validate(p, increment, Math.Max(scavengeRatio + increment, increment));
        if (scavengeRatio < 0 || !double.IsFinite(scavengeRatio))
            throw new ArgumentOutOfRangeException(nameof(scavengeRatio));
        double srpd = p.PerfectDisplacementPeriod;
        double srm = p.ScavengeRatioAtZeroDisplacement;
        if (reproduceBasicRegularization && srpd == 0) srpd = .0001;
        if (srm <= srpd) srm = srpd + .0001;
        double y = scavengeRatio <= srpd ? p.MaximumDisplacement :
            p.MaximumDisplacement * (scavengeRatio - srm) / (srpd - srm);
        if (scavengeRatio >= srm) y = 0;
        y = Math.Clamp(y, 0, 1);
        double s = scavengeRatio <= srpd ? p.ShortCircuitAtPerfectDisplacementEnd :
            p.ShortCircuitAtPerfectDisplacementEnd +
            (p.ShortCircuitAtOne - p.ShortCircuitAtPerfectDisplacementEnd) *
            (scavengeRatio - srpd) / (1 - srpd);
        s = Math.Max(0, s);
        double bypass = s * increment;
        double remaining = increment - bypass;
        double displacement = y * remaining;
        double mixing = (1 - y) * remaining;
        return new(increment, bypass, remaining, displacement, mixing, y, s);
    }

    /// <summary>
    /// Starts with unit residual volume and advances with explicit donor-state updates.
    /// With SRPD=0 the BASIC listing first substitutes 0.0001; reproduceBasicRegularization
    /// enables that documented convention. false uses the continuous limiting Y law directly.
    /// </summary>
    public static IReadOnlyList<State> Integrate(Parameters p, double increment = .001,
        double maximumScavengeRatio = 1.4, bool reproduceBasicRegularization = true)
    {
        Validate(p, increment, maximumScavengeRatio);
        int stepCount = (int)Math.Ceiling(maximumScavengeRatio / increment - 1e-12);
        var result = new List<State>(stepCount);
        double sr = 0, mixedVolume = 1, displacementVolume = 0, mixedFresh = 0;
        double freshExhaust = 0, shortCircuit = 0;
        for (int step = 0; step < stepCount && sr < maximumScavengeRatio - 1e-14; step++)
        {
            double dsr = Math.Min(increment, maximumScavengeRatio - sr);
            var plan = PlanIncrement(p, sr, dsr, reproduceBasicRegularization);
            double bypass = plan.ShortCircuitVolume;
            double remaining = plan.RemainingVolume;
            double displacement = plan.DisplacementVolume;
            double mixingInput = plan.MixingInputVolume;
            if (displacement > mixedVolume + 1e-12 || remaining > mixedVolume + 1e-12)
                throw new InvalidOperationException("Blair 1990 exhausted its residual/mixed-volume donor.");

            // BASIC uses prior-step SEM for exhaust purity and the fresh fraction removed.
            double donorPurity = mixedVolume > 0 ? mixedFresh / mixedVolume : 0;
            double freshFromMix = donorPurity * remaining;
            double freshOut = bypass + freshFromMix;
            mixedVolume -= displacement;
            displacementVolume += displacement;
            mixedFresh += mixingInput - freshFromMix;
            freshExhaust += freshOut;
            shortCircuit += bypass;
            sr += dsr;

            double freshTotal = displacementVolume + mixedFresh;
            double se = freshTotal;
            double purity = dsr > 0 ? freshOut / dsr : 0;
            result.Add(new(sr, freshTotal, mixedVolume, displacementVolume, freshExhaust, shortCircuit,
                se, se / sr, purity, plan.DisplacementFraction, plan.ShortCircuitFraction));
        }
        return result;
    }

    private static void Validate(Parameters p, double increment, double maximum)
    {
        if (!(p.ScavengeRatioAtZeroDisplacement > 0) || p.PerfectDisplacementPeriod is < 0 or >= 1 ||
            p.ShortCircuitAtPerfectDisplacementEnd is < 0 or > 1 || p.ShortCircuitAtOne is < 0 or > 1 ||
            p.MaximumDisplacement is < 0 or > 1 || !double.IsFinite(p.ScavengeRatioAtZeroDisplacement +
            p.PerfectDisplacementPeriod + p.ShortCircuitAtPerfectDisplacementEnd + p.ShortCircuitAtOne + p.MaximumDisplacement) ||
            !(increment > 0) || !(maximum > 0) || !double.IsFinite(increment + maximum) || maximum > 100)
            throw new ArgumentOutOfRangeException(nameof(p), "Invalid Blair 1990 parameters or integration range.");
    }
}
