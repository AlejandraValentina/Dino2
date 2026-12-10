namespace Dino2.Core.Thermochemistry;

/// <summary>Premixed, externally specified burned-mass history with restricted UV products.
/// The residual fraction supplied with the inlet is a mass fraction of cooled stoichiometric products.</summary>
public sealed record RestrictedOxidationOptions(double InletResidualMassFraction = 0)
{
    // Rich allocation removes oxygen from CO2 to CO first: deficit = 25 - 2·O2/fuel stays ≤ 8 mol O
    // (no H2 allocation, CO2 moles ≥ 0) exactly for φ ≤ 25/17. Beyond it the CO/H2 split is not
    // determined by the seed allocation and the species set cannot close the balance.
    internal const double MaximumPhi = 25.0 / 17.0;

    internal void Validate(double afr)
    {
        double phi = SpeciesThermodynamics.StoichiometricAfr / afr;
        if (!(phi is >= .8 and <= MaximumPhi) || !(InletResidualMassFraction is >= 0 and <= .30))
            throw new ArgumentException("La oxidación UV parcial de investigación admite φ fresca 0,8–1,47 y residuo en admisión 0–0,30.");
    }
}

internal static class RestrictedOxidation
{
    internal static void Reaction(double fuel, double oxygen, Span<double> ratios)
    {
        if (!(fuel > 0 && oxygen > 0))
            throw new FourStroke.ModelDomainException("La oxidación parcial requiere combustible y oxígeno atrapados.");
        double fuelMoles = fuel / SpeciesThermodynamics.MolecularWeight(0);
        double oxygenPerFuel = Math.Min(12.5, oxygen / SpeciesThermodynamics.MolecularWeight(1) / fuelMoles);
        double phi = 12.5 * fuelMoles * SpeciesThermodynamics.MolecularWeight(1) / oxygen;
        if (!(phi is >= .75 and <= RestrictedOxidationOptions.MaximumPhi + 1e-10))
            throw new FourStroke.ModelDomainException($"φ global al inicio de combustión {phi:G5} fuera de 0,75–1,47 para UV parcial.");
        // Allocate the missing oxygen atoms to CO first and then H2. This
        // seed gives the correct C/H/O inventory at every burned-mass fraction.
        double deficit = 25 - 2 * oxygenPerFuel;
        double co = Math.Min(8, deficit), h2 = deficit - co;
        ratios[0] = -1;
        ratios[1] = Mass(-oxygenPerFuel, 1);
        ratios[2] = 0;
        ratios[3] = Mass(8 - co, 3);
        ratios[4] = Mass(9 - h2, 4);
        ratios[5] = Mass(co, 5);
        ratios[6] = Mass(h2, 6);
    }

    internal static double[] IntakeMixture(double afr, RestrictedOxidationOptions options)
    {
        double[] fresh = [.. SpeciesThermodynamics.FreshMixture(afr), 0, 0];
        double[] egr = ReservoirProducts(SpeciesThermodynamics.StoichiometricAfr);
        double residual = options.InletResidualMassFraction;
        for (int i = 0; i < fresh.Length; i++)
            fresh[i] = (1 - residual) * fresh[i] + residual * egr[i];
        return fresh;
    }

    internal static double[] ReservoirProducts(double afr)
    {
        double[] products = [.. SpeciesThermodynamics.FreshMixture(afr), 0, 0];
        Span<double> ratios = stackalloc double[SpeciesThermodynamics.ExtendedCount];
        Reaction(products[0], products[1], ratios);
        double fuel = products[0];
        for (int i = 0; i < products.Length; i++)
            products[i] += fuel * ratios[i];
        // The stoichiometric oxygen subtraction can be one ulp below zero.
        products[1] = Math.Max(0, products[1]);
        return products;
    }

    internal static double FormationRelease(ReadOnlySpan<double> change)
    {
        double result = 0;
        for (int i = 0; i < change.Length; i++)
            result -= change[i] * SpeciesThermodynamics.H(i, 298.15);
        return result;
    }

    private static double Mass(double moles, int species) =>
        moles * SpeciesThermodynamics.MolecularWeight(species) / SpeciesThermodynamics.MolecularWeight(0);
}
