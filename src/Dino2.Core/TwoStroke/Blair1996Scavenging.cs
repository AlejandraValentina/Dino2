namespace Dino2.Core.TwoStroke;

/// <summary>Published 1996 Blair scavenging fits and their constant-state bank derivatives.</summary>
public static class Blair1996Scavenging
{
    public enum ReferenceFit { Scre, Yamaha6, Yamaha12, Yamaha14 }

    public readonly record struct Fit(double K0, double K1, double K2);
    public readonly record struct State(double DeliveryRatioVolume, double ScavengingEfficiencyVolume,
        double TrappingEfficiencyVolume, double FreshExhaustPurityVolume, bool WithinPhysicalBounds);

    public static Fit Coefficients(ReferenceFit fit) => fit switch
    {
        ReferenceFit.Scre => new(.016182, -1.1682, -.28773),
        ReferenceFit.Yamaha6 => new(.031655, -1.0587, -.16814),
        ReferenceFit.Yamaha12 => new(-.014568, -.84285, -.28438),
        ReferenceFit.Yamaha14 => new(.029204, -1.0508, -.34226),
        _ => throw new ArgumentOutOfRangeException(nameof(fit))
    };

    /// <summary>
    /// Evaluates SEv=1-exp(g), g=K0+K1*SRv+K2*SRv². The fresh purity follows from
    /// dSEv/dSRv=1-Pi_e, hence Pi_e=1+g'*exp(g); the printed minus sign in Eq. 3.3.12
    /// is inconsistent with both this balance and the derivative of Eq. 3.3.4.
    /// Published fits are returned unclamped so their invalid extrapolation is visible.
    /// </summary>
    public static State Evaluate(ReferenceFit fit, double deliveryRatioVolume)
    {
        if (!(deliveryRatioVolume >= 0) || !double.IsFinite(deliveryRatioVolume))
            throw new ArgumentOutOfRangeException(nameof(deliveryRatioVolume));
        var (k0, k1, k2) = Coefficients(fit);
        double g = k0 + k1 * deliveryRatioVolume + k2 * deliveryRatioVolume * deliveryRatioVolume;
        double exp = Math.Exp(g);
        double se = 1 - exp;
        double purity = 1 + (k1 + 2 * k2 * deliveryRatioVolume) * exp;
        double te = deliveryRatioVolume > 0 ? se / deliveryRatioVolume : double.NaN;
        bool valid = double.IsFinite(se + purity + te) && se >= 0 && se <= Math.Min(1, deliveryRatioVolume) &&
            te is >= 0 and <= 1 && purity is >= 0 and <= 1;
        return new(deliveryRatioVolume, se, te, purity, valid);
    }

    public static State PerfectMixing(double deliveryRatioVolume)
    {
        if (!(deliveryRatioVolume >= 0) || !double.IsFinite(deliveryRatioVolume))
            throw new ArgumentOutOfRangeException(nameof(deliveryRatioVolume));
        double se = 1 - Math.Exp(-deliveryRatioVolume);
        return new(deliveryRatioVolume, se, deliveryRatioVolume > 0 ? se / deliveryRatioVolume : double.NaN,
            se, true);
    }

    public static State PerfectDisplacement(double deliveryRatioVolume)
    {
        if (!(deliveryRatioVolume >= 0) || !double.IsFinite(deliveryRatioVolume))
            throw new ArgumentOutOfRangeException(nameof(deliveryRatioVolume));
        double se = Math.Min(deliveryRatioVolume, 1);
        double purity = deliveryRatioVolume < 1 ? 0 : 1;
        return new(deliveryRatioVolume, se, deliveryRatioVolume > 0 ? se / deliveryRatioVolume : double.NaN,
            purity, true);
    }

    /// <summary>Converts a fresh volume share to mass share at common pressure using ideal-gas densities.</summary>
    public static double VolumeShareToMassShare(double freshVolumeShare, double freshGasConstant,
        double freshTemperatureK, double residualGasConstant, double residualTemperatureK)
    {
        if (freshVolumeShare is < 0 or > 1 || !(freshGasConstant > 0) || !(residualGasConstant > 0) ||
            !(freshTemperatureK > 0) || !(residualTemperatureK > 0) ||
            !double.IsFinite(freshVolumeShare + freshGasConstant + freshTemperatureK + residualGasConstant + residualTemperatureK))
            throw new ArgumentOutOfRangeException(nameof(freshVolumeShare));
        double freshDensityFactor = freshVolumeShare / (freshGasConstant * freshTemperatureK);
        double residualDensityFactor = (1 - freshVolumeShare) / (residualGasConstant * residualTemperatureK);
        double total = freshDensityFactor + residualDensityFactor;
        return total > 0 ? freshDensityFactor / total : 0;
    }
}
