namespace Dino2.Core.Supercharging;

/// <summary>Frozen-composition turbine inlet total state and imposed outlet total pressure (SI).</summary>
public readonly record struct TurbineInlet(double TotalPressurePa, double TotalTemperatureK,
    double Gamma, double GasConstantJPerKgK)
{
    public double HeatCapacityJPerKgK => Gamma * GasConstantJPerKgK / (Gamma - 1);

    public void Validate()
    {
        if (!(TotalPressurePa > 0 && double.IsFinite(TotalPressurePa)) ||
            !(TotalTemperatureK >= 250 && TotalTemperatureK <= 2500) ||
            !(Gamma > 1.05 && Gamma < 1.9) || !(GasConstantJPerKgK > 0 && double.IsFinite(GasConstantJPerKgK)))
            throw new ArgumentException("Estado total de entrada de turbina fuera del dominio declarado.");
    }
}

public enum TurbineDomainStatus { Inside, NoExpansion, ReversePressure, InvalidFlow, OutsideOperatingLimits }

public sealed record TurbineEvaluation(double MassFlowKgPerS, double ExpansionRatio,
    double IsentropicOutletTemperatureK, double OutletTotalTemperatureK,
    double IsentropicSpecificWorkJPerKg, double GasSpecificWorkJPerKg,
    double GasPowerW, double ShaftPowerW, double MechanicalLossW,
    double TotalToTotalEfficiency, TurbineDomainStatus DomainStatus, string ModelDescription);

/// <summary>
/// Generic total-to-total turbine approximation. It assumes adiabatic, frozen-composition,
/// calorically perfect gas and applies a declared total-to-total efficiency to the isentropic
/// enthalpy drop. It does not model a wheel map, swallowing capacity, incidence, pulsations,
/// or radial/axial velocity triangles; callers must identify it as an approximation.
/// </summary>
public sealed record GenericTurbineModel(double TotalToTotalEfficiency, double MechanicalEfficiency,
    double MinimumExpansionRatio = 1.0001, double MaximumExpansionRatio = 8,
    double MaximumInletTemperatureK = 1800)
{
    public void Validate()
    {
        if (!(TotalToTotalEfficiency > 0 && TotalToTotalEfficiency <= 1) ||
            !(MechanicalEfficiency > .5 && MechanicalEfficiency <= 1) ||
            !(MinimumExpansionRatio > 1 && MaximumExpansionRatio > MinimumExpansionRatio) ||
            !(MaximumInletTemperatureK >= 250 && MaximumInletTemperatureK <= 2500))
            throw new ArgumentException("Parámetros de turbina genérica inválidos.");
    }

    public TurbineEvaluation Evaluate(TurbineInlet inlet, double outletTotalPressurePa, double massFlowKgPerS)
    {
        Validate();
        inlet.Validate();
        if (!(outletTotalPressurePa > 0 && double.IsFinite(outletTotalPressurePa)))
            throw new ArgumentOutOfRangeException(nameof(outletTotalPressurePa));
        if (!(massFlowKgPerS >= 0 && double.IsFinite(massFlowKgPerS)))
            return Empty(TurbineDomainStatus.InvalidFlow, inlet, massFlowKgPerS);
        double ratio = inlet.TotalPressurePa / outletTotalPressurePa;
        if (ratio < 1) return Empty(TurbineDomainStatus.ReversePressure, inlet, massFlowKgPerS, ratio);
        if (ratio <= 1.0000001 || massFlowKgPerS == 0)
            return Empty(TurbineDomainStatus.NoExpansion, inlet, massFlowKgPerS, ratio);
        double tIs = inlet.TotalTemperatureK * Math.Pow(1 / ratio, (inlet.Gamma - 1) / inlet.Gamma);
        double idealDrop = inlet.HeatCapacityJPerKgK * (inlet.TotalTemperatureK - tIs);
        double gasWork = idealDrop * TotalToTotalEfficiency;
        double gasPower = massFlowKgPerS * gasWork;
        double shaftPower = gasPower * MechanicalEfficiency;
        var status = ratio < MinimumExpansionRatio || ratio > MaximumExpansionRatio ||
            inlet.TotalTemperatureK > MaximumInletTemperatureK
            ? TurbineDomainStatus.OutsideOperatingLimits : TurbineDomainStatus.Inside;
        return new(massFlowKgPerS, ratio, tIs, inlet.TotalTemperatureK - gasWork / inlet.HeatCapacityJPerKgK,
            idealDrop, gasWork, gasPower, shaftPower, gasPower - shaftPower,
            TotalToTotalEfficiency, status, "Aproximación genérica total-total; no es un mapa comercial ni resuelve flujo pulsante.");
    }

    private TurbineEvaluation Empty(TurbineDomainStatus status, TurbineInlet inlet, double flow, double ratio = 1) =>
        new(flow, ratio, inlet.TotalTemperatureK, inlet.TotalTemperatureK, 0, 0, 0, 0, 0,
            TotalToTotalEfficiency, status, "Aproximación genérica total-total; no es un mapa comercial ni resuelve flujo pulsante.");
}

