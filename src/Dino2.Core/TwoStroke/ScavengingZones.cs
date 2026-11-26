using Dino2.Core.Thermochemistry;

namespace Dino2.Core.TwoStroke;

/// <summary>Extensive thermodynamic inventory for one pressure-equilibrated scavenging zone.</summary>
public sealed record ScavengingZoneState(double[] SpeciesKg, double InternalEnergyJ, double FreshTracerKg)
{
    public double MassKg => SpeciesThermodynamics.TotalMass(SpeciesKg);
}

public sealed record ScavengingZoneClosure(double PressurePa, double JetVolumeM3, double BulkVolumeM3,
    double JetTemperatureK, double BulkTemperatureK, double JetFreshFraction, double BulkFreshFraction);

/// <summary>Conservative two-zone exchange and common-pressure thermodynamic closure for 15C.</summary>
public static class ScavengingZones
{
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
        if (zone.MassKg <= 1e-10) { temperature = 0; return 0; }
        temperature = SpeciesThermodynamics.Temperature(zone.SpeciesKg, zone.InternalEnergyJ);
        return zone.MassKg * SpeciesThermodynamics.GasConstant(zone.SpeciesKg) * temperature;
    }

    private static double Fraction(double part, double whole) => whole > 0 ? Math.Clamp(part / whole, 0, 1) : 0;
    private static ScavengingZoneState Clone(ScavengingZoneState x) => new((double[])x.SpeciesKg.Clone(), x.InternalEnergyJ, x.FreshTracerKg);
    private static void Validate(ScavengingZoneState x)
    {
        if (x.SpeciesKg is null || x.SpeciesKg.Length != SpeciesThermodynamics.ExtendedCount ||
            !double.IsFinite(x.InternalEnergyJ + x.FreshTracerKg) ||
            x.FreshTracerKg < 0 || x.FreshTracerKg > x.MassKg + 1e-12 ||
            x.SpeciesKg.Any(m => !double.IsFinite(m) || m < 0))
            throw new ArgumentException("Inventario multizona inválido.");
    }
}
