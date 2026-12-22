using System.Diagnostics;
using System.Text.Json;
using Dino2.Core.FourStroke;
using Dino2.Core.Thermochemistry;
using Dino2.Core.Supercharging;
using Dino2.Core.Combustion;
using Dino2.Core.TwoStroke;
using Dino2.Storage;

string output = "artifacts/stage2"; Directory.CreateDirectory(output);
var options = new JsonSerializerOptions { WriteIndented = true };
void Save(string name, object value) => File.WriteAllText(Path.Combine(output, name), JsonSerializer.Serialize(value, options));
var tests = new List<(string, Action)>();
void Test(string name, Action action) => tests.Add((name, action));
void Assert(bool condition, string message) { if (!condition) throw new Exception(message); }
void Near(double a, double b, double tolerance) => Assert(double.IsFinite(a) && Math.Abs(a - b) <= tolerance, $"Expected {b:R}, actual {a:R}");
void Reject(Action action)
{
    try { action(); } catch (Exception ex) when (ex is ArgumentException or ArithmeticException or InvalidDataException or JsonException) { return; }
    throw new Exception("Invalid input accepted");
}
var c = ThermochemicalOptions.Example;
var one = c with { Speeds = new(3000, 3000, 1) };
FourStrokePoint? baseline = null;

Test("Generic turbine expansion and turbo-shaft energy balance, equilibrium and zero-speed step", () =>
{
    var inlet = new TurbineInlet(300000, 1000, 1.33, 287);
    var turbine = new GenericTurbineModel(.72, .96);
    var expansion = turbine.Evaluate(inlet, 150000, .2);
    double expectedIsentropic = inlet.HeatCapacityJPerKgK *
        (inlet.TotalTemperatureK - inlet.TotalTemperatureK * Math.Pow(.5, (inlet.Gamma - 1) / inlet.Gamma));
    Near(expansion.IsentropicSpecificWorkJPerKg, expectedIsentropic, 1e-8);
    Near(expansion.GasPowerW, expansion.MassFlowKgPerS * expansion.GasSpecificWorkJPerKg, 1e-10);
    Near(expansion.GasPowerW, expansion.ShaftPowerW + expansion.MechanicalLossW, 1e-10);
    Assert(expansion.DomainStatus == TurbineDomainStatus.Inside && expansion.OutletTotalTemperatureK < inlet.TotalTemperatureK,
        "Declared turbine expansion did not extract energy.");

    var shaft = new TurboShaftModel(new TurboShaftParameters(.0002, .01, 0, 200000));
    var equilibrium = shaft.FindEquilibrium(_ => 10000, rpm => rpm * .08, 1000, 190000);
    Assert(equilibrium.Found && Math.Abs(equilibrium.ResidualPowerW) < .01, "Shaft power equilibrium did not close.");
    var initial = shaft.StateAt(0);
    var accelerated = shaft.Advance(initial, .01, 100, 0);
    Near(accelerated.StoredEnergyJ, 1, .001);
    Near(shaft.EnergyAt(accelerated.SpeedRpm), accelerated.StoredEnergyJ, 1e-10);
    Reject(() => shaft.Advance(initial with { StoredEnergyJ = 1 }, .01, 100, 0));
    var noRoot = shaft.FindEquilibrium(_ => 0, _ => 1000, 1000, 190000);
    Assert(!noRoot.Found && double.IsNaN(noRoot.SpeedRpm), "Missing shaft equilibrium was not explicit.");
    Reject(() => shaft.Advance(initial, .1, 1e8, 0));
});
Test("Turbine map convention, two-axis interpolation, round-trip and explicit coverage limits", () =>
{
    var metadata = new TurbineMapMetadata("Synthetic test fixture", "map-1", "analytic test fixture", "2026-12-17",
        TurbineMapDataKind.Synthetic, 100000, 300, TurbineMapOutletConvention.StaticPressure,
        "Unit-test values; not manufacturer data.");
    var map = new TurbineMap(metadata,
    [
        new(100000, [new(2, .1, .6), new(4, .2, .8)]),
        new(200000, [new(2, .2, .7), new(4, .4, .9)])
    ]);
    var result = map.Evaluate(new(300000, 300, 1.33, 287), 150000, 100000);
    Assert(result.DomainStatus == TurbineMapDomainStatus.Inside, "In-domain map point rejected.");
    Near(result.CorrectedMassFlowKgPerS, .225, 1e-12);
    Near(result.MassFlowKgPerS!.Value, .675, 1e-12);
    Near(result.IsentropicEfficiency!.Value, .75, 1e-12);
    Assert(map.Evaluate(new(300000, 300, 1.33, 287), 50000, 100000).DomainStatus == TurbineMapDomainStatus.OutsideSpeed,
        "Out-of-speed map point was not flagged.");
    Assert(map.Evaluate(new(300000, 300, 1.33, 287), 150000, 50000).DomainStatus == TurbineMapDomainStatus.OutsideExpansionRatio,
        "Out-of-expansion map point was not flagged.");
    var fromJson = TurbineMap.FromJson(map.ToJson());
    var fromCsv = TurbineMap.FromCsv(map.ToCsv());
    Near(fromJson.Evaluate(new(300000, 300, 1.33, 287), 150000, 100000).MassFlowKgPerS!.Value, .675, 1e-12);
    Near(fromCsv.Evaluate(new(300000, 300, 1.33, 287), 150000, 100000).IsentropicEfficiency!.Value, .75, 1e-12);
    Reject(() => _ = new TurbineMap(metadata,
    [new(100000, [new(2, .2, .6), new(4, .1, .8)]), new(200000, [new(2, .2, .7), new(4, .4, .9)])]));
});

Test("Turbo shaft response to prescribed engine demand, enthalpy and wastegate steps", () =>
{
    var turbine = new GasLinkComponent(GasLinkComponentKind.Turbine)
    { TurboShaftId = "prescribed", TurbineEffectiveAreaM2 = .0002, TurbineTotalToTotalEfficiency = .7 };
    var wastegate = new GasLinkComponent(GasLinkComponentKind.Wastegate)
    { OpeningMode = BypassOpeningMode.Fixed, GeometricAreaM2 = .0008, DischargeCoefficient = .75 };
    var intake = new CompressorInlet(100000, 320, 100000 / (287.0 * 320), 1.39, 287);
    var tail = new CompressorInlet(105000, 800, 105000 / (287.0 * 800), 1.33, 287);
    var compressor = new RootsCompressorParameters(.00008, 1e-5, .95);
    double TurbinePower(double temperature, double opening)
    {
        double low = tail.PressurePa, high = 500000;
        GasComponentEvaluation? expansion = null;
        for (int i = 0; i < 45; i++)
        {
            double p = (low + high) / 2;
            var inlet = new CompressorInlet(p, temperature, p / (287 * temperature), tail.Gamma, 287);
            expansion = GasLinkComponentEvaluator.Evaluate(turbine, inlet, tail, 4000, 50000);
            var gate = GasLinkComponentEvaluator.Evaluate(wastegate with { FixedFraction = opening }, inlet, tail, 4000);
            if (gate.MassFlowKgPerS + expansion.MassFlowKgPerS < .07) low = p; else high = p;
        }
        return expansion!.TurbineShaftPowerW;
    }
    double warm = TurbinePower(950, .3), hot = TurbinePower(1150, .3), open = TurbinePower(1150, .65);
    Assert(hot > warm && open < hot, "Exhaust enthalpy and wastegate must produce distinct shaft power.");
    var rotor = new TurboShaftModel(new(.00005, .001, 0, 220000));
    double Demand(double rpm, double p) => Math.Max(0, RootsCompressorModel.Evaluate(compressor, intake, rpm, p).ShaftPowerW);
    var root = rotor.FindEquilibrium(_ => warm, rpm => Demand(rpm, 145000), 10000, 200000);
    Assert(root.Found, "Initial governed equilibrium must be bracketed");
    var start = rotor.StateAt(root.SpeedRpm);
    TurboShaftState Segment(TurboShaftModel model, TurboShaftState state, double duration, double dt, double turbineW, double pressure)
    {
        double work = 0, initialEnergy = state.StoredEnergyJ;
        for (int i = 0; i < (int)Math.Round(duration / dt); i++)
        {
            double load = Demand(state.SpeedRpm, pressure);
            work += dt * model.Balance(state.SpeedRpm, turbineW, load).NetPowerW;
            state = model.Advance(state, dt, turbineW, load);
        }
        Near(state.StoredEnergyJ - initialEnergy, work, 1e-8);
        return state;
    }
    var rising = Segment(rotor, start, .5, .002, hot, 145000);
    var heavy = new TurboShaftModel(new(.0001, .001, 0, 220000));
    var heavyResponse = Segment(heavy, heavy.StateAt(start.SpeedRpm), .5, .002, hot, 145000);
    var loadIncreased = Segment(rotor, rising, .5, .002, hot, 165000);
    var gateOpened = Segment(rotor, loadIncreased, .5, .002, open, 165000);
    Assert(rising.SpeedRpm > heavyResponse.SpeedRpm && heavyResponse.SpeedRpm > start.SpeedRpm &&
        loadIncreased.SpeedRpm < rising.SpeedRpm && gateOpened.SpeedRpm < loadIncreased.SpeedRpm,
        "Direction of speed response to heating, inertia, demand and wastegate");
    var restarted = JsonSerializer.Deserialize<TurboShaftState>(JsonSerializer.Serialize(loadIncreased))!;
    Near(Segment(rotor, restarted, .5, .002, open, 165000).SpeedRpm, gateOpened.SpeedRpm, 1e-8);
    double coarse = Segment(rotor, start, .5, .05, hot, 145000).SpeedRpm;
    double medium = Segment(rotor, start, .5, .025, hot, 145000).SpeedRpm;
    double fine = Segment(rotor, start, .5, .0125, hot, 145000).SpeedRpm;
    double reference = Segment(rotor, start, .5, .001, hot, 145000).SpeedRpm;
    Assert(Math.Abs(fine - reference) < Math.Abs(medium - reference) && Math.Abs(medium - reference) < Math.Abs(coarse - reference),
        "Time step refinement of shaft energy integration");
    Console.WriteLine(FormattableString.Invariant($"SHAFT-PRESCRIBED warmW={warm:F3} hotW={hot:F3} openW={open:F3} initialRpm={start.SpeedRpm:F2} heatedRpm={rising.SpeedRpm:F2} doubledInertiaRpm={heavyResponse.SpeedRpm:F2} loadRpm={loadIncreased.SpeedRpm:F2} gateRpm={gateOpened.SpeedRpm:F2} refinementRpm={coarse:F3}/{medium:F3}/{fine:F3}/{reference:F3}"));
});

