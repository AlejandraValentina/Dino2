using Dino2.Core.Thermochemistry;

namespace Dino2.Core.TwoStroke;

/// <summary>Extensive thermodynamic inventory for one pressure-equilibrated scavenging zone.</summary>
public sealed record ScavengingZoneState(double[] SpeciesKg, double InternalEnergyJ, double FreshTracerKg)
{
    public double MassKg => SpeciesThermodynamics.TotalMass(SpeciesKg);
}

public sealed record ScavengingZoneClosure(double PressurePa, double JetVolumeM3, double BulkVolumeM3,
    double JetTemperatureK, double BulkTemperatureK, double JetFreshFraction, double BulkFreshFraction);

/// <summary>Extensive species, energy (excluding p dV), and tracer sources for one zone.</summary>
public sealed record ScavengingZoneRate(double[] SpeciesKgPerS, double InternalEnergyJPerS,
    double FreshTracerKgPerS);

/// <summary>Common-pressure solution of the two-zone p dV work rates.</summary>
public sealed record ScavengingRateClosure(double PressurePaPerS, double JetVolumeM3PerS,
    double BulkVolumeM3PerS, double JetInternalEnergyJPerS, double BulkInternalEnergyJPerS);

/// <summary>Conservative two-zone exchange and common-pressure thermodynamic closure for 15C.</summary>
public static class ScavengingZones
{
    /// <summary>
    /// Solves the coupled mechanical work split at common pressure. Input energy rates contain
    /// advection/chemistry/heat but exclude p dV; output rates include the pressure work. All rates
    /// use seconds. Species sources are extensive and signed, and must be assembled from the same
    /// donor face flux on both sides of each connection.
    /// </summary>
    public static ScavengingRateClosure CloseRates(ScavengingZoneState jet, ScavengingZoneState bulk,
        ScavengingZoneRate jetSource, ScavengingZoneRate bulkSource, double totalVolumeM3,
        double totalVolumeRateM3PerS) =>
        CloseRates(jet, bulk, jetSource, bulkSource, totalVolumeM3, totalVolumeRateM3PerS, 0);

    internal static ScavengingRateClosure CloseRates(ScavengingZoneState jet, ScavengingZoneState bulk,
        ScavengingZoneRate jetSource, ScavengingZoneRate bulkSource, double totalVolumeM3,
        double totalVolumeRateM3PerS, double jetBirthPressureVolumeRate)
    {
        Validate(jet); Validate(bulk);
        ValidateRate(jetSource); ValidateRate(bulkSource);
        if (!(totalVolumeM3 > 0) || !double.IsFinite(totalVolumeM3 + totalVolumeRateM3PerS))
            throw new ArgumentOutOfRangeException(nameof(totalVolumeM3));
        var state = ClosePressure(jet, bulk, totalVolumeM3);
        double jetLambda = PressureWorkCoefficient(jet, state.JetTemperatureK);
        double bulkLambda = PressureWorkCoefficient(bulk, state.BulkTemperatureK);
        double jetS = 0, bulkS = 0;
        jetS += SourcePressureVolumeRate(jet, jetSource, state.JetTemperatureK, jetLambda);
        if (state.JetVolumeM3 == 0) jetS += jetBirthPressureVolumeRate;
        bulkS += SourcePressureVolumeRate(bulk, bulkSource, state.BulkTemperatureK, bulkLambda);
        double jetDenominator = 1 + jetLambda, bulkDenominator = 1 + bulkLambda;
        double denominator = state.JetVolumeM3 / jetDenominator + state.BulkVolumeM3 / bulkDenominator;
        if (!(denominator > 0)) throw new ArgumentException("No hay zonas activas para resolver el trabajo p dV.");
        double pressureRate = (jetS / jetDenominator + bulkS / bulkDenominator -
            state.PressurePa * totalVolumeRateM3PerS) / denominator;
        double jetVolumeRate = (jetS - state.JetVolumeM3 * pressureRate) /
            (jetDenominator * state.PressurePa);
        double bulkVolumeRate = totalVolumeRateM3PerS - jetVolumeRate;
        return new(pressureRate, jetVolumeRate, bulkVolumeRate,
            jetSource.InternalEnergyJPerS - state.PressurePa * jetVolumeRate,
            bulkSource.InternalEnergyJPerS - state.PressurePa * bulkVolumeRate);
    }

