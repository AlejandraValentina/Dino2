using Dino2.Core.FourStroke;
using Dino2.Core.GasDynamics;

namespace Dino2.Core.Multicylinder;

// Each duct is oriented from the exterior reservoir toward a cylinder, including on the exhaust side.
internal sealed class ManifoldVolume
{
    private readonly GasEquation gas;
    private readonly DuctMesh trunk;
    private readonly double volume, flowArea, degreesPerSecond;
    private readonly DuctBoundary exterior;
    private readonly ExteriorBoundary boundaryMode;
    private readonly ExteriorBoundary mouthBoundary;
    private readonly double? entranceAreaRatio;
    private readonly ReactiveRadiationBoundary? radiation;
    internal DuctBoundary Junction { get; }
    private int Integral => gas.Size + trunk.Size;
    private int GasStateEnd => gas.Size + trunk.GasSize;
    private int HeatIndex => Integral + gas.Size;
    private int RadiationStateIndex => HeatIndex + 1;
    private int RadiationEnergyIndex => RadiationStateIndex + 1;
    private int RadiationFluxEnergyIndex => RadiationEnergyIndex + 1;
    private int RadiationCorrectionIndex => RadiationFluxEnergyIndex + 1;
    private int SupportImpulseIndex => radiation is null ? HeatIndex + 1 : RadiationCorrectionIndex + 1;
    internal int RadiationStateOffset => radiation is null ? -1 : RadiationStateIndex;
    internal int RadiationEnergyOffset => radiation is null ? -1 : RadiationEnergyIndex;
    internal int RadiationFluxEnergyOffset => radiation is null ? -1 : RadiationFluxEnergyIndex;
    internal int Dimension => HeatIndex + (radiation is null ? 2 : 6);
    internal int Cells => trunk.Cells;
    internal double WallHeatIntegral(ReadOnlySpan<double> state) => state[HeatIndex];
    internal double RadiatedEnergy(ReadOnlySpan<double> state) => radiation is null ? 0 : state[RadiationEnergyIndex];
    internal double RadiationQuadratureCorrection(ReadOnlySpan<double> state) => radiation is null ? 0 : state[RadiationCorrectionIndex];
    internal double RadiatedPowerW { get; private set; }
    internal ReactiveRadiationFace? RadiationFace { get; private set; }

    internal ManifoldVolume(ManifoldSide side, GasEquation gas, DuctScheme scheme, Reservoir reservoir,
        double[] mixture, double tag, double runnerArea, int cylinders, double degreesPerSecond,
        ExteriorBoundary boundaryMode = ExteriorBoundary.HistoricalRiemann, bool radiating = false, bool radiationFlanged = false,
        ExteriorBoundary? mouthBoundary = null, double? entranceAreaRatio = null)
        : this(new DuctMesh(side.Trunk, gas, scheme), side.VolumeM3, gas, reservoir, mixture, tag,
            runnerArea, cylinders, degreesPerSecond, boundaryMode, radiating, radiationFlanged, mouthBoundary: mouthBoundary,
            entranceAreaRatio: entranceAreaRatio) { }

    internal ManifoldVolume(DuctMesh mesh, double volumeM3, GasEquation gas, Reservoir reservoir,
        double[] mixture, double tag, double runnerArea, int cylinders, double degreesPerSecond,
        ExteriorBoundary boundaryMode = ExteriorBoundary.HistoricalRiemann, bool radiating = false, bool radiationFlanged = false,
        RadiationCoefficients? coefficients = null, ExteriorBoundary? mouthBoundary = null, double? entranceAreaRatio = null)
    {
        this.gas = gas;
        this.boundaryMode = boundaryMode;
        this.mouthBoundary = mouthBoundary ?? boundaryMode;
        this.entranceAreaRatio = entranceAreaRatio;
        this.degreesPerSecond = degreesPerSecond;
        volume = volumeM3;
        trunk = mesh;
        flowArea = trunk.ValveArea + cylinders * runnerArea;
        exterior = new(new double[gas.Size]);
        exterior.State = gas.Encode(exterior.Values, mixture, reservoir.PressurePa, reservoir.TemperatureK, 0, tag);
        if (radiating)
            radiation = new(gas, trunk.ReservoirArea, mixture, reservoir.PressurePa, reservoir.TemperatureK,
                exterior.State.Density, exterior.State.SoundSpeed, radiationFlanged, coefficients);
        Junction = new(new double[gas.Size], boundaryMode);
    }

