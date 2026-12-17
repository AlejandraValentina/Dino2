using Dino2.Core.Thermochemistry;

namespace Dino2.Core.TwoStroke;

/// <summary>All energies refer to one EVO-to-EVO cycle. Net exhaust values are positive outward.
/// Sensible energy uses the 298.15 K formation enthalpy as the species datum.
/// Chemical potentials assume oxidation to CO2 and gaseous H2O.</summary>
public sealed record TwoStrokeCycleEnergy(double FuelAdmittedKg, double FuelIntakeReturnedKg,
    double FreshFuelExhaustedKg, double FreshFuelExhaustReturnedKg,
    double FuelAtIgnitionKg, double OxygenAtIgnitionKg, double ChemicalAtIgnitionJ,
    double AdmittedFuelEnergyJ, double FreshFuelNetExhaustEnergyJ,
    double SeedChemicalReleaseJ, double FrozenChemicalReleaseJ,
    double ChemicalPotentialChangeJ, double IntakeChemicalNetJ, double TailChemicalNetJ,
    double ExhaustPortSensibleNetJ, double IntakeSensibleNetJ, double TailSensibleNetJ,
    double SensibleInventoryChangeJ, double SensibleClosureJ,
    double MechanicalConstantJ, double MechanicalPressureJ, double MechanicalLinearJ, double MechanicalQuadraticJ);

internal readonly record struct CycleFlux(double FuelIn, double FuelBack, double FreshFuelOut, double FreshFuelBack,
    double PortSensibleOut, double IntakeSensibleIn, double TailSensibleOut, double IntakeChemicalIn, double TailChemicalOut,
    double FreshMetered, double FreshThroughReed, double TransferVolumeAtCylinder, double ExhaustOutMass,
    double ExhaustOutMassTemperature, ExhaustSpeciesFlux TailSpecies)
{
    public static CycleFlux operator +(CycleFlux a, CycleFlux b) => new(
        a.FuelIn + b.FuelIn, a.FuelBack + b.FuelBack, a.FreshFuelOut + b.FreshFuelOut, a.FreshFuelBack + b.FreshFuelBack,
        a.PortSensibleOut + b.PortSensibleOut, a.IntakeSensibleIn + b.IntakeSensibleIn,
        a.TailSensibleOut + b.TailSensibleOut, a.IntakeChemicalIn + b.IntakeChemicalIn, a.TailChemicalOut + b.TailChemicalOut,
        a.FreshMetered + b.FreshMetered, a.FreshThroughReed + b.FreshThroughReed,
        a.TransferVolumeAtCylinder + b.TransferVolumeAtCylinder, a.ExhaustOutMass + b.ExhaustOutMass,
        a.ExhaustOutMassTemperature + b.ExhaustOutMassTemperature, a.TailSpecies + b.TailSpecies);

    public static CycleFlux operator *(double scale, CycleFlux a) => new(
        scale * a.FuelIn, scale * a.FuelBack, scale * a.FreshFuelOut, scale * a.FreshFuelBack,
        scale * a.PortSensibleOut, scale * a.IntakeSensibleIn, scale * a.TailSensibleOut,
        scale * a.IntakeChemicalIn, scale * a.TailChemicalOut,
        scale * a.FreshMetered, scale * a.FreshThroughReed, scale * a.TransferVolumeAtCylinder,
        scale * a.ExhaustOutMass, scale * a.ExhaustOutMassTemperature, scale * a.TailSpecies);
}

internal readonly record struct ExhaustSpeciesFlux(double Fuel, double Oxygen, double Nitrogen,
    double CarbonDioxide, double Water, double CarbonMonoxide, double Hydrogen)
{
    public static ExhaustSpeciesFlux operator +(ExhaustSpeciesFlux a, ExhaustSpeciesFlux b) => new(
        a.Fuel + b.Fuel, a.Oxygen + b.Oxygen, a.Nitrogen + b.Nitrogen, a.CarbonDioxide + b.CarbonDioxide,
        a.Water + b.Water, a.CarbonMonoxide + b.CarbonMonoxide, a.Hydrogen + b.Hydrogen);

    public static ExhaustSpeciesFlux operator *(double scale, ExhaustSpeciesFlux flux) => new(
        scale * flux.Fuel, scale * flux.Oxygen, scale * flux.Nitrogen, scale * flux.CarbonDioxide,
        scale * flux.Water, scale * flux.CarbonMonoxide, scale * flux.Hydrogen);

    public double[] ToArray() => [Fuel, Oxygen, Nitrogen, CarbonDioxide, Water, CarbonMonoxide, Hydrogen];
}