public sealed record TurboShaftParameters(double PolarInertiaKgM2, double BearingLossTorqueNm,
    double MinimumSpeedRpm = 0, double MaximumSpeedRpm = 300000)
{
    public void Validate()
    {
        if (!(PolarInertiaKgM2 > 0 && double.IsFinite(PolarInertiaKgM2)) ||
            !(BearingLossTorqueNm >= 0 && double.IsFinite(BearingLossTorqueNm)) ||
            !(MinimumSpeedRpm >= 0 && MaximumSpeedRpm > MinimumSpeedRpm && double.IsFinite(MaximumSpeedRpm)))
            throw new ArgumentException("Parámetros de eje turbo inválidos.");
    }
}

/// <summary>Persistable identity and operating limits for one shared turbo shaft.</summary>
public sealed record TurboShaftConfiguration(string Id, double PolarInertiaKgM2,
    double BearingLossTorqueNm, double InitialSpeedRpm = 1000, double MaximumSpeedRpm = 300000)
{
    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(Id) || !(InitialSpeedRpm >= 0 && double.IsFinite(InitialSpeedRpm)))
            throw new ArgumentException("Identidad o régimen inicial del eje turbo inválidos.");
        new TurboShaftParameters(PolarInertiaKgM2, BearingLossTorqueNm, 0, MaximumSpeedRpm).Validate();
        if (InitialSpeedRpm > MaximumSpeedRpm)
            throw new ArgumentException("El régimen inicial excede el límite declarado del eje turbo.");
    }
}

public sealed record TurboShaftState(double SpeedRpm, double StoredEnergyJ);
public sealed record TurboShaftBalance(double TurbinePowerW, double CompressorPowerW,
    double BearingLossPowerW, double NetPowerW, double StoredEnergyRateW);
public sealed record TurboShaftEquilibrium(bool Found, double SpeedRpm, double ResidualPowerW, string? Detail);

public sealed class TurboShaftLimitException(double speedRpm, double maximumSpeedRpm)
    : ArithmeticException($"El eje alcanzó {speedRpm:G6} rpm, por encima del límite declarado de {maximumSpeedRpm:G6} rpm.")
{
    public double SpeedRpm { get; } = speedRpm;
    public double MaximumSpeedRpm { get; } = maximumSpeedRpm;
}

/// <summary>Energy-based common-shaft model; the zero-speed limit never divides by angular speed.</summary>
public sealed class TurboShaftModel(TurboShaftParameters parameters)
{
    public TurboShaftParameters Parameters { get; } = parameters ?? throw new ArgumentNullException(nameof(parameters));

    public double EnergyAt(double speedRpm)
    {
        Parameters.Validate();
        if (!(speedRpm >= 0 && double.IsFinite(speedRpm))) throw new ArgumentOutOfRangeException(nameof(speedRpm));
        double omega = speedRpm * (2 * Math.PI / 60);
        return .5 * Parameters.PolarInertiaKgM2 * omega * omega;
    }

    public double SpeedAtEnergy(double storedEnergyJ)
    {
        Parameters.Validate();
        if (!(storedEnergyJ >= 0 && double.IsFinite(storedEnergyJ)))
            throw new ArgumentOutOfRangeException(nameof(storedEnergyJ));
        double omega = Math.Sqrt(2 * storedEnergyJ / Parameters.PolarInertiaKgM2);
        double rpm = omega * 60 / (2 * Math.PI);
        if (rpm > Parameters.MaximumSpeedRpm) throw new TurboShaftLimitException(rpm, Parameters.MaximumSpeedRpm);
        return rpm;
    }

    public TurboShaftState StateAt(double speedRpm) => new(speedRpm, EnergyAt(speedRpm));