    /// <summary>
    /// Creates an extensive zone birth packet from accepted inflow. The p ΔV term converts
    /// total inflow enthalpy to internal energy. Sub-threshold packets retain their species,
    /// energy, and tracer and must be accumulated before becoming an active pressure volume.
    /// </summary>
    public static ScavengingZoneState FromInflow(ReadOnlySpan<double> speciesKg, double totalEnthalpyJ,
        double freshTracerKg, double pressurePa)
    {
        if (speciesKg.Length != SpeciesThermodynamics.ExtendedCount || !(pressurePa > 0) ||
            !double.IsFinite(totalEnthalpyJ + freshTracerKg + pressurePa) || freshTracerKg < 0)
            throw new ArgumentException("Paquete de activación multizona inválido.");
        double mass = SpeciesThermodynamics.TotalMass(speciesKg);
        if (!(mass > 0) || freshTracerKg > mass + 1e-12)
            throw new ArgumentException("El paquete de activación debe tener masa positiva y marcador acotado.");
        double volume = InflowPressureVolume(speciesKg, totalEnthalpyJ, pressurePa);
        var activated = new ScavengingZoneState(speciesKg.ToArray(), totalEnthalpyJ - pressurePa * volume,
            freshTracerKg);
        var massSpecificComposition = activated.SpeciesKg.Select(x => x / mass).ToArray();
        _ = SpeciesThermodynamics.Temperature(massSpecificComposition, activated.InternalEnergyJ / mass);
        Validate(activated);
        return activated;
    }

    internal static double InflowPressureVolume(ReadOnlySpan<double> species, double enthalpy, double pressure)
    {
        double mass = SpeciesThermodynamics.TotalMass(species);
        double lo = 200, hi = 6000;
        for (int i = 0; i < 64; i++)
        {
            double mid = (lo + hi) * .5;
            double h = 0;
            for (int k = 0; k < species.Length; k++) h += species[k] * SpeciesThermodynamics.H(k, mid);
            if (h < enthalpy) lo = mid; else hi = mid;
        }
        double temperature = (lo + hi) * .5;
        return mass * SpeciesThermodynamics.GasConstant(species) * temperature / pressure;
    }

    private static double PressureWorkCoefficient(ScavengingZoneState zone, double temperature)
    {
        double mass = zone.MassKg;
        if (mass <= 0) return 0;
        double gasCapacity = 0, cv = 0;
        for (int i = 0; i < zone.SpeciesKg.Length; i++)
        {
            double mi = zone.SpeciesKg[i];
            double ri = SpeciesSpecificGasConstant(i);
            gasCapacity += mi * ri;
            cv += mi * (SpeciesThermodynamics.Cp(i, temperature) - ri);
        }
        return gasCapacity / cv;
    }

    private static double SourcePressureVolumeRate(ScavengingZoneState zone, ScavengingZoneRate rate,
        double temperature, double lambda)
    {
        if (zone.MassKg <= 0) return 0;
        double source = lambda * rate.InternalEnergyJPerS;
        for (int i = 0; i < zone.SpeciesKg.Length; i++)
        {
            double ri = SpeciesSpecificGasConstant(i);
            source += (ri * temperature - lambda * SpeciesThermodynamics.U(i, temperature)) *
                rate.SpeciesKgPerS[i];
        }
        return source;
    }

    private static double SpeciesSpecificGasConstant(int species) =>
        8.31446261815324 / SpeciesThermodynamics.MolecularWeight(species);

    private static void ValidateRate(ScavengingZoneRate rate)
    {
        if (rate.SpeciesKgPerS is null || rate.SpeciesKgPerS.Length != SpeciesThermodynamics.ExtendedCount ||
            !double.IsFinite(rate.InternalEnergyJPerS + rate.FreshTracerKgPerS) ||
            rate.SpeciesKgPerS.Any(x => !double.IsFinite(x)))
            throw new ArgumentException("Fuente de zona multizona inválida.");
    }