Test("Stoichiometric species, elemental conservation and derived chemical energy", () =>
{
    Near(Enumerable.Range(0,5).Sum(SpeciesThermodynamics.ReactionMassRatio), 0, 1e-14);
    for (int e = 0; e < 4; e++)
        Near(Enumerable.Range(0,5).Sum(i => SpeciesThermodynamics.ReactionMassRatio(i) * SpeciesThermodynamics.ElementMassFraction(i,e)), 0, 1e-14);
    foreach (double phi in new[] { .8, 1.0 })
    {
        var fresh = SpeciesThermodynamics.FreshMixture(SpeciesThermodynamics.StoichiometricAfr / phi);
        var products = SpeciesThermodynamics.ExhaustMixture(SpeciesThermodynamics.StoichiometricAfr / phi);
        Near(fresh.Sum(), 1, 1e-14); Near(products.Sum(), 1, 1e-14);
        Assert(products.All(x => x >= 0) && products[0] == 0, "Products contain negative species or fuel");
        for (int e = 0; e < 4; e++) Near(Enumerable.Range(0,5).Sum(i => (fresh[i] - products[i]) * SpeciesThermodynamics.ElementMassFraction(i,e)), 0, 1e-14);
    }
    Assert(SpeciesThermodynamics.LowerHeatingValue is > 43e6 and < 46e6, "Gaseous iso-octane LHV outside reference interval");
    Near(SpeciesThermodynamics.H(3,298.15) * SpeciesThermodynamics.MolecularWeight(3), -393510, 100);
    Near(SpeciesThermodynamics.H(4,298.15) * SpeciesThermodynamics.MolecularWeight(4), -241826, 100);
});
Test("Temperature-dependent mixture U, cp, R and inversion; NASA reference vectors", () =>
{
    var vectors = new List<object>();
    foreach (double t in new[] { 250.0, 298.15, 700, 999, 1001, 1800, 2800, 5000 })
    for (int i = 0; i < 5; i++)
    {
        Near((SpeciesThermodynamics.H(i,t+.001)-SpeciesThermodynamics.H(i,t-.001))/.002, SpeciesThermodynamics.Cp(i,t), .001);
        vectors.Add(new { species=SpeciesThermodynamics.Name(i),t,cp=SpeciesThermodynamics.Cp(i,t),h=SpeciesThermodynamics.H(i,t),u=SpeciesThermodynamics.U(i,t) });
    }
    var fresh = SpeciesThermodynamics.FreshMixture(c.Combustion.AirFuelRatio);
    var products = SpeciesThermodynamics.ExhaustMixture(c.Combustion.AirFuelRatio);
    foreach (var mass in new[] { fresh, products, fresh.Zip(products,(a,b)=>(a+b)/2).ToArray() })
    foreach (double t in new[] { 250.0, 320, 999.9, 1000.1, 2400, 5000 })
        Near(SpeciesThermodynamics.Temperature(mass, SpeciesThermodynamics.Energy(mass,t)),t,1e-7);
    Assert(Math.Abs(SpeciesThermodynamics.GasConstant(fresh)-SpeciesThermodynamics.GasConstant(products))>1, "Composition does not change R");
    Save("thermo-vectors.json", vectors);
});
Test("Closed constant-volume reaction conserves total chemical energy without extra LHV", () =>
{
    var fresh = SpeciesThermodynamics.FreshMixture(c.Combustion.AirFuelRatio);
    var products = SpeciesThermodynamics.ExhaustMixture(c.Combustion.AirFuelRatio);
    var cases = new List<object>();
    foreach (double t in new[] { 300.0, 600, 800 })
    {
        double energy = SpeciesThermodynamics.Energy(fresh,t);
        double burnedT = SpeciesThermodynamics.Temperature(products,energy);
        Near(SpeciesThermodynamics.Energy(products,burnedT), energy, 1e-5);
        Assert(burnedT > 2200 && burnedT < 4000, "Frozen product flame temperature implausible");
        cases.Add(new { initialTemperatureK=t, totalSpecificEnergy=energy, productTemperatureK=burnedT, fresh, products });
    }
    Save("constant-volume.json",cases);
});
Test("Two-zone common pressure, interzone transfer, reaction and RK4 refinement", () =>
{
    double[] fresh = SpeciesThermodynamics.FreshMixture(c.Combustion.AirFuelRatio).Select(x => x * .001).ToArray();
    double volume = fresh.Select((m,i) => m / SpeciesThermodynamics.MolecularWeight(i)).Sum() *
        TwoZoneThermodynamics.UniversalGasConstantJPerMolK * 500 / 101325;
    var initial = TwoZoneState.Initialize(fresh, 500);
    var p0 = TwoZoneThermodynamics.Resolve(initial, volume);
    Near(p0.PressurePa, 101325, 1e-7);
    Near(p0.UnburnedVolumeM3 + p0.BurnedVolumeM3, volume, 1e-15);

    // Adiabatic compression: closed composition and energy, p follows T and V.
    var compressed = initial;
    const int compressionSteps = 100;
    double dt = 1e-5, vdot = -volume * .1, compressionWork = 0;
    for (int i=0;i<compressionSteps;i++)
    {
        var beforePoint = TwoZoneThermodynamics.Resolve(compressed, volume + vdot*i*dt);
        compressed = TwoZoneThermodynamics.AdvanceRk4(compressed, new(volume + vdot*i*dt, vdot), dt);
        var afterPoint = TwoZoneThermodynamics.Resolve(compressed, volume + vdot*(i+1)*dt);
        compressionWork -= (beforePoint.PressurePa + afterPoint.PressurePa) * .5 * vdot * dt;
    }
    var pc = TwoZoneThermodynamics.Resolve(compressed, volume + vdot*compressionSteps*dt);
    Near(compressed.UnburnedInternalEnergyJ-initial.UnburnedInternalEnergyJ, compressionWork, 2e-7);
    Assert(pc.PressurePa > p0.PressurePa && pc.UnburnedTemperatureK > 500, "Adiabatic compression did not raise p and T.");

    // Start with an explicitly accounted entrained parcel at the same temperature.
    double entrained = .0001;
    double[] parcel = fresh.Select(x => x * entrained / fresh.Sum()).ToArray();
    double[] remainder = fresh.Zip(parcel, (a,b) => a-b).ToArray();
    var two = new TwoZoneState(.001, entrained, 0, remainder,
        SpeciesThermodynamics.Energy(remainder, 500), parcel, SpeciesThermodynamics.Energy(parcel, 500), parcel);
    two.Validate();
    double e0 = two.UnburnedInternalEnergyJ + two.BurnedInternalEnergyJ;
    double[] totals0 = two.UnburnedSpeciesKg.Zip(two.BurnedSpeciesKg, (a,b)=>a+b).ToArray();
    var transfer = TwoZoneThermodynamics.AdvanceRk4(two, new(volume,0,EntrainmentRateKgPerS:1e-4,BurnUpTimeS:1e9),1e-5);
    Near(transfer.UnburnedInternalEnergyJ+transfer.BurnedInternalEnergyJ,e0,1e-8);
    for(int i=0;i<totals0.Length;i++) Near(transfer.UnburnedSpeciesKg[i]+transfer.BurnedSpeciesKg[i],totals0[i],1e-14);
    transfer.Validate();
    for(int e=0;e<4;e++)
    {
        double before=Enumerable.Range(0,5).Sum(i=>totals0[i]*SpeciesThermodynamics.ElementMassFraction(i,e));
        double after=Enumerable.Range(0,5).Sum(i=>(transfer.UnburnedSpeciesKg[i]+transfer.BurnedSpeciesKg[i])*SpeciesThermodynamics.ElementMassFraction(i,e));
        Near(after,before,1e-14);
    }

    var reacting = TwoZoneThermodynamics.AdvanceRk4(two, new(volume,0,BurnUpTimeS:1e-4),1e-5);
    var pr = TwoZoneThermodynamics.Resolve(reacting,volume);
    Near(reacting.UnburnedInternalEnergyJ+reacting.BurnedInternalEnergyJ,e0,1e-7);
    Assert(pr.PressurePa > p0.PressurePa && reacting.BurnedSpeciesKg[0] < parcel[0], "Formation-energy reaction did not raise pressure/consume fuel.");
    reacting.Validate();
    Assert(SpeciesThermodynamics.TotalMass(reacting.PendingFreshSpeciesKg) < entrained,
        "Burning did not reduce the separately accounted pending-fresh inventory.");

    var expanding=two; double work=0, vdotReaction=volume*.05, h=1e-6;
    double startEnergy=two.UnburnedInternalEnergyJ+two.BurnedInternalEnergyJ;
    for(int i=0;i<10;i++)
    {
        double v=volume+vdotReaction*i*h;
        double pBefore=TwoZoneThermodynamics.Resolve(expanding,v).PressurePa;
        expanding=TwoZoneThermodynamics.AdvanceRk4(expanding,new(v,vdotReaction,BurnUpTimeS:1e-4),h);
        double pAfter=TwoZoneThermodynamics.Resolve(expanding,v+vdotReaction*h).PressurePa;
        work+=(pBefore+pAfter)*.5*vdotReaction*h;
    }
    Near(expanding.UnburnedInternalEnergyJ+expanding.BurnedInternalEnergyJ-startEnergy,-work,3e-7);

    TwoZoneState Integrate(double h, int n)
    {
        var result=two;
        for(int i=0;i<n;i++) result=TwoZoneThermodynamics.AdvanceRk4(result,new(volume,0,BurnUpTimeS:1e-4),h);
        return result;
    }
    var coarse=Integrate(2e-5,5); var fine=Integrate(1e-5,10); var reference=Integrate(5e-6,20);
    Assert(Math.Abs(fine.BurnedSpeciesKg[0]-reference.BurnedSpeciesKg[0]) <
        Math.Abs(coarse.BurnedSpeciesKg[0]-reference.BurnedSpeciesKg[0]),
        "RK4 temporal refinement did not converge toward the finest step.");

    // After the unentrained charge is exhausted, the already entrained parcel
    // must continue burning without asking for a positive unburned density.
    double burnedMass=.0009, pendingMass=.0001, fuelUsed=burnedMass*fresh[0]/.001;
    double[] products=fresh.Select((m,i)=>m+fuelUsed*SpeciesThermodynamics.ReactionMassRatio(i)).ToArray();
    double[] pendingFresh=SpeciesThermodynamics.FreshMixture(c.Combustion.AirFuelRatio).Select(x=>x*pendingMass).ToArray();
    var exhausted=new TwoZoneState(.001,.001,burnedMass,new double[5],0,products,
        SpeciesThermodynamics.Energy(products,1800),pendingFresh);
    exhausted.Validate();
    var stillBurning=TwoZoneThermodynamics.AdvanceRk4(exhausted,new(volume,0,BurnUpTimeS:1e-3),1e-4);
    Assert(stillBurning.BurnedMassKg>burnedMass && SpeciesThermodynamics.TotalMass(stillBurning.PendingFreshSpeciesKg)<pendingMass,
        "Pending burn stalled after the unentrained zone was depleted.");
    stillBurning.Validate();
});
Test("Two-zone flame geometry couples pending fresh volume and flags correlation limits", () =>
{
    double[] fresh=SpeciesThermodynamics.FreshMixture(SpeciesThermodynamics.StoichiometricAfr).Select(x=>x*.001).ToArray();
    double entrained=.0001;
    double[] parcel=fresh.Select(x=>x*entrained/fresh.Sum()).ToArray();
    double[] remainder=fresh.Zip(parcel,(a,b)=>a-b).ToArray();
    var state=new TwoZoneState(.001,entrained,0,remainder,SpeciesThermodynamics.Energy(remainder,500),
        parcel,SpeciesThermodynamics.Energy(parcel,500),parcel);
    var chamber=new CylindricalChamber(.08,.04);
    double volume=fresh.Select((m,i)=>m/SpeciesThermodynamics.MolecularWeight(i)).Sum()*
        TwoZoneThermodynamics.UniversalGasConstantJPerMolK*500/2e6;
    var coupled=EntrainmentTwoZoneCoupler.Evaluate(state,volume,chamber,.02,1,0,5,
        new(.1,.05,.001,32));
    Assert(coupled.Status==EntrainmentCouplingStatus.InsideDomain,"In-domain flame geometry rejected.");
    Assert(coupled.EntrainmentRateKgPerS>0&&coupled.FlameAreaM2>0&&coupled.FlameRadiusM>0,"No front entrainment.");
    Near(coupled.TargetEnclosedVolumeM3,TwoZoneThermodynamics.Resolve(state,volume).BurnedVolumeM3,1e-12);
    Assert(Math.Abs(coupled.GeometricVolumeResidualM3)<2e-7*volume,"Flame-volume inverse failed to close.");
    var outside=EntrainmentTwoZoneCoupler.Evaluate(state,volume,chamber,.02,.7,0,5,new(.1,.05,.001,32));
    Assert(outside.Status==EntrainmentCouplingStatus.OutsideCorrelationDomain,"Out-of-range phi was not exposed.");
    var noKernel=TwoZoneState.Initialize(fresh,500);
    var missingKernel=EntrainmentTwoZoneCoupler.Evaluate(noKernel,volume,chamber,.02,1,0,5,new(.1,.05,.001,32));
    Assert(missingKernel.Status==EntrainmentCouplingStatus.GeometryNotRepresentable,
        "A zero-mass state was silently assigned a finite kernel volume.");

    var parameters=new EntrainmentCouplingParameters(.1,.05,.001,32);
    var seeded=TwoZoneState.InitializeWithKernel(fresh,500,volume,chamber,.02,parameters);
    seeded.Validate();
    Assert(seeded.EntrainedMassKg>0&&seeded.BurnedMassKg==0,"Kernel seed must transfer finite fresh mass without marking it burned.");
    for(int i=0;i<5;i++) Near(seeded.UnburnedSpeciesKg[i]+seeded.BurnedSpeciesKg[i],fresh[i],1e-15);
    Near(seeded.UnburnedInternalEnergyJ+seeded.BurnedInternalEnergyJ,SpeciesThermodynamics.Energy(fresh,500),1e-10);
    var seededPoint=TwoZoneThermodynamics.Resolve(seeded,volume);
    var seededGeometry=EntrainmentTwoZoneCoupler.Evaluate(seeded,volume,chamber,.02,1,0,5,parameters);
    Assert(seededGeometry.Status==EntrainmentCouplingStatus.InsideDomain,"Conservatively seeded kernel was rejected.");
    Near(seededGeometry.FlameRadiusM,chamber.BoreM*parameters.KernelRadiusToBore,1e-8);
    Assert(seededPoint.BurnedVolumeM3>0,"Seeded kernel has no second-zone volume.");

    var fullyBurnedSpecies=parcel.Select((m,i)=>m+parcel[0]*SpeciesThermodynamics.ReactionMassRatio(i)).ToArray();
    var fullyBurned=new TwoZoneState(.001,entrained,entrained,remainder,SpeciesThermodynamics.Energy(remainder,500),
        fullyBurnedSpecies,SpeciesThermodynamics.Energy(fullyBurnedSpecies,1800),new double[5]);
    fullyBurned.Validate();
    var burnedPoint=TwoZoneThermodynamics.Resolve(fullyBurned,volume);
    var burnedGeometry=EntrainmentTwoZoneCoupler.Evaluate(fullyBurned,volume,chamber,.02,1,0,5,parameters);
    Assert(burnedGeometry.Status==EntrainmentCouplingStatus.InsideDomain,"Fully burned-zone state rejected.");
    Near(burnedGeometry.TargetEnclosedVolumeM3,burnedPoint.BurnedVolumeM3,1e-15);
    Assert(burnedPoint.BurnedVolumeM3>seededPoint.BurnedVolumeM3,
        "Hot products did not expand the second-zone volume while retaining its fresh-mass history.");

    // REG-SCI-01: an exhausted unburned zone holds no fresh mixture to entrain.
    // Resolve substitutes the burned-gas temperature there, so the empirical
    // correlation domain must not reject that substituted value; the entrainment
    // rate stays zero and pending mixture keeps burning through its burn-up time.
    // Fully burned stoichiometric products scaled to the entrained mass. ExhaustMixture
    // clamps the roundoff oxygen to zero, keeping every species nonnegative so the state
    // passes Validate while the unburned zone stays empty (massU = 0 <= 1e-14).
    double[] exhaustedProducts=SpeciesThermodynamics.ExhaustMixture(SpeciesThermodynamics.StoichiometricAfr)
        .Select(x=>x*.001).ToArray();
    var exhaustedZone=new TwoZoneState(.001,.001,.001,new double[5],0,exhaustedProducts,
        SpeciesThermodynamics.Energy(exhaustedProducts,1800),new double[5]);
    exhaustedZone.Validate();
    var exhaustedPoint=TwoZoneThermodynamics.Resolve(exhaustedZone,volume);
    Assert(exhaustedPoint.UnburnedTemperatureK>700,
        "Exhausted-zone point did not substitute the burned-gas temperature.");
    var exhaustedGeometry=EntrainmentTwoZoneCoupler.Evaluate(exhaustedZone,volume,chamber,.02,1,0,5,parameters);
    Assert(exhaustedGeometry.Status==EntrainmentCouplingStatus.InsideDomain,
        "Exhausted unburned zone was rejected by the substituted-temperature domain check.");
    Assert(exhaustedGeometry.EntrainmentRateKgPerS==0,
        "Exhausted unburned zone must not entrain fresh mixture.");

    // REG-SCI-01-FU-02: the 1977 stoichiometric fit rejects temperatures above
    // 750 K, so the exhausted-zone closure must project the substituted state
    // onto the fit domain instead of evaluating it outside that domain.
    Assert(exhaustedPoint.BurnedTemperatureK>750,
        "Exhausted-zone fixture did not produce a substituted burned-gas temperature above the 1977 fit range.");
    Save("reg-sci-01-fu-02-exhausted-1977.json", new
    {
        BurnedTemperatureK=exhaustedPoint.BurnedTemperatureK,
        PressurePa=exhaustedPoint.PressurePa,
        UnburnedTemperatureK=exhaustedPoint.UnburnedTemperatureK,
        EquivalenceRatio=1.0,
        ResidualFraction=0.0,
        ClosureTemperatureK=Math.Clamp(exhaustedPoint.BurnedTemperatureK,298,750),
        ClosurePressurePa=Math.Clamp(exhaustedPoint.PressurePa,.4*101325,40*101325)
    });
    var exhausted1977Parameters=parameters with
    {
        LaminarCorrelation=LaminarFlameSpeedCorrelation.Metghalchi1977ThesisIsooctaneStoichiometric
    };
    var exhausted1977Geometry=EntrainmentTwoZoneCoupler.Evaluate(exhaustedZone,volume,chamber,.02,1,0,5,
        exhausted1977Parameters);
    Assert(exhausted1977Geometry.Status==EntrainmentCouplingStatus.InsideDomain,
        "Exhausted 1977 correlation state was rejected despite zero fresh mixture.");
    Assert(exhausted1977Geometry.EntrainmentRateKgPerS==0,
        "Exhausted 1977 correlation state must not entrain fresh mixture.");
    Assert(double.IsFinite(exhausted1977Geometry.LaminarSpeedMPerS)&&exhausted1977Geometry.LaminarSpeedMPerS>0&&
        double.IsFinite(exhausted1977Geometry.BurnUpTimeS)&&exhausted1977Geometry.BurnUpTimeS>0,
        "Exhausted 1977 closure must keep sl and tau finite and positive.");
    Near(exhausted1977Geometry.BurnUpTimeS,exhausted1977Geometry.IntegralScaleM/exhausted1977Geometry.LaminarSpeedMPerS,1e-12);
    double exhausted1977Closure=ConditionedBurn.Metghalchi1977IsooctaneSpeed(
        Math.Clamp(exhaustedPoint.BurnedTemperatureK,298,750),
        Math.Clamp(exhaustedPoint.PressurePa,.4*101325,40*101325),1,0);
    Near(exhausted1977Geometry.LaminarSpeedMPerS,exhausted1977Closure,1e-12);

    // The guard must remain effective whenever fresh mass exists: a genuinely
    // out-of-range fresh temperature is still rejected, not silently accepted.
    var hotFresh=TwoZoneState.Initialize(fresh,800);
    var hotFreshGeometry=EntrainmentTwoZoneCoupler.Evaluate(hotFresh,volume,chamber,.02,1,0,5,parameters);
    Assert(hotFreshGeometry.Status==EntrainmentCouplingStatus.OutsideCorrelationDomain,
        "The correlation domain guard must still reject out-of-range fresh temperature.");
    var hotFresh1977Geometry=EntrainmentTwoZoneCoupler.Evaluate(hotFresh,volume,chamber,.02,1,0,5,
        exhausted1977Parameters);
    Assert(hotFresh1977Geometry.Status==EntrainmentCouplingStatus.OutsideCorrelationDomain,
        "The 1977 domain guard must still reject fresh temperature above 750 K.");

    var none=ConfinedFlameGeometry.Contacts(chamber,new(0,0,.02,.01),1e-8);
    var head=ConfinedFlameGeometry.Contacts(chamber,new(0,0,.038,.005),1e-8);
    var piston=ConfinedFlameGeometry.Contacts(chamber,new(0,0,.002,.005),1e-8);
    var liner=ConfinedFlameGeometry.Contacts(chamber,new(.038,0,.02,.003),1e-8);
    Assert(!none.Head&&!none.Piston&&!none.Liner,"A small centered flame falsely touches a wall.");
    Assert(head.Head&&!head.Piston&&!head.Liner,"Culata contact classification");
    Assert(piston.Piston&&!piston.Head&&!piston.Liner,"Piston contact classification");
    Assert(liner.Liner&&!liner.Head&&!liner.Piston,"Centered radial liner contact classification");
});
Test("Laminar correlation and conditioned duration respond to temperature, pressure, dilution and RPM", () =>
{
    double speed = ConditionedBurn.LaminarSpeed(600,2e6,1,.05);
    Assert(ConditionedBurn.LaminarSpeed(650,2e6,1,.05)>speed, "Temperature trend wrong");
    Assert(ConditionedBurn.LaminarSpeed(600,3e6,1,.05)<speed, "Pressure trend wrong");
    Assert(ConditionedBurn.LaminarSpeed(600,2e6,1,.1)<speed, "Dilution trend wrong");
    Assert(ConditionedBurn.DurationSeconds(c,6000,600,2e6,.05)<ConditionedBurn.DurationSeconds(c,3000,600,2e6,.05), "No RPM dependence of burn duration");
    Assert(ConditionedBurn.DurationSeconds(c with{Combustion=c.Combustion with{AirFuelRatio=SpeciesThermodynamics.StoichiometricAfr/.8}},3000,600,2e6,.05)>
        ConditionedBurn.DurationSeconds(c,3000,600,2e6,.05),"Reference normalization canceled the lean-mixture flame-speed response");
    Assert(ConditionedBurn.IsWithinMetghalchi1977IsooctaneRange(715,6e5,1,.05),
        "Documented 1977 stoichiometric fit rejected its measured temperature range");
    Assert(!ConditionedBurn.IsWithinPracticalRange(715,6e5,1,.05),
        "The 1982 correlation's conservative practical domain must remain unchanged");
    double early = ConditionedBurn.Metghalchi1977IsooctaneSpeed(715,6e5,1,.05);
    Assert(early > 0 && double.IsFinite(early), "1977 fit returned an invalid flame speed");
    Near(ConditionedBurn.Metghalchi1977IsooctaneSpeed(298,101325,1,0), .27, 1e-12);
    Near(ConditionedBurn.Metghalchi1977IsooctaneSpeed(298,101325,1,.1), .2371, 1e-12);
    Near(ConditionedBurn.Metghalchi1977IsooctaneSpeed(298,101325,1,.2), .185, 1e-12);
    Reject(() => ConditionedBurn.Metghalchi1977IsooctaneSpeed(751,6e5,1,.05));
    Reject(() => ConditionedBurn.Metghalchi1977IsooctaneSpeed(715,6e5,.99,.05));
    double[] phi = [.8,1,1.2], measured = [.1925,.2700,.2763];
    Save("published-correlation-reproduction.json", phi.Select((f,i)=>new { phi=f, publishedFitReferenceSpeed=measured[i], implementedCorrelationSpeed=ConditionedBurn.LaminarSpeed(298,101325,f,0),
        note="Same-paper fitted data, NOT independent engine validation" }).ToArray());
});
void CheckPracticalCombustionDomain()
{
    var settings = ThermochemicalOptions.Default;
    bool Inside(double t, double p, double phi = 1, double residual = .05) =>
        ConditionedBurn.IsWithinPracticalRange(t,p,phi,residual);
    Assert(Inside(350,101325) && Inside(700,50*101325), "Inclusive published limits");
    Assert(!Inside(349.999,101325) && !Inside(700.001,101325), "Temperature extrapolation");
    Assert(!Inside(500,101324) && !Inside(500,50*101325+1), "Pressure extrapolation");
    Assert(!Inside(500,101325,.95,.05) && Inside(500,101325,.95,0), "Dilution restricted to stoichiometric data");
    Assert(!Inside(500,101325,1,.201) && !Inside(double.NaN,101325), "Invalid domain");
    Assert(ConditionedBurn.UsesExtrapolation(settings with { ReferenceTemperatureK=325 },500,2e6,1,.05), "Reference temperature extrapolation");
    Assert(ConditionedBurn.UsesExtrapolation(settings with { ReferencePressurePa=.6*101325 },500,2e6,1,.05), "Reference pressure extrapolation");
    Assert(!ConditionedBurn.UsesExtrapolation(settings with { BurnLaw=BurnLaw.PrescribedWiebe },325,.6*101325,1,.05), "Prescribed law does not use correlation");
    var configuration = c with { Ducts=null };
    var fresh=SpeciesThermodynamics.FreshMixture(configuration.Combustion.AirFuelRatio);
    var exhaust=SpeciesThermodynamics.ExhaustMixture(configuration.Combustion.AirFuelRatio);
    foreach(var (t,p,expected) in new[]{(500d,5*101325d,false),(325d,5*101325d,true),(500d,.6*101325d,true),(725d,5*101325d,true)})
    {
        var cylinder=new ReactiveCylinder(configuration,3000);
        const double residual=.05;
        double[] fractions=fresh.Zip(exhaust,(a,b)=>a*(1-residual)+b*residual).ToArray();
        double volume=SliderCrank.At(configuration.Geometry,cylinder.BurnStart).VolumeM3;
        double mass=p*volume/(SpeciesThermodynamics.GasConstant(fractions)*t);
        double[] state=new double[cylinder.Dimension];
        for(int i=0;i<5;i++) state[i]=fractions[i]*mass;
        state[5]=SpeciesThermodynamics.Energy(fractions,t)*mass;
        state[11]=mass*(1-residual)*configuration.Combustion.AirFuelRatio/(configuration.Combustion.AirFuelRatio+1);
        cylinder.BeginReaction(state);
        Assert(cylinder.ExtrapolatedCorrelation==expected,$"Wrong SOC classification: {t} K, {p} Pa");
        Near(cylinder.BurnDuration,6*3000*ConditionedBurn.DurationSeconds(configuration,3000,cylinder.SocT,cylinder.SocP,cylinder.SocResidual),1e-12);
        Console.WriteLine($"SOC {t} K, {p} Pa: extrapolated={cylinder.ExtrapolatedCorrelation}; duration={cylinder.BurnDuration:R}");
    }
}
if (args is ["--combustion-domain"]) { CheckPracticalCombustionDomain(); Console.WriteLine("PASS AC-05 practical combustion domain"); return 0; }
Test("AC-05 practical combustion correlation domain and unchanged duration", CheckPracticalCombustionDomain);