    internal void Initialize(Span<double> state)
    {
        for (int i = 0; i < GasStateEnd; i += gas.Size)
            exterior.Values.CopyTo(state.Slice(i, gas.Size));
        trunk.InitializeWall(state[gas.Size..Integral]);
    }

    internal void InitializeRadiationMemory(Span<double> state)
    {
        if (radiation is null) throw new InvalidOperationException();
        var tube = state[gas.Size..Integral];
        trunk.Prepare(tube);
        Span<double> edge = stackalloc double[gas.Size];
        var mouth = trunk.BoundaryState(tube, false, edge);
        double memory = radiation.EquilibriumMemory(mouth);
        Span<double> flux = stackalloc double[gas.Size];
        radiation.Flux(edge, mouth, flux, memory);
        state[RadiationStateIndex] = memory;
    }

    internal double Evaluate(ReadOnlySpan<double> state, Span<double> rate)
    {
        state[..gas.Size].CopyTo(Junction.Values);
        Junction.State = gas.Decode(Junction.Values);
        var tube = state[gas.Size..Integral];
        trunk.Prepare(tube);
        Span<double> edge = stackalloc double[gas.Size];
        Span<double> outer = stackalloc double[gas.Size];
        Span<double> inner = stackalloc double[gas.Size];
        var outside = trunk.BoundaryState(tube, false, edge);
        if (radiation is null)
            ReservoirBoundary.Flux(gas, mouthBoundary, exterior.Values, exterior.State, edge, outside, outer,
                entranceAreaRatio: entranceAreaRatio);
        else
        {
            var acoustic = radiation.Flux(edge, outside, outer, state[RadiationStateIndex]);
            RadiationFace = acoustic;
            rate[RadiationStateIndex] = acoustic.StateRateM3PerS2 / degreesPerSecond;
            rate[RadiationEnergyIndex] = acoustic.RadiatedPowerW / degreesPerSecond;
            rate[RadiationFluxEnergyIndex] = -acoustic.AcousticPowerOutW / degreesPerSecond;
            RadiatedPowerW = acoustic.RadiatedPowerW;
        }
        var inside = trunk.BoundaryState(tube, true, edge);
        if (boundaryMode == ExteriorBoundary.PressureReservoir)
            ReservoirBoundary.RightFlux(gas, Junction.Values, Junction.State, edge, inside, inner);
        else
            gas.Flux(edge, inside, Junction.Values, Junction.State, inner);
        for (int i = 0; i < gas.Size; i++)
        {
            outer[i] *= trunk.ReservoirArea;
            inner[i] *= trunk.ValveArea;
        }
        double time = trunk.Rates(tube, rate[gas.Size..Integral], outer, inner, out double wallForce, out double heat);
        rate[SupportImpulseIndex] = (inner[gas.Momentum] - wallForce) / degreesPerSecond;
        rate[HeatIndex] = heat / degreesPerSecond;
        for (int i = gas.Size; i < Integral; i++) rate[i] /= degreesPerSecond;
        for (int i = 0; i < gas.Size; i++)
        {
            rate[Integral + i] = outer[i] / degreesPerSecond;
            rate[i] = i == gas.Momentum ? 0 : inner[i] / (volume * degreesPerSecond);
        }
        // A mixed volume must also satisfy its own characteristic time, independent of duct cell length.
        double stable = Math.Min(time, volume / (flowArea * Junction.State.SoundSpeed));
        return radiation is null ? stable : Math.Min(stable, radiation.TimeConstant);
    }

