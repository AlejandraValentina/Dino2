using System.Globalization;
using Dino2.Core.FourStroke;
using Dino2.Core.Thermochemistry;

internal static class ThermodynamicDiagnosticsChecks
{
    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private static void Near(double actual, double expected, double tolerance, string name) =>
        Require(double.IsFinite(actual) && Math.Abs(actual-expected) <= tolerance,
            $"{name}: expected {expected:R}, actual {actual:R}");

    internal static void Run(string output)
    {
        Directory.CreateDirectory(output);
        const double r = 8.31446261815324, p = 101325, t = 500;
        double S(double[] m, double temp, double pressure) => ThermodynamicDiagnostics.MixtureEntropy(m,temp,pressure);
        double[] oxygen = [0,SpeciesThermodynamics.MolecularWeight(1),0,0,0];
        double[] nitrogen = [0,0,SpeciesThermodynamics.MolecularWeight(2),0,0];
        var mixed = oxygen.Zip(nitrogen,(a,b)=>a+b).ToArray();
        Near(S(mixed,t,p)-S(oxygen,t,p)-S(nitrogen,t,p),2*r*Math.Log(2),1e-10,"ideal equimolar mixing");
        Near(S(mixed,t,p/2)-S(mixed,t,p),2*r*Math.Log(2),1e-10,"ideal isothermal volume doubling");
        Near(S(mixed.Select(x=>2*x).ToArray(),t,p),2*S(mixed,t,p),1e-10,"entropy is extensive");
        Near(S([..mixed,0,0],t,p),S(mixed,t,p),1e-10,"zero species");
        double enthalpyDerivative = mixed.Select((m,i)=>m*SpeciesThermodynamics.Cp(i,t)).Sum()/t;
        Near((S(mixed,t+.01,p)-S(mixed,t-.01,p))/.02,enthalpyDerivative,1e-7,"ds/dT=cp/T");
        double q = SpeciesThermodynamics.Energy(mixed,400)-SpeciesThermodynamics.Energy(mixed,t);
        double sgen = ThermodynamicDiagnostics.ClosedEntropyProduction(S(mixed,t,p),S(mixed,400,p*400/t),(q,300));
        Require(sgen>0,"finite temperature heat exchange must generate entropy");
        Console.WriteLine(FormattableString.Invariant($"PASS mixing: {2*r*Math.Log(2):R} J/K; cooling Sgen={sgen:R} J/K"));

        using var csv = File.CreateText(Path.Combine(output,"restricted-uv.csv"));
        csv.WriteLine("phi,initial_t_k,initial_p_pa,seed_t_k,equilibrium_t_k,equilibrium_p_pa,co_kg,h2_kg,o2_kg,energy_residual_j,max_element_residual_kg,entropy_change_j_k,equilibrium_entropy_gain_j_k");
        foreach(double phi in new[]{.8,.95,1,1.05,1.15,1.3})
        foreach(var (temperature,pressure) in new[]{(300d,1e5),(600d,2e6),(800d,3e6)})
        {
            double[] fresh = [..SpeciesThermodynamics.FreshMixture(SpeciesThermodynamics.StoichiometricAfr/phi),0,0];
            double[] seed = ThermodynamicDiagnostics.RestrictedProductSeed(phi);
            Near(seed.Sum(),1,2e-14,"seed mass");
            Require(seed.All(m=>m>=0),"nonnegative seed");
            double volume = SpeciesThermodynamics.GasConstant(fresh)*temperature/pressure;
            double energy = SpeciesThermodynamics.Energy(fresh,temperature);
            double seedT = SpeciesThermodynamics.Temperature(seed,energy);
            var products = new double[7];
            double finalT = ProductEquilibrium.Solve(seed,energy,volume,products);
            double finalP = SpeciesThermodynamics.GasConstant(products)*finalT/volume;
            double seedP = SpeciesThermodynamics.GasConstant(seed)*seedT/volume;
            Near(products.Sum(),1,2e-13,"product mass");
            Require(products.All(m=>m>=0),"nonnegative equilibrium products");
            double elemental = 0;
            for(int e=0;e<4;e++)
            {
                double error = Enumerable.Range(0,7).Sum(i=>(products[i]-fresh[i])*SpeciesThermodynamics.ElementMassFraction(i,e));
                elemental = Math.Max(elemental,Math.Abs(error));
            }
            Require(elemental<2e-13,"element closure");
            double energyError = SpeciesThermodynamics.Energy(products,finalT)-energy;
            Near(energyError,0,2e-6,"UV energy");
            double entropy = S(products,finalT,finalP)-S(fresh,temperature,pressure);
            double equilibriumGain = S(products,finalT,finalP)-S(seed,seedT,seedP);
            Require(entropy>0 && equilibriumGain>=-1e-7,"entropy increase in adiabatic rigid vessel");
            csv.WriteLine(FormattableString.Invariant($"{phi:R},{temperature:R},{pressure:R},{seedT:R},{finalT:R},{finalP:R},{products[5]:R},{products[6]:R},{products[1]:R},{energyError:R},{elemental:R},{entropy:R},{equilibriumGain:R}"));
        }
        Console.WriteLine("PASS 18 restricted UV cases, mass/elements/energy/entropy");

        var configuration = ThermochemicalOptions.EquilibriumExample with { Speeds=new(3000,3000,1) };
        var result = EngineSimulation.Run(configuration).Points.Single();
        var left = result.Trace.Single(x=>x.AngleDeg==configuration.IntakeValve.ClosesDeg);
        var right = result.Trace.Single(x=>x.AngleDeg==configuration.ExhaustValve.OpensDeg);
        double heat = -(right.WallHeatJ-left.WallHeatJ);
        double generation = ThermodynamicDiagnostics.ClosedEntropyProduction(
            S(left.Composition.ToArray(true),left.TemperatureK,left.PressurePa),
            S(right.Composition.ToArray(true),right.TemperatureK,right.PressurePa),
            (heat,configuration.Thermal.WallTemperatureK));
        Require(generation>0,"closed fired 4T interval entropy production");
        double speed = 2*configuration.Geometry.StrokeM*result.Rpm/60;
        var f = LossDiagnostics.Decompose(configuration.Friction,result.PeakPressurePa,speed);
        Near(f.TotalPa*configuration.Geometry.DisplacementM3,result.FrictionWorkJ,1e-8,"friction work");
        Near(result.NetWorkJ-result.FrictionWorkJ,result.BrakePowerW*120/result.Rpm,1e-8,"brake work");
        using var report = File.CreateText(Path.Combine(output,"closed-4t.csv"));
        report.WriteLine("rpm,start_deg,end_deg,heat_into_gas_j,entropy_generation_j_k,friction_constant_pa,friction_peak_pa,friction_linear_pa,friction_quadratic_pa,friction_work_j,net_work_j,brake_work_j");
        report.WriteLine(FormattableString.Invariant($"{result.Rpm},{left.AngleDeg:R},{right.AngleDeg:R},{heat:R},{generation:R},{f.ConstantPa:R},{f.PeakPressurePa:R},{f.LinearSpeedPa:R},{f.QuadraticSpeedPa:R},{result.FrictionWorkJ:R},{result.NetWorkJ:R},{result.BrakePowerW*120/result.Rpm:R}"));
        Console.WriteLine(FormattableString.Invariant($"PASS closed 4T interval Sgen={generation:R} J/K; friction={f.TotalPa:R} Pa"));
    }
}
