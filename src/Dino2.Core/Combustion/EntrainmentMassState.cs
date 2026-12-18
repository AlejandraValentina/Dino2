namespace Dino2.Core.Combustion;

/// <summary>
/// Extensive mass state for a two-step entrainment/burn-up model.
/// EntrainedKg is cumulative mixture crossing the front; BurnedKg is the
/// cumulative part consumed by the finite-rate burn-up process.
/// </summary>
public sealed record EntrainmentMassState(double AvailableKg, double EntrainedKg, double BurnedKg)
{
    public double PendingBurnKg => EntrainedKg - BurnedKg;
    public double UnentrainedKg => AvailableKg - EntrainedKg;

    public void Validate()
    {
        if (!double.IsFinite(AvailableKg) || !double.IsFinite(EntrainedKg) || !double.IsFinite(BurnedKg) ||
            AvailableKg < 0 || BurnedKg < 0 || BurnedKg > EntrainedKg || EntrainedKg > AvailableKg)
            throw new ArgumentException($"Entrainment mass must satisfy 0 ≤ burned ≤ entrained ≤ available (Mb={BurnedKg:R}, Me={EntrainedKg:R}, Mavail={AvailableKg:R}).");
    }

    /// <summary>
    /// Advances dMe/dt = entrainmentRate and dMb/dt = (Me-Mb)/tau exactly for
    /// a piecewise-constant entrainment rate, including exhaustion of available
    /// mixture. Units are kg, kg/s, seconds.
    /// </summary>
    public EntrainmentMassState Advance(double dtSeconds, double entrainmentRateKgPerS,
        double burnUpTimeSeconds)
    {
        Validate();
        if (!double.IsFinite(dtSeconds) || dtSeconds < 0 || !double.IsFinite(entrainmentRateKgPerS) ||
            entrainmentRateKgPerS < 0 || !double.IsFinite(burnUpTimeSeconds) || burnUpTimeSeconds <= 0)
            throw new ArgumentException("Step and entrainment rate must be nonnegative; burn-up time must be positive.");
        if (dtSeconds == 0) return this;

        double activeTime = entrainmentRateKgPerS == 0 ? 0 :
            Math.Min(dtSeconds, (AvailableKg - EntrainedKg) / entrainmentRateKgPerS);
        activeTime = Math.Max(0, activeTime);
        double decayDuring = Math.Exp(-activeTime / burnUpTimeSeconds);
        double pendingAfterInput = PendingBurnKg * decayDuring +
            entrainmentRateKgPerS * burnUpTimeSeconds * (1 - decayDuring);
        double entrained = Math.Min(AvailableKg, EntrainedKg + entrainmentRateKgPerS * activeTime);
        double remainingTime = dtSeconds - activeTime;
        double pending = pendingAfterInput * Math.Exp(-remainingTime / burnUpTimeSeconds);
        double burned = Math.Clamp(entrained - pending, BurnedKg, entrained);
        var next = new EntrainmentMassState(AvailableKg, entrained, burned);
        next.Validate();
        return next;
    }
}