    internal void ExchangeWithRunner(ReadOnlySpan<double> fluxPerDegree, Span<double> rate)
    {
        rate[SupportImpulseIndex] -= fluxPerDegree[gas.Momentum];
        for (int i = 0; i < gas.Size; i++)
            if (i != gas.Momentum) rate[i] -= fluxPerDegree[i] / volume;
    }

    internal void Validate(ReadOnlySpan<double> state)
    {
        for (int i = 0; i < GasStateEnd; i += gas.Size) gas.ValidateMixture(state.Slice(i, gas.Size));
        trunk.ValidateWall(state[gas.Size..Integral]);
    }

    internal void StartCycle(Span<double> state)
    {
        state.Slice(Integral, gas.Size + 1).Clear();
        if (radiation is not null)
        {
            state[RadiationEnergyIndex] = 0;
            state[RadiationFluxEnergyIndex] = 0;
            state[RadiationCorrectionIndex] = 0;
        }
        state[SupportImpulseIndex] = 0;
    }

    internal (double SupportImpulse, double Residual) MomentumBalance(ReadOnlySpan<double> initial,
        ReadOnlySpan<double> final, double runnerImpulse)
    {
        double change = 0;
        for (int cell = 0; cell < trunk.Cells; cell++)
        {
            int index = (cell + 1) * gas.Size + gas.Momentum;
            change += trunk.Volume(cell) * (final[index] - initial[index]);
        }
        double support = final[SupportImpulseIndex];
        return (support, change - final[Integral + gas.Momentum] + runnerImpulse + support);
    }

    internal void CorrectRadiationEnergy(ReadOnlySpan<double> initial, Span<double> final)
    {
        if (radiation is null) return;
        double acousticWork = -(final[RadiationFluxEnergyIndex] - initial[RadiationFluxEnergyIndex]);
        double storageChange = radiation.StoredEnergy(final[RadiationStateIndex]) -
            radiation.StoredEnergy(initial[RadiationStateIndex]);
        double radiated = initial[RadiationEnergyIndex] + acousticWork - storageChange;
        if (radiated < 0)
            throw new NumericalStateException($"La cuadratura acústica de red produce radiación negativa ({radiated:E6} J); reduzca el paso.");
        double correction = radiated - final[RadiationEnergyIndex];
        final[RadiationEnergyIndex] = radiated;
        final[RadiationCorrectionIndex] += correction;
    }

    internal void ScaleInitialGas(Span<double> state, double factor)
    {
        for (int i = 0; i < GasStateEnd; i++) state[i] *= factor;
    }

    internal void ShootingScales(Span<double> scales)
    {
        for (int i = 0; i < GasStateEnd; i++)
            scales[i] = (i % gas.Size) switch
            {
                var field when field == gas.Momentum => exterior.State.Density * exterior.State.SoundSpeed,
                var field when field == gas.Energy => 1e6 * exterior.State.Density,
                _ => exterior.State.Density
            };
        scales[GasStateEnd..Integral].Fill(300);
        if (radiation is not null) scales[RadiationStateIndex] = 1e-4;
    }

    internal bool IsAdmissibleSeed(Span<double> state)
    {
        if (state[gas.Momentum] != 0) return false;
        for (int i = 0; i < GasStateEnd; i += gas.Size)
            if (!TwoStroke.TwoStrokeSimulator.TaggedInventory(state.Slice(i, gas.SpeciesCount), ref state[i + gas.Tag]))
                return false;
        Validate(state);
        return true;
    }

    internal double PeriodicError(ReadOnlySpan<double> initial, ReadOnlySpan<double> final) =>
        PeriodicError(initial, final, out _);