    public TurboShaftBalance Balance(double speedRpm, double turbinePowerW, double compressorPowerW)
    {
        Parameters.Validate();
        if (!(speedRpm >= 0 && double.IsFinite(speedRpm)) ||
            !(turbinePowerW >= 0 && double.IsFinite(turbinePowerW)) ||
            !(compressorPowerW >= 0 && double.IsFinite(compressorPowerW)))
            throw new ArgumentException("Potencias o régimen inválidos para el balance del eje.");
        double bearing = Parameters.BearingLossTorqueNm * speedRpm * (2 * Math.PI / 60);
        double net = turbinePowerW - compressorPowerW - bearing;
        return new(turbinePowerW, compressorPowerW, bearing, net, net);
    }

    public TurboShaftState Advance(TurboShaftState state, double timeStepSeconds,
        double turbinePowerW, double compressorPowerW)
    {
        ArgumentNullException.ThrowIfNull(state);
        Parameters.Validate();
        if (!(timeStepSeconds > 0 && double.IsFinite(timeStepSeconds))) throw new ArgumentOutOfRangeException(nameof(timeStepSeconds));
        double oldEnergy = EnergyAt(state.SpeedRpm);
        if (!(state.StoredEnergyJ >= 0 && double.IsFinite(state.StoredEnergyJ)) ||
            Math.Abs(state.StoredEnergyJ - oldEnergy) > Math.Max(1e-10, oldEnergy * 1e-8))
            throw new ArgumentException("La energía almacenada del eje no coincide con su velocidad e inercia.", nameof(state));
        oldEnergy = state.StoredEnergyJ;
        double newEnergy = Math.Max(0, oldEnergy + Balance(state.SpeedRpm, turbinePowerW, compressorPowerW).NetPowerW * timeStepSeconds);
        double omega = Math.Sqrt(2 * newEnergy / Parameters.PolarInertiaKgM2);
        double speed = omega * 60 / (2 * Math.PI);
        if (speed > Parameters.MaximumSpeedRpm)
            throw new TurboShaftLimitException(speed, Parameters.MaximumSpeedRpm);
        return StateAt(speed);
    }

    public TurboShaftEquilibrium FindEquilibrium(Func<double, double> turbinePowerAtRpm,
        Func<double, double> compressorPowerAtRpm, double minimumSpeedRpm, double maximumSpeedRpm,
        int scanIntervals = 64, double powerToleranceW = 1e-3)
    {
        ArgumentNullException.ThrowIfNull(turbinePowerAtRpm);
        ArgumentNullException.ThrowIfNull(compressorPowerAtRpm);
        Parameters.Validate();
        if (!(minimumSpeedRpm >= Parameters.MinimumSpeedRpm && maximumSpeedRpm <= Parameters.MaximumSpeedRpm &&
              maximumSpeedRpm > minimumSpeedRpm) || scanIntervals < 2 || !(powerToleranceW > 0))
            throw new ArgumentException("Intervalo o tolerancia de equilibrio inválidos.");
        double Residual(double rpm) => Balance(rpm, turbinePowerAtRpm(rpm), compressorPowerAtRpm(rpm)).NetPowerW;
        double previousSpeed = minimumSpeedRpm, previousResidual = Residual(previousSpeed);
        if (Math.Abs(previousResidual) <= powerToleranceW) return new(true, previousSpeed, previousResidual, null);
        for (int i = 1; i <= scanIntervals; i++)
        {
            double speed = minimumSpeedRpm + (maximumSpeedRpm - minimumSpeedRpm) * i / scanIntervals;
            double residual = Residual(speed);
            if (Math.Abs(residual) <= powerToleranceW) return new(true, speed, residual, null);
            if (Math.Sign(residual) != Math.Sign(previousResidual))
            {
                double lo = previousSpeed, hi = speed, flo = previousResidual;
                for (int n = 0; n < 80; n++)
                {
                    double mid = .5 * (lo + hi), fm = Residual(mid);
                    if (Math.Abs(fm) <= powerToleranceW) return new(true, mid, fm, null);
                    if (Math.Sign(fm) == Math.Sign(flo)) { lo = mid; flo = fm; } else hi = mid;
                }
                double root = .5 * (lo + hi), finalResidual = Residual(root);
                return new(true, root, finalResidual, null);
            }
            previousSpeed = speed;
            previousResidual = residual;
        }
        return new(false, double.NaN, previousResidual, "No hay equilibrio dentro del intervalo de régimen evaluado.");
    }
}
