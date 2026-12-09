namespace Dino2.Core.TwoStroke;

/// <summary>Conservative fixed-volume reproduction of Blair 1990 ProgList 3.2.</summary>
public static class Blair1990Scavenging
{
    public readonly record struct Parameters(double ScavengeRatioAtZeroDisplacement, double PerfectDisplacementPeriod,
        double ShortCircuitAtPerfectDisplacementEnd, double ShortCircuitAtOne, double MaximumDisplacement);

    public readonly record struct State(double ScavengeRatio, double FreshVolume, double MixedVolume,
        double DisplacementVolume, double CumulativeFreshExhaust, double CumulativeShortCircuit,
        double ScavengingEfficiency, double TrappingEfficiency, double ExhaustFreshPurity,
        double DisplacementFraction, double ShortCircuitFraction);

    public static Parameters Scre { get; } = new(.74, 0, 0, 0, 1);
    public static Parameters Yamaha6 { get; } = new(.68, 0, .17, 0, 1);

    /// <summary>
    /// Starts with unit residual volume and advances with explicit donor-state updates.
    /// With SRPD=0 the BASIC listing first substitutes 0.0001; reproduceBasicRegularization
    /// enables that documented convention. false uses the continuous limiting Y law directly.
    /// </summary>
    public static IReadOnlyList<State> Integrate(Parameters p, double increment = .001,
        double maximumScavengeRatio = 1.4, bool reproduceBasicRegularization = true)
    {
        Validate(p, increment, maximumScavengeRatio);
        double srpd = p.PerfectDisplacementPeriod;
        double srm = p.ScavengeRatioAtZeroDisplacement;
        if (reproduceBasicRegularization && srpd == 0) srpd = .0001;
        if (srm <= srpd) srm = srpd + .0001;
        int stepCount = (int)Math.Ceiling(maximumScavengeRatio / increment - 1e-12);
        var result = new List<State>(stepCount);
        double sr = 0, mixedVolume = 1, displacementVolume = 0, mixedFresh = 0;
        double freshExhaust = 0, shortCircuit = 0;
        for (int step = 0; step < stepCount && sr < maximumScavengeRatio - 1e-14; step++)
        {
            double dsr = Math.Min(increment, maximumScavengeRatio - sr);
            double y = sr <= srpd ? p.MaximumDisplacement : p.MaximumDisplacement * (sr - srm) / (srpd - srm);
            if (sr >= srm) y = 0;
            y = Math.Clamp(y, 0, 1);
            double s = sr <= srpd ? p.ShortCircuitAtPerfectDisplacementEnd :
                p.ShortCircuitAtPerfectDisplacementEnd +
                (p.ShortCircuitAtOne - p.ShortCircuitAtPerfectDisplacementEnd) * (sr - srpd) / (1 - srpd);
            s = Math.Max(0, s); // BASIC's IF SS<0 THEN SS=0; deliberately no upper clamp.

            double bypass = s * dsr;
            double remaining = dsr - bypass;
            double displacement = y * remaining;
            double mixingInput = (1 - y) * remaining;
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
                se, se / sr, purity, y, s));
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