Test("Open reactive cycle closes mass, all species, elements and total energy", () =>
{
    baseline = ReactiveSimulator.Simulate(one,3000);
    var p=baseline; var d=p.Chemistry!;
    Near(p.MassResidualKg,0,1e-12); Near(p.EnergyResidualJ,0,1e-7);
    Near(d.MaximumSpeciesResidualKg,0,1e-12); Near(d.MaximumElementResidualKg,0,1e-12);
    Near(p.HeatReleasedJ,d.FuelConsumedKg*SpeciesThermodynamics.LowerHeatingValue,1e-9);
    foreach (var sample in p.Trace)
    {
        var masses=sample.Composition.ToArray();
        Near(masses.Sum(),sample.MassKg,1e-14);
        Assert(masses.All(v=>v>=-1e-13),"Negative species");
        Near(sample.PressurePa*sample.VolumeM3,sample.MassKg*SpeciesThermodynamics.GasConstant(masses)*sample.TemperatureK,1e-8);
        Near(SpeciesThermodynamics.Energy(masses,sample.TemperatureK),sample.InternalEnergyJ,1e-8);
    }
    Assert(p.PeriodicError<c.Solver.PeriodicTolerance,"Species periodicity not reached");
    Assert(d.Ca10Deg<d.Ca50Deg&&d.Ca50Deg<d.Ca90Deg,"Burn phasing unordered");
    Console.WriteLine($"Reactive 3000: W={p.NetWorkJ:R}J Pb={p.BrakePowerW:R}W Tpeak={p.PeakTemperatureK:F2}K duration={d.BurnDurationDeg:F3}deg");
});
Test("4T entrainment is coupled from global SOC through conservative EVO reunion", () =>
{
    var options = c.Thermochemistry! with
    {
        BurnLaw = BurnLaw.EntrainmentTwoZone,
        Entrainment = new(.3, .05, .03, 32)
    };
    var config = one with
    {
        Geometry = one.Geometry with { CompressionRatio = 6 },
        ExhaustValve = one.ExhaustValve with { OpensDeg = 450 },
        Speeds = new(1500, 1500, 1), Thermochemistry = options,
        Solver = c.Solver with { MaximumStepDeg = 1, RelativeTolerance = 2e-6, PeriodicTolerance = 2e-5, MaximumCycles = 40 }
    };
    var result = ReactiveSimulator.Simulate(config, 1500);
    Assert(result.EntrainmentTrace is { Count: > 2 }, "No accepted two-zone trace was recorded");
    var trace = result.EntrainmentTrace!;
    Assert(trace.All(x => x.PressurePa > 0 && x.UnburnedTemperatureK > 0 && x.BurnedTemperatureK > 0), "Invalid zonal state");
    Assert(trace[^1].BurnedMassKg > trace[0].BurnedMassKg, "The flame did not consume any fresh entrained parcel");
    int firstContact = trace.ToList().FindIndex(x => x.TouchesHead || x.TouchesPiston || x.TouchesLiner);
    Assert(firstContact >= 0 && trace.Skip(firstContact + 1).Any(x => x.BurnedMassKg > trace[firstContact].BurnedMassKg),
        "No continued combustion was observed after wall contact");
    Near(result.EnergyResidualJ, 0, 2e-6);
    Near(result.Chemistry!.MaximumSpeciesResidualKg, 0, 2e-9);
    Assert(double.IsNaN(result.Chemistry.Ca50Deg) || (result.Chemistry.Ca10Deg < result.Chemistry.Ca50Deg && result.Chemistry.Ca50Deg < result.Chemistry.Ca90Deg),
        "Mass burn phases are not ordered or explicitly unavailable");
    Save("entrainment-4t-1500rpm.json", config);
    var rows = new List<string> { "angle_deg,pressure_Pa,T_unburned_K,T_entrained_K,V_unburned_m3,V_entrained_m3,Me_kg,Mb_kg,burn_rate_kg_s,flame_area_m2,flame_radius_m,touches_head,touches_piston,touches_liner,work_J,wall_heat_J,fuel_consumed_kg,available_mass_kg,pending_mass_kg,available_fuel_kg,remaining_oxygen_kg,rho_unburned_kg_m3,laminar_speed_m_s,turbulence_intensity_m_s,effective_flame_speed_m_s,integral_scale_m,burnup_time_s,entrainment_rate_kg_s,fuel_consumption_rate_kg_s,chemical_heat_release_W,correlation_domain" };
    foreach (var x in trace)
        rows.Add(string.Join(",", new object[] { x.AngleDeg, x.PressurePa, x.UnburnedTemperatureK,
            x.BurnedTemperatureK, x.UnburnedVolumeM3, x.EntrainedZoneVolumeM3, x.EntrainedMassKg, x.BurnedMassKg,
            x.BurnRateKgPerS, x.FlameAreaM2, x.FlameRadiusM, x.TouchesHead, x.TouchesPiston, x.TouchesLiner,
            x.PistonWorkJ, x.WallHeatJ, x.FuelConsumedKg, x.AvailableMassKg, x.PendingMassKg,
            x.AvailableFuelKg, x.RemainingOxygenKg, x.UnburnedDensityKgPerM3, x.LaminarSpeedMPerS,
            x.TurbulenceIntensityMPerS, x.EffectiveFlameSpeedMPerS, x.IntegralScaleM, x.BurnUpTimeS,
            x.EntrainmentRateKgPerS, x.FuelConsumptionRateKgPerS, x.ChemicalHeatReleaseW,
            x.CorrelationDomain }.Select(v => v is double d ? d.ToString("R", System.Globalization.CultureInfo.InvariantCulture) : v.ToString())));
    File.WriteAllLines(Path.Combine(output, "entrainment-4t-1500rpm.csv"), rows);
    Assert(result.PeriodicError < config.Solver.PeriodicTolerance, "Entrainment cycles did not converge periodically");
    Assert(result.RejectedSteps > 0, "Adaptive comparison did not reject any trial step");
    Assert(result.EntrainmentReunion is not null && Math.Abs(result.EntrainmentReunion.EnergyResidualJ) < 1e-12,
        "4T zone reunion diagnostics were not recorded conservatively");
    Save("entrainment-4t-reunion.json", result.EntrainmentReunion!);
    var temporal = ReactiveSimulator.Simulate(config with
    {
        Solver = config.Solver with { MaximumStepDeg = .5, RelativeTolerance = 2e-6, PeriodicTolerance = 2e-5 }
    }, 1500);
    var geometric = ReactiveSimulator.Simulate(config with
    {
        Thermochemistry = options with { Entrainment = options.Entrainment! with { GeometryIntervals = 64 } }
    }, 1500);
    Near(temporal.NetWorkJ, result.NetWorkJ, Math.Max(.2, .01 * Math.Abs(result.NetWorkJ)));
    Near(geometric.NetWorkJ, result.NetWorkJ, Math.Max(.2, .02 * Math.Abs(result.NetWorkJ)));
    var wiebe = ReactiveSimulator.Simulate(config with
    {
        Thermochemistry = options with { BurnLaw = BurnLaw.PrescribedWiebe, Entrainment = null }
    }, 1500);
    var mk = ReactiveSimulator.Simulate(config with
    {
        Thermochemistry = options with { BurnLaw = BurnLaw.ConditionScaledWiebe, Entrainment = null }
    }, 1500);
    static string PhaseValue(double value) => double.IsFinite(value)
        ? value.ToString("R", System.Globalization.CultureInfo.InvariantCulture) : "NA";
    File.WriteAllLines(Path.Combine(output, "entrainment-comparison.csv"), new[]
    {
        "engine,model,rpm,indicated_work_J,peak_pressure_Pa,fuel_consumed_kg,ca10_deg,ca50_deg,ca90_deg,cycles",
        $"4T,Wiebe,{wiebe.Rpm},{PhaseValue(wiebe.NetWorkJ)},{PhaseValue(wiebe.PeakPressurePa)},{PhaseValue(wiebe.Chemistry!.FuelConsumedKg)},{PhaseValue(wiebe.Chemistry.Ca10Deg)},{PhaseValue(wiebe.Chemistry.Ca50Deg)},{PhaseValue(wiebe.Chemistry.Ca90Deg)},{wiebe.Cycles}",
        $"4T,MK-condition-scaled,{mk.Rpm},{PhaseValue(mk.NetWorkJ)},{PhaseValue(mk.PeakPressurePa)},{PhaseValue(mk.Chemistry!.FuelConsumedKg)},{PhaseValue(mk.Chemistry.Ca10Deg)},{PhaseValue(mk.Chemistry.Ca50Deg)},{PhaseValue(mk.Chemistry.Ca90Deg)},{mk.Cycles}",
        $"4T,Entrainment-two-zone,{result.Rpm},{PhaseValue(result.NetWorkJ)},{PhaseValue(result.PeakPressurePa)},{PhaseValue(result.Chemistry.FuelConsumedKg)},{PhaseValue(result.Chemistry.Ca10Deg)},{PhaseValue(result.Chemistry.Ca50Deg)},{PhaseValue(result.Chemistry.Ca90Deg)},{result.Cycles}"
    });
    Save("entrainment-4t-refinement.json", new
    {
        baseCase = new { result.NetWorkJ, result.PeakPressurePa, result.Cycles, result.AcceptedSteps, result.RejectedSteps, result.ElapsedMilliseconds, result.RhsEvaluations },
        temporal = new { temporal.NetWorkJ, temporal.PeakPressurePa, temporal.Cycles, temporal.AcceptedSteps, temporal.RejectedSteps, temporal.ElapsedMilliseconds, temporal.RhsEvaluations },
        geometry = new { geometric.NetWorkJ, geometric.PeakPressurePa, geometric.Cycles, geometric.AcceptedSteps, geometric.RejectedSteps, geometric.ElapsedMilliseconds, geometric.RhsEvaluations }
    });
    Save("entrainment-4t-diagnostics.json", new
    {
        result.Chemistry.MaximumSpeciesResidualKg, result.Chemistry.MaximumElementResidualKg,
        result.Chemistry.FuelConsumedKg, result.Chemistry.BurnDurationDeg,
        result.Chemistry.SocTemperatureK, result.Chemistry.SocPressurePa, result.Chemistry.SocResidualFraction,
        Ca10Deg = double.IsFinite(result.Chemistry.Ca10Deg) ? result.Chemistry.Ca10Deg : (double?)null,
        Ca50Deg = double.IsFinite(result.Chemistry.Ca50Deg) ? result.Chemistry.Ca50Deg : (double?)null,
        Ca90Deg = double.IsFinite(result.Chemistry.Ca90Deg) ? result.Chemistry.Ca90Deg : (double?)null,
        result.Chemistry.FlameCorrelationExtrapolated, result.Chemistry.ModelLimitations,
        result.EnergyResidualJ, result.PeriodicError, result.Cycles, result.AcceptedSteps, result.RejectedSteps,
        result.ElapsedMilliseconds, result.RhsEvaluations, result.NetWorkJ, result.PeakPressurePa
    });
    Console.WriteLine($"ENTRAINMENT4T rpm={result.Rpm} cycles={result.Cycles} accepted={result.AcceptedSteps} rejected={result.RejectedSteps} burn={result.Chemistry.FuelConsumedKg:R}kg CA50={result.Chemistry.Ca50Deg:R}deg dE={result.EnergyResidualJ:R}J elapsed={result.ElapsedMilliseconds:F1}ms rhs={result.RhsEvaluations}");
    var laminarSurface = ReactiveSimulator.Simulate(config with
    {
        Thermochemistry = options with { Entrainment = options.Entrainment! with
            { BurningFormulation = EntrainmentBurningFormulation.LaminarSurfacePlusPendingFirstOrder } }
    }, 1500);
    Assert(laminarSurface.PeriodicError < config.Solver.PeriodicTolerance, "Laminar-surface variant lost periodicity");
    Near(laminarSurface.EnergyResidualJ, 0, 2e-6);
    Assert(laminarSurface.Chemistry!.MaximumSpeciesResidualKg < 2e-9 &&
        laminarSurface.Chemistry.MaximumElementResidualKg < 2e-9,
        "Laminar-surface variant broke species or element conservation");
    Assert(laminarSurface.Chemistry!.FuelConsumedKg > result.Chemistry.FuelConsumedKg,
        "Laminar-surface contribution did not increase actual fuel consumption");
    Save("entrainment-4t-laminar-surface-comparison.json", new
    {
        legacy = new { result.Chemistry.FuelConsumedKg,
            Ca10 = double.IsFinite(result.Chemistry.Ca10Deg) ? result.Chemistry.Ca10Deg : (double?)null,
            Ca50 = double.IsFinite(result.Chemistry.Ca50Deg) ? result.Chemistry.Ca50Deg : (double?)null,
            Ca90 = double.IsFinite(result.Chemistry.Ca90Deg) ? result.Chemistry.Ca90Deg : (double?)null,
            result.NetWorkJ, result.PeakPressurePa, result.EnergyResidualJ, result.PeriodicError },
        candidate = new { laminarSurface.Chemistry!.FuelConsumedKg,
            Ca10 = double.IsFinite(laminarSurface.Chemistry.Ca10Deg) ? laminarSurface.Chemistry.Ca10Deg : (double?)null,
            Ca50 = double.IsFinite(laminarSurface.Chemistry.Ca50Deg) ? laminarSurface.Chemistry.Ca50Deg : (double?)null,
            Ca90 = double.IsFinite(laminarSurface.Chemistry.Ca90Deg) ? laminarSurface.Chemistry.Ca90Deg : (double?)null,
            laminarSurface.NetWorkJ,
            laminarSurface.PeakPressurePa, laminarSurface.EnergyResidualJ, laminarSurface.PeriodicError,
            laminarSurface.Cycles, laminarSurface.AcceptedSteps, laminarSurface.RejectedSteps }
    });
    var candidateRows = new List<string> { "angle_deg,Me_kg,Mb_kg,pending_kg,fuel_consumed_kg,laminar_speed_m_s,uT_m_s,integral_scale_m,tau_s,entrainment_rate_kg_s,burn_rate_kg_s,chemical_heat_release_W" };
    candidateRows.AddRange(laminarSurface.EntrainmentTrace!.Select(x => string.Join(",", new[] { x.AngleDeg,
        x.EntrainedMassKg, x.BurnedMassKg, x.PendingMassKg, x.FuelConsumedKg, x.LaminarSpeedMPerS,
        x.TurbulenceIntensityMPerS, x.IntegralScaleM, x.BurnUpTimeS, x.EntrainmentRateKgPerS,
        x.BurnRateKgPerS, x.ChemicalHeatReleaseW }.Select(v => v.ToString("R", System.Globalization.CultureInfo.InvariantCulture)))));
    File.WriteAllLines(Path.Combine(output, "entrainment-4t-laminar-surface.csv"), candidateRows);
    Console.WriteLine($"ENTRAINMENT4T laminar-surface fuel={laminarSurface.Chemistry.FuelConsumedKg:R}kg CA50={laminarSurface.Chemistry.Ca50Deg:R}deg dE={laminarSurface.EnergyResidualJ:R}J");
    var conventionalEvo = ReactiveSimulator.Simulate(config with
    {
        ExhaustValve = config.ExhaustValve with { OpensDeg = 500 },
        Thermochemistry = options with { Entrainment = options.Entrainment! with
            { BurningFormulation = EntrainmentBurningFormulation.LaminarSurfacePlusPendingFirstOrder } }
    }, 1500);
    Save("entrainment-4t-conventional-evo.json", new
    {
        Ca10 = double.IsFinite(conventionalEvo.Chemistry!.Ca10Deg) ? conventionalEvo.Chemistry.Ca10Deg : (double?)null,
        Ca50 = double.IsFinite(conventionalEvo.Chemistry.Ca50Deg) ? conventionalEvo.Chemistry.Ca50Deg : (double?)null,
        Ca90 = double.IsFinite(conventionalEvo.Chemistry.Ca90Deg) ? conventionalEvo.Chemistry.Ca90Deg : (double?)null,
        conventionalEvo.Chemistry.FuelConsumedKg, conventionalEvo.Chemistry.ModelLimitations,
        conventionalEvo.NetWorkJ, conventionalEvo.PeakPressurePa, conventionalEvo.EnergyResidualJ,
        conventionalEvo.Chemistry.MaximumSpeciesResidualKg, conventionalEvo.Chemistry.MaximumElementResidualKg,
        conventionalEvo.PeriodicError, conventionalEvo.Cycles, conventionalEvo.AcceptedSteps, conventionalEvo.RejectedSteps,
        conventionalEvo.EntrainmentReunion
    });
    Save("entrainment-4t-conventional-evo.json.config.json", config with
    {
        ExhaustValve = config.ExhaustValve with { OpensDeg = 500 },
        Thermochemistry = options with { Entrainment = options.Entrainment! with
            { BurningFormulation = EntrainmentBurningFormulation.LaminarSurfacePlusPendingFirstOrder } }
    });
    var evoRows = new List<string> { "angle_deg,Me_kg,Mb_kg,pending_kg,fuel_consumed_kg,laminar_speed_m_s,uT_m_s,integral_scale_m,tau_s,entrainment_rate_kg_s,burn_rate_kg_s,chemical_heat_release_W" };
    evoRows.AddRange(conventionalEvo.EntrainmentTrace!.Select(x => string.Join(",", new[] { x.AngleDeg,
        x.EntrainedMassKg, x.BurnedMassKg, x.PendingMassKg, x.FuelConsumedKg, x.LaminarSpeedMPerS,
        x.TurbulenceIntensityMPerS, x.IntegralScaleM, x.BurnUpTimeS, x.EntrainmentRateKgPerS,
        x.BurnRateKgPerS, x.ChemicalHeatReleaseW }.Select(v => v.ToString("R", System.Globalization.CultureInfo.InvariantCulture)))));
    File.WriteAllLines(Path.Combine(output, "entrainment-4t-conventional-evo.csv"), evoRows);
    Console.WriteLine($"ENTRAINMENT4T EVO500 fuel={conventionalEvo.Chemistry.FuelConsumedKg:R}kg CA50={conventionalEvo.Chemistry.Ca50Deg:R}deg CA90={conventionalEvo.Chemistry.Ca90Deg:R}deg dE={conventionalEvo.EnergyResidualJ:R}J");
    var turbulenceCorrelatedOptions = options with { Entrainment = options.Entrainment! with
    {
        BurningFormulation = EntrainmentBurningFormulation.LaminarSurfacePlusPendingFirstOrder,
        LaminarCorrelation = LaminarFlameSpeedCorrelation.Metghalchi1977ThesisIsooctaneStoichiometric,
        TurbulenceCorrelation = TurbulenceSpeedCorrelation.MetghalchiKeck1982InletFlow,
        IntegralLengthModel = IntegralLengthCorrelation.MetghalchiKeck1982ValveLiftDensity
    } };
    try
    {
        var correlationBased = ReactiveSimulator.Simulate(config with
        {
            ExhaustValve = config.ExhaustValve with { OpensDeg = 500 },
            Thermochemistry = options with { Entrainment = turbulenceCorrelatedOptions.Entrainment }
        }, 1500);
        Save("entrainment-4t-correlated-closure.json", new
        {
            Status = "Periodic",
            Ca10 = double.IsFinite(correlationBased.Chemistry!.Ca10Deg) ? correlationBased.Chemistry.Ca10Deg : (double?)null,
            Ca50 = double.IsFinite(correlationBased.Chemistry.Ca50Deg) ? correlationBased.Chemistry.Ca50Deg : (double?)null,
            Ca90 = double.IsFinite(correlationBased.Chemistry.Ca90Deg) ? correlationBased.Chemistry.Ca90Deg : (double?)null,
            correlationBased.Chemistry.FuelConsumedKg, correlationBased.NetWorkJ, correlationBased.PeakPressurePa,
            correlationBased.EnergyResidualJ, correlationBased.Chemistry.MaximumSpeciesResidualKg,
            correlationBased.Chemistry.MaximumElementResidualKg, correlationBased.PeriodicError,
            correlationBased.Cycles, correlationBased.AcceptedSteps, correlationBased.RejectedSteps
        });
        Save("entrainment-4t-correlated-closure.json.config.json", config with
        {
            ExhaustValve = config.ExhaustValve with { OpensDeg = 500 },
            Thermochemistry = options with { Entrainment = turbulenceCorrelatedOptions.Entrainment }
        });
        Console.WriteLine($"ENTRAINMENT4T correlation-based fuel={correlationBased.Chemistry.FuelConsumedKg:R}kg CA50={correlationBased.Chemistry.Ca50Deg:R}deg CA90={correlationBased.Chemistry.Ca90Deg:R}deg dE={correlationBased.EnergyResidualJ:R}J");
    }
    catch (ModelDomainException exception)
    {
        Save("entrainment-4t-correlated-closure.json", new { Status = "RejectedOutsideCorrelationDomain", reason = exception.Message });
        Console.WriteLine($"ENTRAINMENT4T correlation-based closure blocked: {exception.Message}");
    }
    var turbulenceSensitivity = new (string Name, EntrainmentCouplingParameters Parameters)[]
    {
        ("C_turb=0.15", options.Entrainment! with { TurbulenceToMeanPistonSpeed = .15 }),
        ("C_turb=0.60", options.Entrainment! with { TurbulenceToMeanPistonSpeed = .60 }),
        ("lambda/B=0.025", options.Entrainment! with { IntegralScaleToBore = .025 })
    };
    var sensitivityRows = new List<string> { "case,C_turb,lambda_over_bore,status,fuel_consumed_kg,CA10_deg,CA50_deg,CA90_deg,work_J,peak_pressure_Pa,energy_residual_J,periodic_error,reason" };
    foreach (var (name, parameters) in turbulenceSensitivity)
    {
        try
        {
            var point = ReactiveSimulator.Simulate(config with
            {
                ExhaustValve = config.ExhaustValve with { OpensDeg = 500 },
                Thermochemistry = options with { Entrainment = parameters with
                    { BurningFormulation = EntrainmentBurningFormulation.LaminarSurfacePlusPendingFirstOrder } }
            }, 1500);
            sensitivityRows.Add(string.Join(",", name, parameters.TurbulenceToMeanPistonSpeed.ToString("R", System.Globalization.CultureInfo.InvariantCulture),
                parameters.IntegralScaleToBore.ToString("R", System.Globalization.CultureInfo.InvariantCulture), "Periodic",
                point.Chemistry!.FuelConsumedKg.ToString("R", System.Globalization.CultureInfo.InvariantCulture),
                PhaseValue(point.Chemistry.Ca10Deg), PhaseValue(point.Chemistry.Ca50Deg), PhaseValue(point.Chemistry.Ca90Deg),
                point.NetWorkJ.ToString("R", System.Globalization.CultureInfo.InvariantCulture),
                point.PeakPressurePa.ToString("R", System.Globalization.CultureInfo.InvariantCulture),
                point.EnergyResidualJ.ToString("R", System.Globalization.CultureInfo.InvariantCulture),
                point.PeriodicError.ToString("R", System.Globalization.CultureInfo.InvariantCulture), ""));
        }
        catch (ModelDomainException exception)
        {
            sensitivityRows.Add(string.Join(",", name, parameters.TurbulenceToMeanPistonSpeed.ToString("R", System.Globalization.CultureInfo.InvariantCulture),
                parameters.IntegralScaleToBore.ToString("R", System.Globalization.CultureInfo.InvariantCulture),
                "RejectedOutsideCorrelationDomain", "NA", "NA", "NA", "NA", "NA", "NA", "NA", "NA",
                $"\"{exception.Message.Replace("\"", "'")}\""));
        }
    }
    File.WriteAllLines(Path.Combine(output, "entrainment-4t-turbulence-sensitivity.csv"), sensitivityRows);
});
Test("2T entrainment participates in periodic host integration and reunites before EVO", () =>
{
    var basis = TwoStrokeConfiguration.RecoveryExample;
    var config = basis with
    {
        Geometry = basis.Geometry with { CompressionRatio = 6 },
        Speeds = new(3000, 3000, 1),
        Combustion = basis.Combustion with { ProductEquilibrium = false },
        TwoZoneEntrainment = new(.3, .05, .03, 24, 2e-5),
        Numerics = basis.Numerics with { MaximumStepDeg = .5, MaximumCycles = 60, PeriodicTolerance = 2e-5 }
    };
    var watch = Stopwatch.StartNew();
    var result = TwoStrokeSimulator.Simulate(config, 3000);
    watch.Stop();
    Assert(result.EntrainmentTrace is { Count: > 2 }, "No accepted two-zone samples were returned");
    var trace = result.EntrainmentTrace!;
    Assert(trace.Any(x => x.BurnedMassKg > 0), "2T entrainment did not burn fresh mass");
    int firstContact = trace.ToList().FindIndex(x => x.TouchesHead || x.TouchesPiston || x.TouchesLiner);
    Assert(firstContact >= 0 && trace.Skip(firstContact + 1).Any(x => x.BurnedMassKg > trace[firstContact].BurnedMassKg),
        "2T combustion did not continue after the first wall contact");
    Near(result.Balance.EnergyJ, 0, 1e-4);
    Near(result.Balance.MassKg, 0, 1e-8);
    Assert(result.Balance.SpeciesKg.ToArray().Max(Math.Abs) < 1e-8, "2T species ledger did not close");
    Assert(new[] { result.Balance.CarbonKg, result.Balance.HydrogenKg, result.Balance.OxygenKg, result.Balance.NitrogenKg }.Max(Math.Abs) < 1e-8,
        "2T elements did not close");
    Assert(result.PeriodicError < config.Numerics.PeriodicTolerance, "2T entrainment did not reach periodicity");
    Assert(result.FuelBurnedKg >= 0 && result.FuelBurnedKg <= trace[^1].FuelConsumedKg + 1e-8,
        "Combustion inventory was not reconciled at EVO");
    Assert(result.EntrainmentReunion is not null && Math.Abs(result.EntrainmentReunion.EnergyResidualJ) < 1e-12,
        "2T zone reunion diagnostics were not recorded conservatively");
    Save("entrainment-2t-reunion.json", result.EntrainmentReunion!);
    Assert(double.IsFinite(result.CombustionPhases?.Ca10DegAtdc ?? double.NaN) &&
        !double.IsFinite(result.CombustionPhases?.Ca50DegAtdc ?? double.NaN),
        "The incomplete 2T burn must retain CA10 and report CA50 unavailable");
    var wiebe2 = TwoStrokeSimulator.Simulate(config with { TwoZoneEntrainment = null }, 3000);
    var mk2 = TwoStrokeSimulator.Simulate(config with { TwoZoneEntrainment = null, TurbulentCombustion = new(.3) }, 3000);
    string Phase(double value) => double.IsFinite(value)
        ? value.ToString("R", System.Globalization.CultureInfo.InvariantCulture) : "NA";
    File.WriteAllLines(Path.Combine(output, "entrainment-2t-comparison.csv"), new[]
    {
        "engine,model,rpm,indicated_work_J,fuel_consumed_kg,ca10_deg,ca50_deg,ca90_deg,cycles",
        $"2T,Wiebe,{wiebe2.Rpm},{Phase(wiebe2.CylinderWorkJ)},{Phase(wiebe2.FuelBurnedKg)},{Phase(wiebe2.CombustionPhases?.Ca10DegAtdc ?? double.NaN)},{Phase(wiebe2.CombustionPhases?.Ca50DegAtdc ?? double.NaN)},{Phase(wiebe2.CombustionPhases?.Ca90DegAtdc ?? double.NaN)},{wiebe2.Cycles}",
        $"2T,MK-turbulent,{mk2.Rpm},{Phase(mk2.CylinderWorkJ)},{Phase(mk2.FuelBurnedKg)},{Phase(mk2.CombustionPhases?.Ca10DegAtdc ?? double.NaN)},{Phase(mk2.CombustionPhases?.Ca50DegAtdc ?? double.NaN)},{Phase(mk2.CombustionPhases?.Ca90DegAtdc ?? double.NaN)},{mk2.Cycles}",
        $"2T,Entrainment-two-zone,{result.Rpm},{Phase(result.CylinderWorkJ)},{Phase(result.FuelBurnedKg)},{Phase(result.CombustionPhases?.Ca10DegAtdc ?? double.NaN)},{Phase(result.CombustionPhases?.Ca50DegAtdc ?? double.NaN)},{Phase(result.CombustionPhases?.Ca90DegAtdc ?? double.NaN)},{result.Cycles}"
    });
    Save("entrainment-2t-3000rpm.json", config);
    Save("entrainment-2t-diagnostics.json", new
    {
        result.Rpm, result.Cycles, result.Steps, result.TotalAcceptedSteps, result.TotalRejectedSteps,
        result.PeriodicError, result.FuelBurnedKg, result.NetFreshExhaustKg,
        ElapsedMilliseconds = watch.Elapsed.TotalMilliseconds,
        result.FreshTrappedKg, result.FreshDeliveredKg, result.TrappingEfficiency,
        result.ScavengingEfficiency, result.ChargingEfficiency, result.CylinderWorkJ, result.WallHeatJ,
        result.Balance,
        Ca10Deg = double.IsFinite(result.CombustionPhases?.Ca10DegAtdc ?? double.NaN) ? result.CombustionPhases!.Ca10DegAtdc : (double?)null,
        Ca50Deg = double.IsFinite(result.CombustionPhases?.Ca50DegAtdc ?? double.NaN) ? result.CombustionPhases!.Ca50DegAtdc : (double?)null,
        Ca90Deg = double.IsFinite(result.CombustionPhases?.Ca90DegAtdc ?? double.NaN) ? result.CombustionPhases!.Ca90DegAtdc : (double?)null
    });
    TwoStrokeFiles.ExportTrace(Path.Combine(output, "entrainment-2t-3000rpm.csv"), result);
    Console.WriteLine($"ENTRAINMENT2T rpm={result.Rpm} cycles={result.Cycles} steps={result.Steps} rejected={result.TotalRejectedSteps} fuel={result.FuelBurnedKg:R}kg CA10={result.CombustionPhases?.Ca10DegAtdc:R}deg CA50={result.CombustionPhases?.Ca50DegAtdc:R}deg dE={result.Balance.EnergyJ:R}J elapsed={watch.Elapsed.TotalMilliseconds:F1}ms");
    try
    {
        var laminarSurface2 = TwoStrokeSimulator.Simulate(config with
        {
            TwoZoneEntrainment = config.TwoZoneEntrainment! with
                { BurningFormulation = EntrainmentBurningFormulation.LaminarSurfacePlusPendingFirstOrder,
                    LaminarCorrelation = LaminarFlameSpeedCorrelation.Metghalchi1977ThesisIsooctaneStoichiometric }
        }, 3000);
        Assert(laminarSurface2.PeriodicError < config.Numerics.PeriodicTolerance, "2T laminar-surface variant lost periodicity");
        Assert(laminarSurface2.FuelBurnedKg > result.FuelBurnedKg,
            "2T laminar-surface contribution did not increase actual fuel consumption");
        Save("entrainment-2t-laminar-surface-comparison.json", new
        {
            Status = "Periodic",
            baselineFuelKg = result.FuelBurnedKg,
            candidateFuelKg = laminarSurface2.FuelBurnedKg,
            Ca10 = double.IsFinite(laminarSurface2.CombustionPhases?.Ca10DegAtdc ?? double.NaN) ? laminarSurface2.CombustionPhases!.Ca10DegAtdc : (double?)null,
            Ca50 = double.IsFinite(laminarSurface2.CombustionPhases?.Ca50DegAtdc ?? double.NaN) ? laminarSurface2.CombustionPhases!.Ca50DegAtdc : (double?)null,
            Ca90 = double.IsFinite(laminarSurface2.CombustionPhases?.Ca90DegAtdc ?? double.NaN) ? laminarSurface2.CombustionPhases!.Ca90DegAtdc : (double?)null,
            laminarSurface2.CylinderWorkJ, laminarSurface2.Balance.EnergyJ, laminarSurface2.PeriodicError,
            laminarSurface2.Cycles, laminarSurface2.TotalAcceptedSteps, laminarSurface2.TotalRejectedSteps
        });
        TwoStrokeFiles.ExportTrace(Path.Combine(output, "entrainment-2t-laminar-surface.csv"), laminarSurface2);
        Console.WriteLine($"ENTRAINMENT2T laminar-surface fuel={laminarSurface2.FuelBurnedKg:R}kg CA50={laminarSurface2.CombustionPhases?.Ca50DegAtdc:R}deg dE={laminarSurface2.Balance.EnergyJ:R}J");
    }
    catch (ModelDomainException exception)
    {
        Save("entrainment-2t-laminar-surface-comparison.json", new
        {
            Status = "RejectedOutsideCorrelationDomain",
            baselineFuelKg = result.FuelBurnedKg,
            reason = exception.Message
        });
        Console.WriteLine($"ENTRAINMENT2T laminar-surface blocked by declared domain: {exception.Message}");
    }
    var lowerSpeedConfig = config with
    {
        Speeds = new(2000, 2000, 1),
        TwoZoneEntrainment = config.TwoZoneEntrainment! with
            { LaminarCorrelation = LaminarFlameSpeedCorrelation.Metghalchi1977ThesisIsooctaneStoichiometric }
    };
    TwoStrokePoint lowerSpeedBase;
    try { lowerSpeedBase = TwoStrokeSimulator.Simulate(lowerSpeedConfig, 2000); }
    catch (ModelDomainException exception)
    {
        Save("entrainment-2t-2000rpm-comparison.json", new
        {
            Status = "BaselineRejectedOutsideCorrelationDomain",
            reason = exception.Message
        });
        Console.WriteLine($"ENTRAINMENT2T 2000rpm baseline blocked by declared domain: {exception.Message}");
        return;
    }
    try
    {
        var lowerSpeedCandidate = TwoStrokeSimulator.Simulate(lowerSpeedConfig with
        {
            TwoZoneEntrainment = lowerSpeedConfig.TwoZoneEntrainment! with
            {
                BurningFormulation = EntrainmentBurningFormulation.LaminarSurfacePlusPendingFirstOrder,
                LaminarCorrelation = LaminarFlameSpeedCorrelation.Metghalchi1977ThesisIsooctaneStoichiometric
            }
        }, 2000);
        Save("entrainment-2t-2000rpm-comparison.json", new
        {
            baseline = new { lowerSpeedBase.FuelBurnedKg,
                Ca10 = double.IsFinite(lowerSpeedBase.CombustionPhases?.Ca10DegAtdc ?? double.NaN) ? lowerSpeedBase.CombustionPhases!.Ca10DegAtdc : (double?)null,
                Ca50 = double.IsFinite(lowerSpeedBase.CombustionPhases?.Ca50DegAtdc ?? double.NaN) ? lowerSpeedBase.CombustionPhases!.Ca50DegAtdc : (double?)null,
                Ca90 = double.IsFinite(lowerSpeedBase.CombustionPhases?.Ca90DegAtdc ?? double.NaN) ? lowerSpeedBase.CombustionPhases!.Ca90DegAtdc : (double?)null,
                lowerSpeedBase.CylinderWorkJ, lowerSpeedBase.Balance.EnergyJ, lowerSpeedBase.PeriodicError },
            candidate = new { lowerSpeedCandidate.FuelBurnedKg,
                Ca10 = double.IsFinite(lowerSpeedCandidate.CombustionPhases?.Ca10DegAtdc ?? double.NaN) ? lowerSpeedCandidate.CombustionPhases!.Ca10DegAtdc : (double?)null,
                Ca50 = double.IsFinite(lowerSpeedCandidate.CombustionPhases?.Ca50DegAtdc ?? double.NaN) ? lowerSpeedCandidate.CombustionPhases!.Ca50DegAtdc : (double?)null,
                Ca90 = double.IsFinite(lowerSpeedCandidate.CombustionPhases?.Ca90DegAtdc ?? double.NaN) ? lowerSpeedCandidate.CombustionPhases!.Ca90DegAtdc : (double?)null,
                lowerSpeedCandidate.CylinderWorkJ, lowerSpeedCandidate.Balance.EnergyJ, lowerSpeedCandidate.PeriodicError,
                lowerSpeedCandidate.Cycles, lowerSpeedCandidate.TotalAcceptedSteps, lowerSpeedCandidate.TotalRejectedSteps }
        });
        TwoStrokeFiles.ExportTrace(Path.Combine(output, "entrainment-2t-2000rpm.csv"), lowerSpeedCandidate);
        Console.WriteLine($"ENTRAINMENT2T 2000rpm baseline={lowerSpeedBase.FuelBurnedKg:R}kg candidate={lowerSpeedCandidate.FuelBurnedKg:R}kg CA50={lowerSpeedCandidate.CombustionPhases?.Ca50DegAtdc:R}deg CA90={lowerSpeedCandidate.CombustionPhases?.Ca90DegAtdc:R}deg");
    }
    catch (ModelDomainException exception)
    {
        Save("entrainment-2t-2000rpm-comparison.json", new
        {
            Status = "RejectedOutsideCorrelationDomain",
            baselineFuelKg = lowerSpeedBase.FuelBurnedKg,
            reason = exception.Message
        });
        Console.WriteLine($"ENTRAINMENT2T 2000rpm candidate blocked by declared domain: {exception.Message}");
    }
});
Test("Temporal and cycle convergence; independent p dV quadrature", () =>
{
    var grid=new List<object>();
    FourStrokePoint? reference=null,medium=null;
    foreach(double step in new[]{1.0,.5,.25,.125})
    {
        var p=ReactiveSimulator.Simulate(one with {Solver=c.Solver with{MaximumStepDeg=step,RelativeTolerance=2e-8}},3000);
        grid.Add(new{step,p.NetWorkJ,p.PeakPressurePa,p.VolumetricEfficiency,p.Cycles});
        if(step==.5)medium=p; if(step==.125)reference=p;
    }
    Near(medium!.NetWorkJ,reference!.NetWorkJ,.05);
    Near(medium.PeakPressurePa/reference.PeakPressurePa,1,.001);
    double work=0;
    for(int i=1;i<reference.Trace.Count;i++) work+=(reference.Trace[i].PressurePa+reference.Trace[i-1].PressurePa)/2*(reference.Trace[i].VolumeM3-reference.Trace[i-1].VolumeM3);
    Near(work,reference.NetWorkJ,.02);
    var periodic=new List<object>();
    foreach(double tolerance in new[]{1e-4,1e-6,1e-8})
    {
        var p=ReactiveSimulator.Simulate(one with{Solver=c.Solver with{PeriodicTolerance=tolerance}},3000);
        Assert(p.PeriodicError<tolerance,"Requested cycle tolerance not met");
        Near(p.NetWorkJ,reference.NetWorkJ,.05);
        periodic.Add(new{tolerance,p.Cycles,p.PeriodicError,p.NetWorkJ});
    }
    Save("convergence.json",new{grid,periodic});
});
Test("Files preserve model and declared evidence; reject incompatible fuel/energy", () =>
{
    string path=Path.Combine(output,"roundtrip.json");
    FourStrokeFiles.Save(path,new(c,FourStrokeConfiguration.Example));
    var loaded=FourStrokeFiles.Load(path);
    Assert(loaded.Current==c&&loaded.Original==FourStrokeConfiguration.Example,"Model lost on disk");
    Reject(()=> (c with{Combustion=c.Combustion with{AirFuelRatio=12}}).Validate());
    Reject(()=> (c with{Combustion=c.Combustion with{LowerHeatingValueJPerKg=43e6}}).Validate());
    Reject(()=> (c with{Thermochemistry=c.Thermochemistry! with{CombustionEvidence=new(EvidenceStatus.Calibrated,"some source","","no range")}}).Validate());
    var p=baseline!; var result=new FourStrokeResult(one,[p],0){Model=ThermochemicalOptions.ModelId};
    FourStrokeFiles.Export(Path.Combine(output,"point.csv"),result);
    FourStrokeFiles.ExportTrace(Path.Combine(output,"point.trace.csv"),result,3000);
    string text=File.ReadAllText(Path.Combine(output,"point.csv"));
    Assert(text.Contains("maximumSpeciesResidualKg")&&text.Contains("chemical_energy="),"Missing energy/species provenance");
});
Test("Unreacted fuel carries chemical enthalpy; cancellation and nonconvergence stay explicit", () =>
{
    var motored=EngineSimulation.Run(one with{Combustion=c.Combustion with{HeatReleaseEfficiency=0}}).Points[0];
    Near(motored.HeatReleasedJ,0,1e-10);Near(motored.EnergyResidualJ,0,1e-7);
    Assert(motored.BrakePowerW<0&&motored.Trace.All(s=>s.Composition.FuelKg>=-1e-13),"Unburned fuel disappeared or generated work");
    using var cancel=new CancellationTokenSource();cancel.Cancel();
    bool cancelled=false;
    try{EngineSimulation.Run(one,cancel.Token);}catch(OperationCanceledException){cancelled=true;}
    Assert(cancelled,"Cancellation ignored");
    var failed = EngineSimulation.Run(one with{Solver=c.Solver with{MaximumCycles=3}});
    Assert(failed.Points.Count == 0 && failed.Failures.Single().Kind == FourStrokeFailureKind.NonConverged,
        "No convergencia queda asociada a la RPM.");
    Reject(()=>FourStrokeSimulator.Run(one));
});
Test("Reproducible reference-v1, frozen-v2 and conditioned-v2 comparisons and sensitivities", () =>
{
    var legacy=EngineSimulation.Run(c with{Thermochemistry=null});
    var frozen=EngineSimulation.Run(c with{Thermochemistry=c.Thermochemistry! with{BurnLaw=BurnLaw.PrescribedWiebe}});
    var reactive=EngineSimulation.Run(c);
    FourStrokeFiles.Export(Path.Combine(output,"reference-v1-matched.csv"),legacy);
    FourStrokeFiles.Export(Path.Combine(output,"frozen-prescribed.csv"),frozen);
    FourStrokeFiles.Export(Path.Combine(output,"reactive.csv"),reactive);
    FourStrokeFiles.ExportTrace(Path.Combine(output,"reactive-3000.trace.csv"),reactive,3000);
    FourStrokeFiles.ExportComparison(Path.Combine(output,"properties.comparison.csv"),legacy,frozen);
    FourStrokeFiles.ExportComparison(Path.Combine(output,"burn-law.comparison.csv"),frozen,reactive);
    var complete=EngineSimulation.Run(one with{Combustion=c.Combustion with{HeatReleaseEfficiency=1}});
    FourStrokeFiles.ExportTrace(Path.Combine(output,"complete-3000.trace.csv"),complete,3000);
    Save("complete-diagnostics.json",complete.Points[0].Chemistry!);
    Near(reactive.Points.Single(p=>p.Rpm==3000).NetWorkJ,baseline!.NetWorkJ,0);
    (string Name,FourStrokeConfiguration Config)[] variants=[
        ("spark5",c with{Combustion=c.Combustion with{SparkAdvanceDeg=5}}),
        ("spark35",c with{Combustion=c.Combustion with{SparkAdvanceDeg=35}}),
        ("compression8",c with{Geometry=c.Geometry with{CompressionRatio=8}}),
        ("compression12",c with{Geometry=c.Geometry with{CompressionRatio=12}}),
        ("lift4mm",c with{IntakeValve=c.IntakeValve with{MaximumLiftM=.004}}),
        ("ivc260",c with{IntakeValve=c.IntakeValve with{ClosesDeg=260}}),
        ("intake80kPa",c with{Intake=c.Intake with{PressurePa=80000}}),
        ("exhaust125kPa",c with{Exhaust=c.Exhaust with{PressurePa=125000}}),
        ("intake300K",c with{Intake=c.Intake with{TemperatureK=300}}),
        ("exhaust900K",c with{Exhaust=c.Exhaust with{TemperatureK=900}})];
    var study=new List<object>();
    var sensitivityConvergence=new List<object>();
    var fineBase=EngineSimulation.Run(c with{Speeds=new(3500,3500,1),Solver=c.Solver with{MaximumStepDeg=.25,RelativeTolerance=2e-8}}).Points[0];
    foreach(var (name,config) in variants)
    {
        var result=EngineSimulation.Run(config with{Speeds=new(1000,6000,2500)});
        foreach(var p in result.Points)
        {
            var a=reactive.Points.Single(q=>q.Rpm==p.Rpm);
            // Downstream exhaust temperature need not affect a cycle without reverse flow.
            if(name!="exhaust900K") Assert(Math.Abs(p.BrakePowerW-a.BrakePowerW)>1,"Modification has no represented effect: "+name);
            Near(p.Chemistry!.MaximumElementResidualKg,0,1e-12); Near(p.EnergyResidualJ,0,1e-7);
            study.Add(new{name,p.Rpm,p.IndicatedPowerW,p.BrakePowerW,p.BrakeTorqueNm,p.PeakTemperatureK,p.VolumetricEfficiency,deltaBrakeW=p.BrakePowerW-a.BrakePowerW,p.Chemistry});
        }
        FourStrokeFiles.Export(Path.Combine(output,name+".csv"),result);
        var fine=EngineSimulation.Run(config with{Speeds=new(3500,3500,1),Solver=c.Solver with{MaximumStepDeg=.25,RelativeTolerance=2e-8}}).Points[0];
        double coarseDelta=result.Points.Single(p=>p.Rpm==3500).NetWorkJ-reactive.Points.Single(p=>p.Rpm==3500).NetWorkJ;
        double fineDelta=fine.NetWorkJ-fineBase.NetWorkJ;
        Near(coarseDelta,fineDelta,.05);
        sensitivityConvergence.Add(new{name,rpm=3500,coarseDeltaJ=coarseDelta,fineDeltaJ=fineDelta,errorJ=coarseDelta-fineDelta});
    }
    Save("sensitivities.json",study);
    Save("sensitivity-convergence.json",sensitivityConvergence);
    EngineSimulation.Run(c); // warm-up
    var times=new List<double>(); var allocations=new List<long>();
    for(int i=0;i<3;i++)
    {
        long before=GC.GetAllocatedBytesForCurrentThread();
        var r=EngineSimulation.Run(c); times.Add(r.ElapsedMilliseconds); allocations.Add(GC.GetAllocatedBytesForCurrentThread()-before);
    }
    Save("benchmark.json",new{runtime=Environment.Version.ToString(),timesMs=times,medianMs=times.Order().ElementAt(1),allocatedBytes=allocations,
        rhsEvaluations=reactive.Points.Sum(p=>p.RhsEvaluations),acceptedSteps=reactive.Points.Sum(p=>p.AcceptedSteps)});
});

