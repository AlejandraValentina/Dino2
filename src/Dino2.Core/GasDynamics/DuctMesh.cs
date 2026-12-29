using Dino2.Core.FourStroke;
using Dino2.Core.Thermochemistry;
using System.Text.Json.Serialization;
using System.Globalization;

namespace Dino2.Core.GasDynamics;

/// <summary>Interior endpoint of a conical segment, measured from the reservoir.</summary>
public sealed record DuctSection(double PositionM, double DiameterM);

public sealed record DuctGeometry(double LengthM, double ReservoirDiameterM, double ValveDiameterM, int Cells)
{
    public DuctWall? Wall { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<DuctSection>? InteriorSections { get; init; }

    public bool Equals(DuctGeometry? other) => other is not null &&
        LengthM == other.LengthM && ReservoirDiameterM == other.ReservoirDiameterM &&
        ValveDiameterM == other.ValveDiameterM && Cells == other.Cells && Wall == other.Wall &&
        (InteriorSections is null ? other.InteriorSections is null :
            other.InteriorSections is not null && InteriorSections.SequenceEqual(other.InteriorSections));

    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(LengthM);
        hash.Add(ReservoirDiameterM);
        hash.Add(ValveDiameterM);
        hash.Add(Cells);
        hash.Add(Wall);
        if (InteriorSections is not null)
            foreach (var section in InteriorSections) hash.Add(section);
        return hash.ToHashCode();
    }

    internal void Validate()
    {
        if (!double.IsFinite(LengthM) || LengthM is < .02 or > 3 || LengthM / Cells < .00025 ||
            !double.IsFinite(ReservoirDiameterM) || ReservoirDiameterM is < .015 or > .15 ||
            !double.IsFinite(ValveDiameterM) || ValveDiameterM is < .015 or > .15 ||
            Cells is < 8 or > 256)
            throw new ArgumentException("Conducto: longitud 0,02–3 m, celdas ≥0,25 mm, diámetros 15–150 mm y 8–256 celdas.");
        double minimumDiameter = Math.Min(ReservoirDiameterM, ValveDiameterM);
        if (InteriorSections is { } sections)
        {
            if (sections.Count is < 1 or > 64) throw new ArgumentException("Se requieren de 1 a 64 estaciones interiores.");
            double previous = 0;
            foreach (var station in sections)
            {
                if (station is null || !double.IsFinite(station.PositionM + station.DiameterM) ||
                    station.PositionM <= previous || station.PositionM >= LengthM || station.DiameterM is < .015 or > .15)
                    throw new ArgumentException("Las estaciones interiores del conducto deben tener posición creciente y diámetro 15–150 mm.");
                previous = station.PositionM;
                minimumDiameter = Math.Min(minimumDiameter, station.DiameterM);
            }
        }
        Wall?.Validate(minimumDiameter);
    }
}

public enum DuctScheme { FirstOrder, Muscl }
public enum ExteriorBoundary { HistoricalRiemann = 0, PressureReservoir = 1, UnspecifiedLegacy = 2 }