    internal double PeriodicError(ReadOnlySpan<double> initial, ReadOnlySpan<double> final, out int dominant)
    {
        double error = 0;
        dominant = -1;
        for (int i = 0; i < GasStateEnd; i += gas.Size)
            for (int k = 0; k < gas.Size; k++)
            {
                double scale = k == gas.Energy ? exterior.State.Pressure : k == gas.Momentum
                    ? exterior.State.Density * exterior.State.SoundSpeed : exterior.State.Density;
                double difference = Math.Abs(final[i + k] - initial[i + k]) / (scale + Math.Abs(final[i + k]));
                if (difference > error) (error, dominant) = (difference, i + k);
            }
        for (int i = GasStateEnd; i < Integral; i++)
        {
            double difference = Math.Abs(final[i] - initial[i]) /
                Math.Max(300, Math.Max(Math.Abs(initial[i]), Math.Abs(final[i])));
            if (difference > error) (error, dominant) = (difference, i);
        }
        if (radiation is not null)
        {
            double difference = Math.Abs(final[RadiationStateIndex] - initial[RadiationStateIndex]) /
                (1e-4 + Math.Abs(final[RadiationStateIndex]));
            if (difference > error) (error, dominant) = (difference, RadiationStateIndex);
        }
        return error;
    }

    internal string CycleDiagnostic(ReadOnlySpan<double> initial, ReadOnlySpan<double> final)
    {
        double error = PeriodicError(initial, final, out int index);
        var start = gas.Decode(initial[..gas.Size]);
        var end = gas.Decode(final[..gas.Size]);
        var mouth = gas.Decode(final.Slice(gas.Size, gas.Size));
        double deltaEnergy = volume * (end.Energy - start.Energy);
        for (int cell = 0; cell < trunk.Cells; cell++)
        {
            int energy = (cell + 1) * gas.Size + gas.Energy;
            deltaEnergy += trunk.Volume(cell) * (final[energy] - initial[energy]);
        }
        double mass = 0;
        for (int k = 0; k < gas.SpeciesCount; k++) mass += final[Integral + k];
        string field = index switch
        {
            < 0 => "ninguno",
            _ when radiation is not null && index == RadiationStateIndex => "memoria acústica",
            _ when index >= GasStateEnd => "temperatura de pared",
            _ => (index < gas.Size ? "colector" : $"celda {index / gas.Size}") + " / " +
                (index % gas.Size == gas.Tag ? "marcador" : index % gas.Size == gas.Energy ? "energía" :
                    index % gas.Size == gas.Momentum ? "momento" : $"especie {index % gas.Size}")
        };
        return FormattableString.Invariant($"norm={error:E6}, field={field}, index={index}, q0={(radiation is null ? 0 : initial[RadiationStateIndex]):E6}, q1={(radiation is null ? 0 : final[RadiationStateIndex]):E6}, junctionP={start.Pressure:F4}/{end.Pressure:F4}, junctionT={start.Temperature:F4}/{end.Temperature:F4}, mouthP={mouth.Pressure:F4}, mouthT={mouth.Temperature:F4}, mouthU={mouth.Velocity:E5}, gasDeltaJ={deltaEnergy:E6}, boundaryJ={final[Integral + gas.Energy]:E6}, boundaryKg={mass:E6}, radiatedJ={RadiatedEnergy(final):E6}");
    }

    internal void AccumulateResidual(ReadOnlySpan<double> initial, ReadOnlySpan<double> final, Span<double> residual)
    {
        for (int k = 0; k < gas.Size; k++)
        {
            residual[k] += volume * (final[k] - initial[k]) - final[Integral + k];
            for (int cell = 0; cell < trunk.Cells; cell++)
            {
                int i = (cell + 1) * gas.Size + k;
                residual[k] += trunk.Volume(cell) * (final[i] - initial[i]);
            }
        }
        residual[gas.Energy] += trunk.StoredWallEnergy(final[gas.Size..Integral]) -
            trunk.StoredWallEnergy(initial[gas.Size..Integral]) - final[HeatIndex];
        if (radiation is not null)
            residual[gas.Energy] += final[RadiationFluxEnergyIndex] +
                radiation.StoredEnergy(final[RadiationStateIndex]) - radiation.StoredEnergy(initial[RadiationStateIndex]) +
                final[RadiationEnergyIndex];
    }

    internal (double JunctionPa, double TrunkPa) Pressures(ReadOnlySpan<double> state) =>
        (gas.Decode(state[..gas.Size]).Pressure, gas.Decode(state.Slice(gas.Size * trunk.Cells, gas.Size)).Pressure);
}