Test("Reduced UV vessels conserve energy and elements; expansion recombines products", EquilibriumChecks.ClosedVessels);
Test("Equilibrium cycle balances, frozen transport, independent work and A/B persistence", EquilibriumChecks.Cycle);
Test("Equilibrium angular and periodic convergence", EquilibriumChecks.Convergence);
Test("Matched v1/v2/v3 and combustion, losses and mechanical sensitivities", EquilibriumChecks.Sensitivities);

if (args is ["--thermo-diagnostics", var diagnosticOutput])
{
    ThermodynamicDiagnosticsChecks.Run(diagnosticOutput);
    return 0;
}
Test("Mixture entropy, restricted rich UV and empirical loss decomposition",
    () => ThermodynamicDiagnosticsChecks.Run(Path.Combine(output,"thermo-diagnostics")));
if (args is ["--closure"]) { DuctClosureChecks.Run(); return 0; }
if (args is ["--coupled-only"]) { DuctEngineChecks.Run(); Console.WriteLine("PASS coupled duct study"); return 0; }
Test("Coupled 1D conservation, periodicity, refinement, reproducibility and geometry A/B", DuctEngineChecks.Run);
Test("MUSCL integration, A/B resolution, motored pressure ratio and explicit nonconvergence", DuctClosureChecks.Regression);
if (args is ["--two-zone-thermo-only"])
    tests.RemoveAll(test => !test.Item1.StartsWith("Two-zone ", StringComparison.Ordinal));
if (args is ["--entrainment-only"])
    tests.RemoveAll(test => !test.Item1.StartsWith("4T entrainment ", StringComparison.Ordinal));
if (args is ["--two-stroke-entrainment-only"])
    tests.RemoveAll(test => !test.Item1.StartsWith("2T entrainment ", StringComparison.Ordinal));
int failures=0;
foreach(var(name,action)in tests)
{
    var clock=Stopwatch.StartNew();
    try{action();Console.WriteLine($"PASS {name} ({clock.Elapsed.TotalMilliseconds:F0} ms)");}
    catch(Exception ex){failures++;Console.Error.WriteLine("FAIL "+name+": "+ex);}
}
Console.WriteLine($"{tests.Count-failures}/{tests.Count} reactive test groups passed.");
return failures==0?0:1;