public sealed record GasPath(DuctGeometry Intake, DuctGeometry Exhaust, double Courant = .45, DuctScheme Scheme = DuctScheme.FirstOrder)
    : IJsonOnDeserializing
{
    private ExteriorBoundary exterior = ExteriorBoundary.PressureReservoir;
    public ExteriorBoundary Exterior { get => exterior; init => exterior = value; }
    void IJsonOnDeserializing.OnDeserializing() => exterior = ExteriorBoundary.UnspecifiedLegacy;
    public ExteriorBoundary? IntakeExterior { get; init; }
    public ExteriorBoundary? ExhaustExterior { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? IntakeEntranceAreaRatio { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? ExhaustEntranceAreaRatio { get; init; }
    public ExteriorBoundary IntakeBoundary => IntakeExterior ?? Exterior;
    public ExteriorBoundary ExhaustBoundary => ExhaustExterior ?? Exterior;
    public const string ModelId = "four-stroke-isooctane-ducts-v4";
    public const string MusclModelId = "four-stroke-isooctane-ducts-v4-muscl";
    public string Identifier => Stage11Identifier + (PhysicalCoupling ? "-ports-v4" : "") +
        (IntakeEntranceAreaRatio.HasValue || ExhaustEntranceAreaRatio.HasValue ? "-mouth-entrance-v1" : "") +
        (Intake.InteriorSections is not null || Exhaust.InteriorSections is not null ? "-duct-sections-v1" : "");
    [JsonIgnore]
    public string Stage14BIdentifier => Stage11Identifier + (PhysicalCoupling ? "-ports-v3" : "");
    [JsonIgnore]
    public string Stage13Identifier => Stage11Identifier + (PhysicalCoupling ? "-ports-v2" : "");
    [JsonIgnore]
    public string Stage12Identifier => Stage11Identifier + (PhysicalCoupling ? "-ports-v1" : "");
    internal bool PhysicalCoupling => IntakeBoundary == ExteriorBoundary.PressureReservoir || ExhaustBoundary == ExteriorBoundary.PressureReservoir;
    public bool UsesLegacyExterior() => IntakeBoundary != ExteriorBoundary.PressureReservoir || ExhaustBoundary != ExteriorBoundary.PressureReservoir;
    public string? BoundaryNotice() => IntakeBoundary == ExteriorBoundary.UnspecifiedLegacy || ExhaustBoundary == ExteriorBoundary.UnspecifiedLegacy
        ? "LEGACY / NO PREDICTIVO · contorno ausente en el archivo histórico."
        : UsesLegacyExterior()
            ? "LEGACY / NO PREDICTIVO · algún extremo es adaptado; no representa una boca abierta real."
            : IntakeEntranceAreaRatio.HasValue || ExhaustEntranceAreaRatio.HasValue
                ? "Boca con contracción cuasiestacionaria en el flujo entrante. Geometría efectiva experimental."
                : "Depósitos de presión idealizados; sin impedancia radiativa de boca real validada.";
    [JsonIgnore]
    public string Stage11Identifier => (Scheme == DuctScheme.Muscl ? MusclModelId : ModelId) +
        ((IntakeBoundary, ExhaustBoundary) switch
        {
            (ExteriorBoundary.PressureReservoir, ExteriorBoundary.PressureReservoir) => "-pressure-boundary",
            (ExteriorBoundary.PressureReservoir, _) => "-pressure-intake",
            (_, ExteriorBoundary.PressureReservoir) => "-pressure-exhaust",
            _ => ""
        }) +
        (Intake.Wall is not null || Exhaust.Wall is not null ? "-wall" : "");
    public static GasPath Example => new(new(.35, .042, .036, 24), new(.65, .036, .032, 32))
        { Exterior = ExteriorBoundary.HistoricalRiemann };
    public static GasPath RecoveryExample => new(new DuctGeometry(.35, .042, .036, 24) { Wall = new(.00002, 320) },
        new DuctGeometry(.85, .036, .032, 42) { Wall = new(.00004, 500) }, Scheme: DuctScheme.Muscl)
        { Exterior = ExteriorBoundary.PressureReservoir };
    public void Validate()
    {
        if (!Enum.IsDefined(Scheme) || !Enum.IsDefined(Exterior) || !Enum.IsDefined(IntakeBoundary) || !Enum.IsDefined(ExhaustBoundary) ||
            Intake is null || Exhaust is null || !double.IsFinite(Courant) || Courant is < .05 or > .5)
            throw new ArgumentException("Se requieren ambos conductos y CFL entre 0,05 y 0,5.");
        Intake.Validate();
        Exhaust.Validate();
        ReservoirBoundary.ValidateEntrance(IntakeBoundary, IntakeEntranceAreaRatio);
        ReservoirBoundary.ValidateEntrance(ExhaustBoundary, ExhaustEntranceAreaRatio);
        if (Intake.Wall?.ThermalCapacity is not null || Exhaust.Wall?.ThermalCapacity is not null)
            throw new ArgumentException("La pared dinámica por celda requiere un conducto local 2T.");
    }
}

// Densities in SI: partial masses, axial momentum, total energy and one passive mass density.
internal readonly record struct GasState(double Density, double Velocity, double Pressure, double Energy,
    double SoundSpeed, double Temperature, double Gamma, double GasConstant);

internal sealed class GasEquation(int speciesCount)
{
    internal int SpeciesCount => speciesCount;
    internal int Size => speciesCount + 3;
    internal int Momentum => speciesCount;
    internal int Energy => speciesCount + 1;
    internal int Tag => speciesCount + 2;
    private readonly double[] energyAtMinimum = ThermalBounds(speciesCount, PortThermodynamics.MinimumTemperature);
    private readonly double[] energyAtMaximum = ThermalBounds(speciesCount, PortThermodynamics.MaximumTemperature);

    private static double[] ThermalBounds(int speciesCount, double temperature) => speciesCount == 1
        ? [287 * temperature / .4]
        : Enumerable.Range(0, speciesCount).Select(i => SpeciesThermodynamics.U(i, temperature)).ToArray();

    internal void ValidateMixture(ReadOnlySpan<double> cell)
    {
        double density = 0, minimum = 0, maximum = 0;
        for (int i = 0; i < speciesCount; i++)
        {
            double value = cell[i];
            if (!double.IsFinite(value) || value < -1e-12)
                throw new NumericalStateException($"Densidad parcial no física en el conducto, especie {i}: {value:E4} kg/m³.");
            density += value;
            minimum += value * energyAtMinimum[i];
            maximum += value * energyAtMaximum[i];
        }
        if (!(density > 1e-9 && double.IsFinite(density)))
            throw new NumericalStateException("Densidad no positiva o no finita en el conducto.");
        double energy = cell[Energy] - .5 * cell[Momentum] * cell[Momentum] / density;
        if (!double.IsFinite(energy))
            throw new NumericalStateException("Energía interna no finita en el conducto.");
        if (energy < minimum || energy > maximum)
            throw new ModelDomainException($"Estado del conducto fuera de 200–6000 K: ρ={density:G6}, u_int={energy:G6}, intervalo [{minimum:G6}, {maximum:G6}] J/m³.");
    }

    internal string DescribeOutOfDomainState(ReadOnlySpan<double> cell, double cellVolume)
    {
        double density = 0;
        for (int i = 0; i < speciesCount; i++) density += cell[i];
        if (!(density > 0) || !double.IsFinite(density)) return " conserved_state=non-finite-or-non-positive-density";

        double velocity = cell[Momentum] / density;
        double internalEnergyDensity = cell[Energy] - .5 * density * velocity * velocity;
        double internalEnergySpecific = internalEnergyDensity / density;
        double gasConstant = SpeciesThermodynamics.GasConstant(cell[..speciesCount]);
        double lowerEnergySpecific = 0, upperEnergySpecific = 0, cpLower = 0, cpUpper = 0;
        var composition = new string[speciesCount];
        for (int i = 0; i < speciesCount; i++)
        {
            double fraction = cell[i] / density;
            lowerEnergySpecific += fraction * SpeciesThermodynamics.U(i, PortThermodynamics.MinimumTemperature);
            upperEnergySpecific += fraction * SpeciesThermodynamics.U(i, PortThermodynamics.MaximumTemperature);
            cpLower += fraction * SpeciesThermodynamics.Cp(i, PortThermodynamics.MinimumTemperature);
            cpUpper += fraction * SpeciesThermodynamics.Cp(i, PortThermodynamics.MaximumTemperature);
            composition[i] = $"{SpeciesThermodynamics.Name(i)}:{fraction.ToString("G17", CultureInfo.InvariantCulture)}";
        }
        double cvLower = cpLower - gasConstant, cvUpper = cpUpper - gasConstant;
        bool belowDomain = internalEnergySpecific < lowerEnergySpecific;
        bool aboveDomain = internalEnergySpecific > upperEnergySpecific;
        string domainStatus = belowDomain ? "below_minimum" : aboveDomain ? "above_maximum" : "within_energy_bounds";
        double limitingEnergySpecific = belowDomain ? lowerEnergySpecific : upperEnergySpecific;
        double energyMargin = internalEnergyDensity - density * limitingEnergySpecific;
        double upperEnergyDensity = density * upperEnergySpecific;
        double lowerEnergyDensity = density * lowerEnergySpecific;
        double pressureAtMin = density * gasConstant * PortThermodynamics.MinimumTemperature;
        double pressureAtMax = density * gasConstant * PortThermodynamics.MaximumTemperature;
        double cpAtMin = cpLower, cvAtMin = cvLower;
        double gammaAtMin = cpAtMin / cvAtMin;
        double soundSpeedAtMin = Math.Sqrt(gammaAtMin * gasConstant * PortThermodynamics.MinimumTemperature);
        double gammaAtMax = cpUpper / cvUpper;
        double soundSpeedAtMinMachBound = soundSpeedAtMin;
        double soundSpeedAtMax = Math.Sqrt(gammaAtMax * gasConstant * PortThermodynamics.MaximumTemperature);
        double machAtMin = Math.Abs(velocity) / soundSpeedAtMinMachBound;
        double machAtMax = Math.Abs(velocity) / soundSpeedAtMax;
        // This linearized energy-equivalent temperature is diagnostic only; the solver's validated
        // thermochemical domain ends at 6000 K and no extrapolated value is used by the model.
        double linearizedTemperature = belowDomain
            ? PortThermodynamics.MinimumTemperature + (internalEnergySpecific - lowerEnergySpecific) / cvLower
            : PortThermodynamics.MaximumTemperature + (internalEnergySpecific - upperEnergySpecific) / cvUpper;
        return FormattableString.Invariant(
            $" conserved_state: rho_kg_m3={density:G17}, mass_kg={density * cellVolume:G17}, velocity_m_s={velocity:G17}, momentum_density_kg_m2_s={cell[Momentum]:G17}, total_energy_density_J_m3={cell[Energy]:G17}, internal_energy_density_J_m3={internalEnergyDensity:G17}, internal_energy_J_kg={internalEnergySpecific:G17}, temperature_domain_status={domainStatus}, internal_energy_bounds_J_m3=[{lowerEnergyDensity:G17},{upperEnergyDensity:G17}], energy_margin_to_nearest_valid_bound_J_m3={energyMargin:G17}, linearized_energy_equivalent_temperature_K={linearizedTemperature:G17}(unvalidated), pressure_bounds_at_domain_K_Pa=[{pressureAtMin:G17},{pressureAtMax:G17}], Mach_bounds_at_temperature_domain=[{machAtMin:G17},{machAtMax:G17}](neither_is_actual_out_of_domain_Mach), mass_fractions=[{string.Join(",", composition)}]");
    }

    internal GasState Decode(ReadOnlySpan<double> cell, double temperatureGuess = 600)
    {
        var masses = cell[..speciesCount];
        double density = 0;
        foreach (double value in masses)
        {
            if (!double.IsFinite(value) || value < -1e-12)
                throw new NumericalStateException("Densidad parcial no física en el conducto.");
            density += value;
        }
        if (density <= 1e-9) throw new NumericalStateException("Densidad no positiva en el conducto.");
        double u = cell[Momentum] / density;
        double internalEnergy = cell[Energy] - .5 * density * u * u;
        double t, gamma, r;
        if (speciesCount == 1)
        {
            gamma = 1.4;
            r = 287;
            t = internalEnergy / density * (gamma - 1) / r;
            PortThermodynamics.RequireTemperature(t, "celda del conducto");
        }
        else
        {
            try { t = SpeciesThermodynamics.Temperature(masses, internalEnergy, temperatureGuess); }
            catch (NumericalStateException) when (temperatureGuess != 600)
            {
                t = SpeciesThermodynamics.Temperature(masses, internalEnergy, 600);
            }
            gamma = SpeciesThermodynamics.Gamma(masses, t);
            r = SpeciesThermodynamics.GasConstant(masses);
        }

        double pressure = density * r * t;
        if (!double.IsFinite(pressure) || pressure <= 0 || !double.IsFinite(u))
            throw new NumericalStateException("Presión no positiva en el conducto.");
        return new(density, u, pressure, cell[Energy], Math.Sqrt(gamma * pressure / density), t, gamma, r);
    }

    internal GasState Encode(Span<double> destination, ReadOnlySpan<double> fractions, double p, double t, double u, double tag)
    {
        double r = speciesCount == 1 ? 287 : SpeciesThermodynamics.GasConstant(fractions);
        double density = p / (r * t);
        for (int i = 0; i < speciesCount; i++) destination[i] = fractions[i] * density;
        destination[Momentum] = density * u;
        destination[Energy] = (speciesCount == 1 ? p / .4 : SpeciesThermodynamics.Energy(destination[..speciesCount], t))
            + .5 * density * u * u;
        destination[Tag] = density * tag;
        double gamma = speciesCount == 1 ? 1.4 : SpeciesThermodynamics.Gamma(fractions, t);
        return new(density, u, p, destination[Energy], Math.Sqrt(gamma * r * t), t, gamma, r);
    }

    internal GasState EncodeFace(Span<double> destination, ReadOnlySpan<double> fractions, double p, double t, double u, double tag)
    {
        PortThermodynamics.RequireTemperature(t, "estado reconstruido");
        if (speciesCount == 1) return Encode(destination, fractions, p, t, u, tag);
        double mixtureR = 0, cp = 0, cv = 0;
        for (int i = 0; i < speciesCount; i++)
        {
            if (fractions[i] == 0) continue;
            var species = SpeciesData.All[i];
            double speciesCp = species.Cp(t);
            mixtureR += fractions[i] * species.R;
            cp += fractions[i] * speciesCp;
            cv += fractions[i] * (speciesCp - species.R);
        }
        double density = p / (mixtureR * t), energy = 0;
        for (int i = 0; i < speciesCount; i++)
        {
            double partial = fractions[i] * density;
            destination[i] = partial;
            if (partial != 0) energy += partial * SpeciesData.All[i].U(t);
        }
        destination[Momentum] = density * u;
        destination[Energy] = energy + .5 * density * u * u;
        destination[Tag] = density * tag;
        double gamma = cp / cv;
        return new(density, u, p, destination[Energy], Math.Sqrt(gamma * p / density), t, gamma, mixtureR);
    }

    internal void Flux(ReadOnlySpan<double> left, GasState l, ReadOnlySpan<double> right, GasState r, Span<double> result)
    {
        double sl = Math.Min(l.Velocity - l.SoundSpeed, r.Velocity - r.SoundSpeed);
        double sr = Math.Max(l.Velocity + l.SoundSpeed, r.Velocity + r.SoundSpeed);
        if (sl >= 0) { PhysicalFlux(left, l, result); return; }
        if (sr <= 0) { PhysicalFlux(right, r, result); return; }

        double ml = l.Density * (sl - l.Velocity);
        double mr = r.Density * (sr - r.Velocity);
        double star = (r.Pressure - l.Pressure + l.Velocity * ml - r.Velocity * mr) / (ml - mr);
        bool fromLeft = star >= 0;
        var donor = fromLeft ? l : r;
        var values = fromLeft ? left : right;
        double wave = fromLeft ? sl : sr, m = fromLeft ? ml : mr;
        double pStar = donor.Pressure + m * (star - donor.Velocity);
        if (pStar > 0 && star > sl && star < sr)
        {
            double densityStar = m / (wave - star);
            double mdot = densityStar * star;
            double eStar = (donor.Energy * (wave - donor.Velocity) -
                donor.Pressure * donor.Velocity + pStar * star) / (wave - star);
            for (int i = 0; i < speciesCount; i++) result[i] = mdot * values[i] / donor.Density;
            result[Momentum] = mdot * star + pStar;
            result[Energy] = (eStar + pStar) * star;
            result[Tag] = mdot * values[Tag] / donor.Density;
            return;
        }

        // HLL fallback in strong expansions without an admissible contact estimate.
        double scale = 1 / (sr - sl);
        for (int i = 0; i < Size; i++)
        {
            double fl = left[i] * l.Velocity, fr = right[i] * r.Velocity;
            if (i == Momentum) { fl += l.Pressure; fr += r.Pressure; }
            if (i == Energy) { fl += l.Pressure * l.Velocity; fr += r.Pressure * r.Velocity; }
            result[i] = (sr * fl - sl * fr + sl * sr * (right[i] - left[i])) * scale;
        }
    }

    internal void PhysicalFlux(ReadOnlySpan<double> cell, GasState gas, Span<double> flux)
    {
        for (int i = 0; i < Size; i++) flux[i] = gas.Velocity * cell[i];
        flux[Momentum] += gas.Pressure;
        flux[Energy] += gas.Pressure * gas.Velocity;
    }

    internal double WallPressure(GasState cell, bool rightWall)
    {
        double normalMach = (rightWall ? cell.Velocity : -cell.Velocity) / cell.SoundSpeed;
        if (normalMach <= 0)
        {
            double factor = Math.Max(0, 1 + (cell.Gamma - 1) / 2 * normalMach);
            return cell.Pressure * Math.Pow(factor, 2 * cell.Gamma / (cell.Gamma - 1));
        }
        // Symmetric shock, using the local frozen gamma to close the wall Riemann problem.
        double x = cell.Gamma * (cell.Gamma + 1) / 2 * normalMach * normalMach;
        return cell.Pressure * (1 + .5 * x + Math.Sqrt(x * (2 * cell.Gamma / (cell.Gamma + 1) + .25 * x)));
    }
}

// x increases from the exterior reservoir to the valve for both inlet and exhaust.
internal sealed partial class DuctMesh
{
    private readonly double[] area, volume;
    private readonly GasEquation equation;
    private readonly bool boundedPassiveTag;
    private readonly DuctWall? wall;
    private readonly double[]? cellWidths;
    private readonly DuctRestriction? restriction;
    private readonly int restrictionFace;
    internal int Cells { get; }
    internal int GasSize => Cells * equation.Size;
    internal int Size => GasSize + (wall?.ThermalCapacity is null ? 0 : Cells);
    internal double Dx { get; }

    internal float[] ObservePressure(ReadOnlySpan<double> state, bool reverse = false)
    {
        var pressure = new float[Cells];
        int source = 0;
        double edge = cellWidths?[0] ?? Dx;
        for (int cell = 0; cell < Cells; cell++)
        {
            if (cellWidths is null) source = cell;
            else
            {
                while (source < Cells - 1 && (cell + .5) * Dx > edge) edge += cellWidths[++source];
            }
            pressure[reverse ? Cells - cell - 1 : cell] = (float)equation.Decode(
                state.Slice(source * equation.Size, equation.Size)).Pressure;
        }
        return pressure;
    }
    internal double ValveArea => area[^1];
    internal double ReservoirArea => area[0];
    internal double Volume(int cell) => volume[cell];

    internal (double Advective, double Acoustic) CourantNumbers(ReadOnlySpan<double> state, double dt)
    {
        double advective = 0, acoustic = 0;
        int width = equation.Size;
        for (int i = 0; i < Cells; i++)
        {
            var gas = equation.Decode(state.Slice(i * width, width));
            double dx = volume[i] / Math.Max(area[i], area[i + 1]);
            advective = Math.Max(advective, Math.Abs(gas.Velocity) * dt / dx);
            acoustic = Math.Max(acoustic, gas.SoundSpeed * dt / dx);
        }
        return (advective, acoustic);
    }

    // Used on the intake mesh, whose diameter is linear inside every cell.
    internal void AddValvePower(Span<double> rates, double power, double supportLength)
    {
        if (supportLength <= Dx)
        {
            rates[(Cells - 1) * equation.Size + equation.Energy] += power / volume[^1];
            return;
        }

        int start = Math.Max(0, Cells - (int)Math.Ceiling(supportLength / Dx));
        double partialLength = Math.Clamp(supportLength - (Cells - start - 1) * Dx, 0, Dx);
        double rightRadius = Math.Sqrt(area[start + 1]);
        double leftRadius = rightRadius + (Math.Sqrt(area[start]) - rightRadius) * partialLength / Dx;
        double overlap = partialLength * (leftRadius * leftRadius + leftRadius * rightRadius + rightRadius * rightRadius) / 3;
        double supportVolume = overlap;
        for (int cell = start + 1; cell < Cells; cell++) supportVolume += volume[cell];
        double densityRate = power / supportVolume;
        rates[start * equation.Size + equation.Energy] += densityRate * overlap / volume[start];
        for (int cell = start + 1; cell < Cells; cell++)
            rates[cell * equation.Size + equation.Energy] += densityRate;
    }

    internal DuctMesh(DuctGeometry geometry, GasEquation equation, DuctScheme scheme = DuctScheme.FirstOrder,
        bool boundedPassiveTag = false, bool dynamicWall = false)
    {
        this.equation = equation;
        this.boundedPassiveTag = boundedPassiveTag;
        wall = geometry.Wall;
        if (!dynamicWall && wall?.ThermalCapacity is not null)
            throw new ArgumentException("La pared dinámica por celda requiere un conducto local 2T.");
        Cells = geometry.Cells;
        if (scheme == DuctScheme.Muscl)
        {
            centers = new GasState[Cells];
            faces = new GasState[2 * Cells];
            faceValues = new double[2 * Size];
            primitives = new double[Cells * (equation.Size + 1)];
        }
        Dx = geometry.LengthM / Cells;
        double Area(double diameter) => Math.PI / 4 * diameter * diameter;
        double Diameter(double x) => geometry.ReservoirDiameterM + x * (geometry.ValveDiameterM - geometry.ReservoirDiameterM);
        area = new double[Cells + 1];
        volume = new double[Cells];
        for (int i = 0; i <= Cells; i++) area[i] = Area(Diameter((double)i / Cells));
        for (int i = 0; i < Cells; i++)
            volume[i] = Dx / 6 * (area[i] + 4 * Area(Diameter((i + .5) / Cells)) + area[i + 1]);
        if (geometry.InteriorSections is { } sections)
        {
            DuctSection[] stations = [new(0, geometry.ReservoirDiameterM), .. sections,
                new(geometry.LengthM, geometry.ValveDiameterM)];
            double Profile(double x)
            {
                int i = 1;
                while (i < stations.Length - 1 && x > stations[i].PositionM) i++;
                var a = stations[i - 1];
                var b = stations[i];
                return a.DiameterM + (b.DiameterM - a.DiameterM) * (x - a.PositionM) / (b.PositionM - a.PositionM);
            }
            SetProfile(Profile, stations.Select(s => s.PositionM).ToArray(), null);
        }
    }

    internal DuctMesh(DuctGeometry geometry, GasEquation equation, DuctScheme scheme,
        Func<double, double> diameterAtM, IReadOnlyList<double> knots, bool boundedPassiveTag = false,
        bool dynamicWall = false, DuctRestriction? restriction = null)
        : this(geometry, equation, scheme, boundedPassiveTag, dynamicWall)
    {
        this.restriction = restriction;
        if (restriction is not null)
        {
            double x = restriction.PositionFromReservoirM;
            restrictionFace = Math.Clamp((int)Math.Round(x / Dx), 1, Cells - 1);
            cellWidths = new double[Cells];
            cellWidths.AsSpan(0, restrictionFace).Fill(x / restrictionFace);
            cellWidths.AsSpan(restrictionFace).Fill((geometry.LengthM - x) / (Cells - restrictionFace));
            if (scheme == DuctScheme.Muscl)
            {
                cellLeftDistance = cellWidths.Select(v => .5 * v).ToArray();
                cellRightDistance = cellLeftDistance;
            }
        }
        SetProfile(diameterAtM, knots, cellWidths);
    }

    private void SetProfile(Func<double, double> diameterAtM, IReadOnlyList<double> knots, double[]? widths)
    {
        double Area(double x)
        {
            double d = diameterAtM(x);
            return Math.PI / 4 * d * d;
        }
        double edge = 0;
        area[0] = Area(0);
        for (int i = 0; i < Cells; i++)
        {
            double left = edge;
            edge = widths is null ? (i + 1) * Dx : edge + widths[i];
            double right = edge;
            area[i + 1] = Area(right);
            double Integrate(double a, double b) => (b - a) / 6 * (Area(a) + 4 * Area((a + b) / 2) + Area(b));
            volume[i] = 0;
            foreach (double knot in knots)
            {
                if (knot <= left || knot >= right) continue;
                volume[i] += Integrate(left, knot);
                left = knot;
            }
            volume[i] += Integrate(left, right);
        }
    }

    // Volumetric centroids are measured from the left and right faces of each graded cell.
    internal DuctMesh(GasEquation equation, double[] faceAreas, double[] cellVolumes,
        double[] leftDistances, double[] rightDistances, bool secondOrder)
    {
        this.equation = equation;
        area = faceAreas;
        volume = cellVolumes;
        Cells = volume.Length;
        Dx = leftDistances.Zip(rightDistances, (left, right) => left + right).Min();
        if (secondOrder)
        {
            boundedPassiveTag = true;
            cellLeftDistance = leftDistances;
            cellRightDistance = rightDistances;
            centers = new GasState[Cells];
            faces = new GasState[2 * Cells];
            faceValues = new double[2 * Size];
            primitives = new double[Cells * (equation.Size + 1)];
        }
    }

    internal void InitializeWall(Span<double> state)
    {
        if (wall?.ThermalCapacity is not null) state.Slice(GasSize, Cells).Fill(wall.TemperatureK!.Value);
    }

    internal void ValidateWall(ReadOnlySpan<double> state)
    {
        if (wall?.ThermalCapacity is null) return;
        foreach (double temperature in state.Slice(GasSize, Cells))
            PortThermodynamics.RequireTemperature(temperature, "pared dinámica del conducto");
    }

    internal double StoredWallEnergy(ReadOnlySpan<double> state)
    {
        if (wall?.ThermalCapacity is not { } thermal) return 0;
        double sum = 0;
        if (cellWidths is null)
        {
            foreach (double temperature in state.Slice(GasSize, Cells))
                sum += temperature - wall.TemperatureK!.Value;
            return thermal.HeatCapacityJPerMK * Dx * sum;
        }
        for (int i = 0; i < Cells; i++)
            sum += (state[GasSize + i] - wall.TemperatureK!.Value) * cellWidths[i];
        return thermal.HeatCapacityJPerMK * sum;
    }
    // Boundary fluxes are integrated over face area in SI, internal fluxes share one face value.
    internal double Rates(ReadOnlySpan<double> state, Span<double> rate,
        ReadOnlySpan<double> leftBoundary, ReadOnlySpan<double> rightBoundary) =>
        Rates(state, rate, leftBoundary, rightBoundary, out _);

    internal double Rates(ReadOnlySpan<double> state, Span<double> rate,
        ReadOnlySpan<double> leftBoundary, ReadOnlySpan<double> rightBoundary, out double wallForce)
        => Rates(state, rate, leftBoundary, rightBoundary, out wallForce, out _);

    internal double Rates(ReadOnlySpan<double> state, Span<double> rate,
        ReadOnlySpan<double> leftBoundary, ReadOnlySpan<double> rightBoundary, out double wallForce, out double wallHeat)
    {
        int width = equation.Size;
        Span<double> leftFlux = stackalloc double[width];
        Span<double> rightFlux = stackalloc double[width];
        leftBoundary.CopyTo(leftFlux);
        wallForce = 0;
        wallHeat = 0;
        var left = centers is null ? equation.Decode(state[..width]) : centers[0];
        double cflTime = double.PositiveInfinity;
        for (int i = 0; i < Cells; i++)
        {
            int offset = i * width;
            var q = state.Slice(offset, width);
            cflTime = Math.Min(cflTime, volume[i] / (Math.Max(area[i], area[i + 1]) *
                (Math.Abs(left.Velocity) + left.SoundSpeed)));
            GasState right = default;
            double? downstreamMomentum = null;
            if (i + 1 < Cells)
            {
                var qr = state.Slice(offset + width, width);
                if (restriction is not null && i + 1 == restrictionFace)
                {
                    right = centers is null ? equation.Decode(qr) : centers[i + 1];
                    downstreamMomentum = restriction.Flux(equation, area[i + 1], q, left, qr, right, rightFlux);
                }
                else if (faces is null)
                {
                    right = equation.Decode(qr);
                    equation.Flux(q, left, qr, right, rightFlux);
                }
                else
                {
                    right = centers![i + 1];
                    int face = 2 * i + 1;
                    equation.Flux(FaceValues(face), faces[face], FaceValues(face + 1), faces[face + 1], rightFlux);
                }
                if (!downstreamMomentum.HasValue)
                    for (int k = 0; k < width; k++) rightFlux[k] *= area[i + 1];
            }
            else rightBoundary.CopyTo(rightFlux);

            double inverseVolume = 1 / volume[i];
            for (int k = 0; k < width; k++) rate[offset + k] = (leftFlux[k] - rightFlux[k]) * inverseVolume;
            double force;
            if (faces is null)
                force = left.Pressure * (area[i + 1] - area[i]);
            else
            {
                // Integrate p dA exactly for the MUSCL cell's linear pressure
                // reconstruction: ∫p dA = [pA] - ∫A dp. `volume` is ∫A dx.
                double pLeft = faces[2 * i].Pressure, pRight = faces[2 * i + 1].Pressure;
                double cellLength = cellWidths?[i] ?? (cellLeftDistance is null
                    ? Dx : cellLeftDistance[i] + cellRightDistance![i]);
                force = pRight * area[i + 1] - pLeft * area[i] -
                    (pRight - pLeft) * volume[i] / cellLength;
            }
            if (wall is not null)
            {
                double length = cellWidths?[i] ?? Dx;
                double diameter = Math.Sqrt(4 * volume[i] / (Math.PI * length));
                double? wallTemperature = wall.ThermalCapacity is null ? null : state[GasSize + i];
                if (wallTemperature is double temperature)
                    PortThermodynamics.RequireTemperature(temperature, "pared dinámica del conducto");
                var (momentum, heat, relax, conductance) = wall.Sources(left, diameter, wallTemperature);
                force += momentum * volume[i];
                rate[offset + equation.Energy] += heat;
                if (wall.ThermalCapacity is { } thermal)
                {
                    double capacity = thermal.HeatCapacityJPerMK * length;
                    double ambientConductance = thermal.AmbientConductanceWPerMK * length;
                    double ambientHeat = ambientConductance * (wall.TemperatureK!.Value - wallTemperature!.Value);
                    rate[GasSize + i] = (ambientHeat - heat * volume[i]) / capacity;
                    wallHeat += ambientHeat;
                    // Bound the coupled exchange by the combined gas and solid relaxation.
                    relax = 1 / (1 / relax + (ambientConductance + conductance * volume[i]) / capacity);
                }
                else wallHeat += heat * volume[i];
                cflTime = Math.Min(cflTime, relax);
            }
            rate[offset + equation.Momentum] += force * inverseVolume;
            wallForce += force;
            rightFlux.CopyTo(leftFlux);
            if (downstreamMomentum is double momentumFlux)
            {
                wallForce += momentumFlux - rightFlux[equation.Momentum];
                leftFlux[equation.Momentum] = momentumFlux;
            }
            left = right;
        }
        return faces is not null ? Math.Min(cflTime, faceCflTime) : cflTime;
    }
}