    /// <summary>
    /// Exchanges equal masses in both directions. For well-mixed zones of fixed mass this is the
    /// exact exponential relaxation solution; species, total energy and fresh tracer are exchanged
    /// with each donor's own composition and static internal energy.
    /// </summary>
    public static (ScavengingZoneState Jet, ScavengingZoneState Bulk) Mix(
        ScavengingZoneState jet, ScavengingZoneState bulk, double conductanceKgPerS, double dtSeconds)
    {
        Validate(jet); Validate(bulk);
        if (!(conductanceKgPerS >= 0) || !(dtSeconds >= 0) ||
            !double.IsFinite(conductanceKgPerS + dtSeconds)) throw new ArgumentOutOfRangeException(nameof(dtSeconds));
        double mj = jet.MassKg, mb = bulk.MassKg;
        if (mj <= 0 || mb <= 0 || conductanceKgPerS == 0 || dtSeconds == 0) return (Clone(jet), Clone(bulk));
        double rate = conductanceKgPerS * (1 / mj + 1 / mb);
        double amount = Math.Min(Math.Min(mj, mb), (1 - Math.Exp(-rate * dtSeconds)) / (1 / mj + 1 / mb));
        double toBulk = amount / mj, toJet = amount / mb;
        int count = jet.SpeciesKg.Length;
        var jetSpecies = new double[count]; var bulkSpecies = new double[count];
        for (int i = 0; i < count; i++)
        {
            jetSpecies[i] = jet.SpeciesKg[i] * (1 - toBulk) + bulk.SpeciesKg[i] * toJet;
            bulkSpecies[i] = bulk.SpeciesKg[i] * (1 - toJet) + jet.SpeciesKg[i] * toBulk;
        }
        return (
            new(jetSpecies, jet.InternalEnergyJ * (1 - toBulk) + bulk.InternalEnergyJ * toJet,
                jet.FreshTracerKg * (1 - toBulk) + bulk.FreshTracerKg * toJet),
            new(bulkSpecies, bulk.InternalEnergyJ * (1 - toJet) + jet.InternalEnergyJ * toBulk,
                bulk.FreshTracerKg * (1 - toJet) + jet.FreshTracerKg * toBulk));
    }

    /// <summary>Closes pressure and per-zone volumes from each extensive inventory at fixed total volume.</summary>
    public static ScavengingZoneClosure ClosePressure(ScavengingZoneState jet, ScavengingZoneState bulk,
        double totalVolumeM3)
    {
        Validate(jet); Validate(bulk);
        if (!(totalVolumeM3 > 0) || !double.IsFinite(totalVolumeM3)) throw new ArgumentOutOfRangeException(nameof(totalVolumeM3));
        double bj = ThermalPressureVolume(jet, out double tj);
        double bb = ThermalPressureVolume(bulk, out double tb);
        if (!(bj + bb > 0)) throw new ArgumentException("Las zonas no contienen energía térmica positiva.");
        double pressure = (bj + bb) / totalVolumeM3;
        double vj = bj / pressure;
        double vb = totalVolumeM3 - vj;
        return new(pressure, vj, vb, tj, tb, Fraction(jet.FreshTracerKg, jet.MassKg), Fraction(bulk.FreshTracerKg, bulk.MassKg));
    }

    private static double ThermalPressureVolume(ScavengingZoneState zone, out double temperature)
    {
        if (zone.MassKg <= 0) { temperature = 0; return 0; }
        temperature = SpeciesThermodynamics.Temperature(zone.SpeciesKg, zone.InternalEnergyJ);
        return zone.MassKg * SpeciesThermodynamics.GasConstant(zone.SpeciesKg) * temperature;
    }

    private static double Fraction(double part, double whole) => whole > 0 ? Math.Clamp(part / whole, 0, 1) : 0;
    private static ScavengingZoneState Clone(ScavengingZoneState x) => new((double[])x.SpeciesKg.Clone(), x.InternalEnergyJ, x.FreshTracerKg);
    private static void Validate(ScavengingZoneState x)
    {
        if (x.SpeciesKg is null || x.SpeciesKg.Length != SpeciesThermodynamics.ExtendedCount)
            throw new ArgumentException("Inventario multizona: vector de especies ausente o con longitud incorrecta.");
        if (!double.IsFinite(x.InternalEnergyJ))
            throw new ArgumentException($"Inventario multizona: energía interna no finita ({x.InternalEnergyJ:G17} J).");
        if (!double.IsFinite(x.FreshTracerKg))
            throw new ArgumentException($"Inventario multizona: trazador no finito ({x.FreshTracerKg:G17} kg).");
        for (int i = 0; i < x.SpeciesKg.Length; i++)
            if (!double.IsFinite(x.SpeciesKg[i]) || x.SpeciesKg[i] < 0)
                throw new ArgumentException($"Inventario multizona: especie {SpeciesThermodynamics.Name(i)} negativa o no finita ({x.SpeciesKg[i]:G17} kg).");
        if (x.FreshTracerKg < 0 || x.FreshTracerKg > x.MassKg + 1e-12)
            throw new ArgumentException($"Inventario multizona: trazador {x.FreshTracerKg:G17} kg fuera de [0, masa {x.MassKg:G17} kg].");
    }
}