public sealed partial class TwoStrokeSimulator
{
    private static readonly double[] FormationDatum = Enumerable.Range(0, N)
        .Select(SpeciesThermodynamics.FormationEnthalpy).ToArray();
    private static readonly double[] OxidationPotential =
    [
        SpeciesThermodynamics.LowerHeatingValue, 0, 0, 0, 0,
        CompleteOxidationHeat(5, 3), CompleteOxidationHeat(6, 4)
    ];

    private bool observeCycleEnergy;

    private static double CompleteOxidationHeat(int reactant, int product) =>
        (FormationDatum[reactant] * SpeciesThermodynamics.MolecularWeight(reactant) +
         FormationDatum[1] * SpeciesThermodynamics.MolecularWeight(1) / 2 -
         FormationDatum[product] * SpeciesThermodynamics.MolecularWeight(product)) /
        SpeciesThermodynamics.MolecularWeight(reactant);

    private static double ProjectSpecies(ReadOnlySpan<double> species, ReadOnlySpan<double> datum)
    {
        double total = 0;
        for (int i = 0; i < N; i++) total += species[i] * datum[i];
        return total;
    }

    private TwoStrokeCycleEnergy BuildCycleEnergy(CycleFlux flux, ReadOnlySpan<double> state,
        ReadOnlySpan<double> initialSpecies, ReadOnlySpan<double> finalSpecies, ReadOnlySpan<double> chemistry,
        double totalEnergyChange, double fuelAtIgnition, double oxygenAtIgnition, double chemicalAtIgnition,
        double reedLoss, double radiationClosure, double peakPressure)
    {
        Span<double> delta = stackalloc double[N];
        for (int i = 0; i < N; i++) delta[i] = finalSpecies[i] - initialSpecies[i];
        double sensibleChange = totalEnergyChange - ProjectSpecies(delta, FormationDatum);
        double formationRelease = RestrictedOxidation.FormationRelease(chemistry);
        double sensibleClosure = sensibleChange + state[Wc] + state[Wk] + state[Q] - state[DuctHeat] -
            flux.IntakeSensibleIn + flux.TailSensibleOut - formationRelease + reedLoss + radiationClosure;
        double volume = c.Geometry.DisplacementM3;
        return new(flux.FuelIn, flux.FuelBack, flux.FreshFuelOut, flux.FreshFuelBack,
            fuelAtIgnition, oxygenAtIgnition, chemicalAtIgnition, flux.FuelIn * OxidationPotential[0],
            (flux.FreshFuelOut - flux.FreshFuelBack) * OxidationPotential[0], burnFuel * burnSeedHeatPerKg,
            formationRelease, ProjectSpecies(delta, OxidationPotential), flux.IntakeChemicalIn, flux.TailChemicalOut,
            flux.PortSensibleOut, flux.IntakeSensibleIn, flux.TailSensibleOut, sensibleChange, sensibleClosure,
            c.FrictionModel == TwoStrokeFrictionModel.Blair1996 ? 0 : volume * c.Friction.ConstantPa,
            c.FrictionModel == TwoStrokeFrictionModel.Blair1996 ? 0 : volume * c.Friction.PeakPressureFactor * peakPressure,
            volume * (c.FrictionModel == TwoStrokeFrictionModel.Blair1996 ? 3150 : c.Friction.SpeedPaPerMPerS) * meanSpeed,
            c.FrictionModel == TwoStrokeFrictionModel.Blair1996 ? 0 : volume * c.Friction.SpeedSquaredPaPerM2PerS2 * meanSpeed * meanSpeed);
    }
}
