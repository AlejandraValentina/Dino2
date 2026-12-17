using System.Globalization;
using Dino2.Core.FourStroke;
using Dino2.Core.GasDynamics;
using Dino2.Core.Multicylinder;
using Dino2.Core.Thermochemistry;
using Dino2.Core.Studies;
using Dino2.Core.TwoStroke;
using Dino2.Core.Supercharging;
using Dino2.Storage;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
static void Require(bool valid, string label)
{
    if (!valid) throw new Exception(label);
}

static MultiConfiguration At(int count, bool shared = true)
{
    var c = MultiConfiguration.Example(count);
    return c with { Cylinder = c.Cylinder with { Speeds = new(4000, 4000, 1) }, Manifolds = shared ? c.Manifolds : null };
}

static MultiPoint Check(MultiConfiguration configuration, bool trace = true)
{
    long allocation = GC.GetTotalAllocatedBytes(true);
    var p = MultiSimulator.Run(configuration, trace, CancellationToken.None).Points.Single();
    var balance = p.Balance;
    Console.WriteLine(FormattableString.Invariant($"N={configuration.Phases.Count},shared={configuration.Manifolds is not null},rpm={p.Rpm},status={p.Status},cycles={p.Cycles},periodic={p.PeriodicError:G6},W={p.Metrics?.NetWorkJ:G9},P={p.Metrics?.BrakePowerW:G9},fill={p.Metrics?.VolumetricEfficiency:G7},mass={balance?.MassKg:E3},elements={balance?.MaximumElementKg:E3},U={balance?.TotalEnergyJ:E3},cells={p.CellEvaluations},steps={p.AcceptedSteps},rejected={p.RejectedSteps},ms={p.ElapsedMilliseconds:F0},bytes={GC.GetTotalAllocatedBytes(true) - allocation},detail={p.Detail}"));
    Require(p.Status == MultiStatus.Converged, $"Esperaba periodicidad: {p.Detail}");
    var metrics = p.Metrics!;
    Require(p.PeriodicError < configuration.Cylinder.Solver.PeriodicTolerance, "Periodicidad global");
    Require(Math.Abs(balance!.MassKg) < 2e-12 && balance.MaximumElementKg < 2e-12 &&
        balance.NitrogenResidualKg < 2e-12 && balance.MaximumInterfaceSpeciesResidualKg < 2e-12 &&
        balance.MaximumInterfaceEnergyResidualJ < 2e-6 && Math.Abs(balance.TotalEnergyJ) < 2e-6 &&
        balance.MaximumRunnerMomentumNs < 1e-10, "Balances globales");
    Require(Math.Abs(metrics.BrakePowerW - metrics.BrakeTorqueNm * p.Rpm * Math.PI / 30) < 1e-9 &&
        Math.Abs(metrics.IndicatedPowerW - p.Cylinders.Sum(x => x.IndicatedPowerW)) < 1e-9, "Trabajo, potencia y torque");
    if (trace)
    {
        Require(p.Cycle[0].CrankAngleDeg == 0 && p.Cycle[^1].CrankAngleDeg == 720 &&
            p.Cylinders.All(c => c.Trace.Count == p.Cycle.Count), "Reloj de muestreo común");
        double integral = 0;
        for (int i = 1; i < p.Cycle.Count; i++)
            integral += (p.Cycle[i - 1].IndicatedTorqueNm + p.Cycle[i].IndicatedTorqueNm) * .5 *
                (p.Cycle[i].CrankAngleDeg - p.Cycle[i - 1].CrankAngleDeg) * Math.PI / 180;
        Require(Math.Abs(integral / metrics.NetWorkJ - 1) < .004, "Integral independiente del par indicado");
    }
    return p;
}

static void GeneralizedMechanics()
{
    static void EvenIntervals(GeneralizedArchitecture arch, string label)
    {
        double expected = arch.CyclePeriodDeg / (double)arch.Count;
        Require(arch.FiringIntervalsDeg().All(v => Math.Abs(v - expected) < 1e-9),
            $"{label}: intervalos pares {expected}° (obtenidos [{string.Join(",", arch.FiringIntervalsDeg())}])");
        Console.WriteLine(FormattableString.Invariant($"{label}: n={arch.Count} orden=[{string.Join("-", arch.FiringOrder())}] intervalos=[{string.Join(",", arch.FiringIntervalsDeg().Select(v => v.ToString("0.###")))}]"));
    }
    foreach (int n in new[] { 2, 3, 4, 5, 6, 8, 12, 16 })
        EvenIntervals(GeneralizedTemplates.Inline(n), $"L{n} 4T");
    EvenIntervals(GeneralizedTemplates.Inline(6, 360), "L6 2T");
    foreach (int n in new[] { 2, 4, 6, 8, 10, 12, 16 })
        EvenIntervals(GeneralizedTemplates.Vee(n, n == 6 || n == 12 ? 60 : 90), $"V{n} independiente 4T");
    foreach (int n in new[] { 2, 4, 6, 8, 12 })
        EvenIntervals(GeneralizedTemplates.Boxer(n), $"B{n} 4T");
    EvenIntervals(GeneralizedTemplates.W8(), "W8 independiente");
    EvenIntervals(GeneralizedTemplates.W12(), "W12 independiente");
    EvenIntervals(GeneralizedTemplates.W16(), "W16 independiente");
    EvenIntervals(GeneralizedTemplates.ThreeBankW(4, 120), "W12 tres bancadas");
    Require(GeneralizedTemplates.Inline(4).Cylinders.Select(c => c.CrankPhaseDeg).SequenceEqual(new double[] { 0, 180, 180, 0 }),
        "L4: patrón de muñequillas 0-180-180-0");
    var crossplane = GeneralizedTemplates.Vee(8, 90, PinMode.Shared);
    EvenIntervals(crossplane, "V8 crossplane pines compartidos");
    Require(crossplane.Cylinders.Where((c, i) => i % 2 == 0).Select(c => c.CrankPhaseDeg)
        .SequenceEqual(new double[] { 0, 270, 180, 90 }), "V8 crossplane: fases de pin por pareja");
    var w12 = GeneralizedTemplates.W12();
    Require(w12.Cylinders.Select(c => Math.Round(c.AxisFromVerticalDeg, 9)).Distinct().Count() == 4 &&
        w12.Cylinders.Select(c => Math.Round(c.AxisFromVerticalDeg, 9)).Distinct()
            .SequenceEqual(new[] { -43.5, -28.5, 28.5, 43.5 }),
        "W12: cuatro filas distintas (no es un V12)");
    var w12Split = GeneralizedTemplates.W12(PinMode.SplitPin);
    EvenIntervals(w12Split, "W12 split-pin (rodajas angularmente divididas)");
    int[] ssp248Order = [1, 12, 5, 8, 3, 10, 6, 7, 2, 11, 4, 9];
    Require(w12Split.CrankPins.Count == 6 && w12Split.CrankPins.All(p => p.Journals.Count == 2) &&
        w12Split.Cylinders.GroupBy(c => c.PinGroupId).All(g => g.Count() == 2),
        "W12 split-pin: seis muñequillas explícitas, dos ojos por muñequilla");
    Require(w12Split.FiringOrder().SequenceEqual(ssp248Order), "W12 genérico: secuencia SSP 248 exacta");
    foreach (var pin in w12Split.CrankPins)
    {
        var j0 = pin.Journals[0]; var j1 = pin.Journals[1];
        Require(Math.Abs(Math.Abs(MulticylinderArchitecture.Wrap180(j1.AngularOffsetDeg - j0.AngularOffsetDeg)) - 12) < 1e-10 &&
            Math.Abs(Math.Abs(j1.AxialOffsetM - j0.AxialOffsetM) - .025) < 1e-12,
            $"{pin.Id}: pares de muñequillas a 12° y ojos desplazados axialmente 25 mm");
    }
    bool badJournalRejected = false;
    try
    {
        var firstPin = w12Split.CrankPins[0];
        var badPins = w12Split.CrankPins.ToArray();
        badPins[0] = firstPin with { Journals = [firstPin.Journals[0] with { AngularOffsetDeg = -5 }, firstPin.Journals[1]] };
        (w12Split with { CrankPins = badPins }).Validate();
    }
    catch (ArgumentException) { badJournalRejected = true; }
    Require(badJournalRejected, "W12 split-pin: fase de ojo alterada rechazada por validador");
    bool unsupportedW8SplitRejected = false;
    try { _ = GeneralizedTemplates.W8(PinMode.SplitPin); }
    catch (NotSupportedException) { unsupportedW8SplitRejected = true; }
    Require(unsupportedW8SplitRejected, "W8 split-pin sin mapa verificable permanece rechazado");
    // Independent vector closure: project the crankpin onto each cylinder axis,
    // then close the connecting-rod triangle. This does not call SliderCrank.
    for (double theta = 0; theta <= 720; theta += 30)
        foreach (var (cylinder, index) in w12Split.Cylinders.Select((c, i) => (c, i)))
        {
            double psi = (theta + cylinder.CrankPhaseDeg - cylinder.AxisFromVerticalDeg) * Math.PI / 180;
            double crankRadius = cylinder.StrokeM / 2;
            double projectedPin = crankRadius * Math.Cos(psi);
            double rodProjection = Math.Sqrt(cylinder.RodLengthM * cylinder.RodLengthM -
                crankRadius * crankRadius * Math.Sin(psi) * Math.Sin(psi));
            double independentTravel = crankRadius + cylinder.RodLengthM - projectedPin - rodProjection;
            double modelTravel = w12Split.At(theta, 3000)[index].TravelFromTdcM;
            Require(Math.Abs(modelTravel - independentTravel) < 2e-14,
                $"W12 split-pin vector closure cylinder {cylinder.Id}, theta={theta}");
        }
    double omegaW = 3000 * 2 * Math.PI / 60;
    for (double theta = 0; theta <= 720; theta += 10)
    {
        var states = w12Split.At(theta, 3000);
        double totalFx = 0, totalFy = 0, totalMx = 0, totalMy = 0, totalMz = 0, totalTorque = 0;
        double scaleFx = 0, scaleFy = 0, scaleMx = 0, scaleMy = 0, scaleMz = 0, scaleTorque = 0;
        foreach (var (cylinder, index) in w12Split.Cylinders.Select((c, i) => (c, i)))
        {
            double psi = (theta + cylinder.CrankPhaseDeg - cylinder.AxisFromVerticalDeg) * Math.PI / 180;
            double radius = cylinder.StrokeM / 2, h = 1e-4;
            double TravelAt(double angle) => radius * (1 - Math.Cos(angle)) + cylinder.RodLengthM -
                Math.Sqrt(cylinder.RodLengthM * cylinder.RodLengthM - radius * radius * Math.Sin(angle) * Math.Sin(angle));
            double ds = (TravelAt(psi + h) - TravelAt(psi - h)) / (2 * h);
            double acceleration = omegaW * omegaW *
                (TravelAt(psi + h) - 2 * TravelAt(psi) + TravelAt(psi - h)) / (h * h);
            double force = -cylinder.ReciprocatingMassKg * acceleration;
            double axis = cylinder.AxisFromVerticalDeg * Math.PI / 180;
            double fx = force * Math.Sin(axis), fy = force * Math.Cos(axis);
            Require(Math.Abs(states[index].AxisAccelerationMPerS2 - acceleration) < 2e-5 * Math.Max(1, Math.Abs(acceleration)) &&
                Math.Abs(states[index].InertiaForceAlongAxisN - force) < 2e-5 * Math.Max(1, Math.Abs(force)) &&
                Math.Abs(states[index].InertiaTorqueNm - force * ds) < 2e-5 * Math.Max(1, Math.Abs(force * ds)),
                $"W12 split-pin independent acceleration/force/torque {cylinder.Id} θ={theta}");
            double pinAngle = (theta + cylinder.CrankPhaseDeg) * Math.PI / 180;
            double px = radius * Math.Sin(pinAngle), py = radius * Math.Cos(pinAngle), z = cylinder.AxialStationM;
            double mx = -z * fy, my = z * fx, mz = px * fy - py * fx;
            Require(Math.Abs(states[index].MomentX_Nm - mx) < 2e-5 * Math.Max(1, Math.Abs(mx)) &&
                Math.Abs(states[index].MomentY_Nm - my) < 2e-5 * Math.Max(1, Math.Abs(my)) &&
                Math.Abs(states[index].MomentZ_Nm - mz) < 2e-5 * Math.Max(1, Math.Abs(mz)),
                $"W12 split-pin independent crank-origin moment {cylinder.Id} θ={theta}");
            totalFx += fx; totalFy += fy; totalMx += mx; totalMy += my; totalMz += mz; totalTorque += force * ds;
            scaleFx += Math.Abs(fx); scaleFy += Math.Abs(fy); scaleMx += Math.Abs(mx); scaleMy += Math.Abs(my);
            scaleMz += Math.Abs(mz); scaleTorque += Math.Abs(force * ds);
        }
        Require(Math.Abs(states.Sum(s => s.ForceX_N) - totalFx) < 2e-5 * Math.Max(1, scaleFx) &&
            Math.Abs(states.Sum(s => s.ForceY_N) - totalFy) < 2e-5 * Math.Max(1, scaleFy) &&
            Math.Abs(states.Sum(s => s.MomentX_Nm) - totalMx) < 2e-5 * Math.Max(1, scaleMx) &&
            Math.Abs(states.Sum(s => s.MomentY_Nm) - totalMy) < 2e-5 * Math.Max(1, scaleMy) &&
            Math.Abs(states.Sum(s => s.MomentZ_Nm) - totalMz) < 2e-5 * Math.Max(1, scaleMz) &&
            Math.Abs(states.Sum(s => s.InertiaTorqueNm) - totalTorque) < 2e-5 * Math.Max(1, scaleTorque),
            $"W12 split-pin independent total force/moment/torque θ={theta}");
    }
    var splitBalance = w12Split.Sweep(3000, 720);
    Console.WriteLine(FormattableString.Invariant($"W12 split-pin rigid-body sweep 3000 rpm: F1={splitBalance.PrimaryMaxN:G9} N; F2={splitBalance.SecondaryMaxN:G9} N; F4={splitBalance.FourthMaxN:G9} N; Ftotal={splitBalance.TotalMaxN:G9} N; Mrock={splitBalance.RockingMomentMaxNm:G9} N·m; Tinertia=[{splitBalance.InertiaTorqueMinNm:G9},{splitBalance.InertiaTorqueMaxNm:G9}] N·m"));
    var v4Shared2T = GeneralizedTemplates.Vee(4, 90, PinMode.Shared, 360);
    EvenIntervals(v4Shared2T, "V4 2T pin compartido (secuencia por defecto, par)");
    // The 1.3 V4 study case A uses pin phases [0, 90]: big-bang simultaneity.
    var v4BigBang = GeneralizedTemplates.Vee(4, 90, PinMode.Shared, 360, pinPhasesDeg: [0, 90]);
    Require(v4BigBang.FiringEventsDeg().Order().SequenceEqual(new double[] { 45, 225, 315, 315 }),
        "V4 2T big-bang [0,90]: encendidos simultáneos conservados");
    // V4 normalization preserved against the legacy model (corrected 1.3 values).
    var geometry = new CylinderGeometry(.054, .0545, .110, 14);
    var legacyA = MulticylinderArchitecture.Vee(2, 90, [0, 90], true, 1);
    var legacyBalanceA = legacyA.Sweep(geometry, 12000);
    var generalizedA = GeneralizedTemplates.Vee(4, 90, PinMode.Shared, 360, .054, .0545, .110, 1, pinPhasesDeg: [0, 90]);
    var generalizedBalanceA = generalizedA.Sweep(12000);
    Require(Math.Abs(generalizedBalanceA.PrimaryMaxN / legacyBalanceA.PrimaryMaxN - 1) < 1e-9 &&
        Math.Abs(generalizedBalanceA.PrimaryRelativeToSingleCylinder - Math.Sqrt(2)) < 1e-6,
        "V4 compartido generalizado ≡ legacy (√2×)");
    var legacyB = MulticylinderArchitecture.Vee(2, 90, [225, 45, 135, 135], false, 1);
    var generalizedB = GeneralizedTemplates.Vee(4, 90, PinMode.Independent, 360, .054, .0545, .110, 1,
        firingOrder: [3, 2, 4, 1]);
    _ = legacyB;
    var generalizedBalanceB = generalizedB.Sweep(12000);
    Console.WriteLine(FormattableString.Invariant($"V4-B generalizado independiente: primaria×={generalizedBalanceB.PrimaryRelativeToSingleCylinder:F6} (legacy B ≈2)"));
    // True boxer vs V180.
    var boxer = GeneralizedTemplates.Boxer(4);
    var boxerBalance = boxer.Sweep(6000);
    Require(boxerBalance.PrimaryRelativeToSingleCylinder < 1e-9 && boxerBalance.SecondaryRelativeToSingleCylinder < 1e-9,
        $"B4 verdadero: primaria/secundaria canceladas ({boxerBalance.PrimaryRelativeToSingleCylinder:E2}/{boxerBalance.SecondaryRelativeToSingleCylinder:E2})");
    var flatV = GeneralizedTemplates.Vee(2, 180, PinMode.Shared, 720, .054, .0545, .110, 1);
    var flatBalance = flatV.Sweep(6000);
    Require(flatBalance.PrimaryRelativeToSingleCylinder is > 1.9 and < 2.1, "V180 compartida: primaria ≈2× (distinta del bóxer)");
    // Per-cylinder geometry vs independent finite differences of the travel law.
    var custom = GeneralizedTemplates.Inline(2).WithCylinder(1, c => c with
    {
        BoreM = .09, StrokeM = .10, RodLengthM = .16, ReciprocatingMassKg = .5
    });
    double Travel(double psi)
    {
        const double r = .05, rod = .16;
        return r * (1 - Math.Cos(psi)) + rod - Math.Sqrt(rod * rod - r * r * Math.Sin(psi) * Math.Sin(psi));
    }
    foreach (double theta in new[] { 37.0, 123.0, 250.0 })
    {
        var state = custom.At(theta, 3000)[1];
        double psi = state.CrankAngleRelativeToOwnTdcDeg * Math.PI / 180;
        double omega = 3000 * 2 * Math.PI / 60;
        const double h = 1e-6;
        double velocityFd = omega * (Travel(psi + h) - Travel(psi - h)) / (2 * h);
        const double h2 = 1e-4;
        double accelFd = omega * omega * (Travel(psi + h2) - 2 * Travel(psi) + Travel(psi - h2)) / (h2 * h2);
        Require(Math.Abs(state.TravelFromTdcM - Travel(psi)) < 1e-12, "recorrido por cilindro");
        Require(Math.Abs(state.AxisVelocityMPerS - velocityFd) < 1e-7 * Math.Max(1, Math.Abs(velocityFd)), "velocidad (dif. finitas)");
        Require(Math.Abs(state.AxisAccelerationMPerS2 - accelFd) < 1e-3 * Math.Max(1, Math.Abs(accelFd)), "aceleración (dif. finitas)");
        Require(Math.Abs(state.InertiaForceAlongAxisN + .5 * state.AxisAccelerationMPerS2) < 1e-9, "fuerza de inercia = −m·a");
    }
    Console.WriteLine("PASS mecánica generalizada: catálogo L/V/B/W, crossplane, W12 4 filas, simultáneos, bóxer≠V180, geometrías por cilindro.");
}

static FourStrokeConfiguration TemplateCylinder(int rpm = 4000, int cells = 8) =>
    MultiConfiguration.Example(2).Cylinder with
    {
        Speeds = new(rpm, rpm, 1),
        Ducts = MultiConfiguration.Example(2).Cylinder.Ducts! with
        {
            Intake = MultiConfiguration.Example(2).Cylinder.Ducts!.Intake with { Cells = cells },
            Exhaust = MultiConfiguration.Example(2).Cylinder.Ducts!.Exhaust with { Cells = cells }
        }
    };

static GeneralizedMultiPoint RunGeneralized(GeneralizedFourStrokeConfiguration config, string label)
{
    var clock = System.Diagnostics.Stopwatch.StartNew();
    var result = MultiSimulator.Run(config);
    clock.Stop();
    var point = result.Points.Single();
    Console.WriteLine(FormattableString.Invariant($"{label}: n={config.Count} intakeGroups={config.IntakeGroups.Count} exhaustGroups={config.ExhaustGroups.Count} status={point.Status} cycles={point.Cycles} W={point.Metrics?.NetWorkJ:G9} P={point.Metrics?.BrakePowerW:G9} torque={point.Metrics?.BrakeTorqueNm:G9} bmep={point.Metrics?.BmepPa:G9} volEff={point.Metrics?.VolumetricEfficiency:G7} periodic={point.PeriodicError:G6} mass={point.Balance?.MassKg:E3} energy={point.Balance?.TotalEnergyJ:E3} iface={point.Balance?.MaximumInterfaceSpeciesResidualKg:E3}/{point.Balance?.MaximumInterfaceEnergyResidualJ:E3} steps={point.AcceptedSteps}/{point.RejectedSteps} cells={point.CellEvaluations} ms={clock.Elapsed.TotalMilliseconds:F0} detail={point.Detail}"));
    Require(point.Status == MultiStatus.Converged, $"{label}: periodicidad ({point.Detail})");
    Require(point.PeriodicError < config.TemplateCylinder.Solver.PeriodicTolerance, $"{label}: tolerancia periódica");
    var balance = point.Balance!;
    Require(Math.Abs(balance.MassKg) < 2e-12 && balance.MaximumElementKg < 2e-12 &&
        balance.MaximumInterfaceSpeciesResidualKg < 2e-12 &&
        balance.MaximumInterfaceEnergyResidualJ < 2e-6 && Math.Abs(balance.TotalEnergyJ) < 2e-6 &&
        balance.MaximumRunnerMomentumNs < 1e-10, $"{label}: balances de conservación");
    Require(point.Cylinders.Count == config.Count, $"{label}: contribuciones por cilindro");
    return point;
}

static GeneralizedFourStrokeConfiguration GasTemplate(GeneralizedArchitecture architecture,
    GasGrouping intake, GasGrouping exhaust, int cells = 8, int rpm = 4000)
{
    var sides = MultiConfiguration.Example().Manifolds!;
    ManifoldSide Scale(ManifoldSide side) => side with
    {
        Trunk = side.Trunk with { Cells = cells }
    };
    return GeneralizedFourStrokeConfiguration.Template(architecture, TemplateCylinder(rpm, cells),
        intake, exhaust, Scale(sides.Intake), Scale(sides.Exhaust));
}

static void GeneralizedGas(string requested)
{
    bool Run(string name) => requested == "all" || requested == name;

    if (Run("L4"))
    {
        var arch = GeneralizedTemplates.Inline(4);
        var point = RunGeneralized(GasTemplate(arch, GasGrouping.Common, GasGrouping.Common), "L4 común");
        Require(point.Cycle.Count > 0 && point.Cycle[0].IntakeByGroup.ContainsKey("intake-all"), "L4: muestra de colector");
    }
    if (Run("L6"))
        RunGeneralized(GasTemplate(GeneralizedTemplates.Inline(6), GasGrouping.Common, GasGrouping.Common), "L6 común");
    if (Run("V8"))
        RunGeneralized(GasTemplate(GeneralizedTemplates.Vee(8, 90), GasGrouping.ByBank, GasGrouping.ByBank), "V8 colectores por bancada");
    if (Run("B4"))
        RunGeneralized(GasTemplate(GeneralizedTemplates.Boxer(4), GasGrouping.Common, GasGrouping.ByBank), "B4 mixto");
    if (Run("diffgeom"))
    {
        var arch = GeneralizedTemplates.Inline(4);
        var config = GasTemplate(arch, GasGrouping.Common, GasGrouping.Common);
        // Cylinder 3: larger bore in mechanics AND gas geometry (contract kept in sync).
        arch = arch.WithCylinder(2, c => c with { BoreM = .088 });
        config = config with { Architecture = arch };
        var bigger = config.Cylinders[2] with
        {
            Geometry = config.Cylinders[2].Geometry with { BoreM = .088 },
            IntakeValve = config.Cylinders[2].IntakeValve with { DiameterM = .0352 },
            ExhaustValve = config.Cylinders[2].ExhaustValve with { DiameterM = .0308 },
            Ducts = config.Cylinders[2].Ducts! with
            {
                Intake = config.Cylinders[2].Ducts!.Intake with { ReservoirDiameterM = .044, ValveDiameterM = .0396 },
                Exhaust = config.Cylinders[2].Ducts!.Exhaust with { ReservoirDiameterM = .0418, ValveDiameterM = .0374 }
            }
        };
        config = config.WithCylinderConfig(2, bigger);
        var point = RunGeneralized(config, "L4 geometría distinta (cil.3 Ø+10%)");
        Require(point.Cylinders[2].NetWorkJ > point.Cylinders[0].NetWorkJ * 1.03,
            $"cilindro mayor debe trabajar más (c3/c1 = {point.Cylinders[2].NetWorkJ / point.Cylinders[0].NetWorkJ:F4})");
    }
    if (Run("simultaneous"))
    {
        double[] slots = [0, 0, 360, 360];
        var arch = GeneralizedTemplates.Inline(4);
        for (int i = 0; i < 4; i++)
        {
            int index = i;
            arch = arch.WithCylinder(index, c => c with
            {
                CyclePhaseDeg = slots[index],
                CrankPhaseDeg = MulticylinderArchitecture.Wrap360(-slots[index])
            });
        }
        RunGeneralized(GasTemplate(arch, GasGrouping.Common, GasGrouping.Common), "L4 encendido simultáneo 2+2");
    }
    if (Run("order"))
    {
        var config = GasTemplate(GeneralizedTemplates.Inline(6), GasGrouping.Common, GasGrouping.Common);
        var forward = RunGeneralized(config, "L6 orden directo");
        var reversed = config with
        {
            Architecture = config.Architecture with { Cylinders = config.Architecture.Cylinders.Reverse().ToArray() },
            Cylinders = config.Cylinders.Reverse().ToArray(),
            Assignments = config.Assignments.Reverse().ToArray()
        };
        var backward = RunGeneralized(reversed, "L6 orden invertido");
        Require(Math.Abs(backward.Metrics!.NetWorkJ / forward.Metrics!.NetWorkJ - 1) < 1e-6,
            "invariancia al orden de cilindros (trabajo total)");
    }
    if (Run("graph"))
    {
        var arch = GeneralizedTemplates.Inline(4);
        var template = GasTemplate(arch, GasGrouping.Individual, GasGrouping.Individual);
        var sides = MultiConfiguration.Example().Manifolds!;
        var components = new[]
        {
            new GasNetworkComponent("air-plenum", GasNetworkComponentKind.MixedManifold,
                GasNetworkSide.Intake, sides.Intake),
            new GasNetworkComponent("exhaust-a", GasNetworkComponentKind.MixedManifold,
                GasNetworkSide.Exhaust, sides.Exhaust),
            new GasNetworkComponent("exhaust-b", GasNetworkComponentKind.MixedManifold,
                GasNetworkSide.Exhaust, sides.Exhaust with { VolumeM3 = .0018 })
        };
        var connections = arch.Cylinders.SelectMany((c, i) =>
        {
            var edges = new List<GasNetworkConnection>();
            if (i < 3) edges.Add(new($"edge-{c.Id}-in", c.Id, GasNetworkSide.Intake, "air-plenum"));
            edges.Add(new($"edge-{c.Id}-out", c.Id, GasNetworkSide.Exhaust,
                i is 0 or 2 ? "exhaust-a" : "exhaust-b"));
            return edges;
        }).ToArray();
        var graph = new GeneralizedGasNetwork(components, connections);
        var forward = graph.Compile(arch, template.Cylinders);
        var reversedGraph = graph with
        {
            Components = components.Reverse().ToArray(),
            Connections = connections.Reverse().ToArray()
        };
        var reversed = reversedGraph.Compile(arch, template.Cylinders);
        Require(forward.IntakeGroups.SequenceEqual(reversed.IntakeGroups) &&
            forward.ExhaustGroups.SequenceEqual(reversed.ExhaustGroups) &&
            forward.Assignments.SequenceEqual(reversed.Assignments) && forward.Assignments[3].IntakeGroupId is null,
            "compilación determinista al permutar componentes y conexiones");
        var jsonOptions = new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web);
        var restoredGraph = System.Text.Json.JsonSerializer.Deserialize<GeneralizedGasNetwork>(
            System.Text.Json.JsonSerializer.Serialize(graph, jsonOptions), jsonOptions)!;
        var restored = restoredGraph.Compile(arch, template.Cylinders);
        Require(restored.GasNetwork == restoredGraph && restored.Assignments.SequenceEqual(forward.Assignments),
            "persistencia de IDs y conexiones del grafo");
        string projectPath = Path.Combine(Path.GetTempPath(), $"dino2-network-{Guid.NewGuid():N}.json");
        try
        {
            GeneralizedFourStrokeFiles.Save(projectPath, new(forward));
            var reopenedProject = GeneralizedFourStrokeFiles.Load(projectPath);
            var reopenedConfig = reopenedProject.Current;
            Require(reopenedConfig.Architecture.Layout == forward.Architecture.Layout &&
                reopenedConfig.Architecture.BankAngleDeg == forward.Architecture.BankAngleDeg &&
                reopenedConfig.Architecture.Cylinders.SequenceEqual(forward.Architecture.Cylinders) &&
                reopenedProject.Current.GasNetwork?.Connections.SequenceEqual(connections) == true &&
                reopenedConfig.Assignments.SequenceEqual(forward.Assignments) &&
                System.Text.Json.JsonSerializer.Serialize(reopenedConfig, jsonOptions) ==
                    System.Text.Json.JsonSerializer.Serialize(forward, jsonOptions),
                "guardado/reapertura íntegra de arquitectura mecánica y red gaseosa");
        }
        finally
        {
            if (File.Exists(projectPath)) File.Delete(projectPath);
        }
        var point = RunGeneralized(forward, "L4 red explícita asimétrica");
        var permutedPoint = RunGeneralized(reversed, "L4 red explícita permutada");
        Require(Math.Abs(permutedPoint.Metrics!.NetWorkJ / point.Metrics!.NetWorkJ - 1) < 1e-12 &&
            Math.Abs(permutedPoint.PeriodicError - point.PeriodicError) < 1e-12,
            "invariancia física al reordenar nodos y conexiones");
        Require(point.Cycle[0].IntakeByGroup.ContainsKey("air-plenum") &&
            point.Cycle[0].ExhaustByGroup.ContainsKey("exhaust-a") &&
            point.Cycle[0].ExhaustByGroup.ContainsKey("exhaust-b") &&
            point.Balance!.MaximumInterfaceEnergyResidualJ < 2e-6 &&
            point.Balance.MaximumInterfaceSpeciesResidualKg < 2e-12,
            "red explícita: grupos conectados y balances de interfaz conservativos");
        Require(point.Cylinders.Any(c => c.Trace.Any(s => s.IntakeFlowKgPerS < 0)),
            "red explícita: flujo inverso por un puerto conservativo");
        var duplicatePort = graph with
        {
            Connections = connections.Append(connections[0] with { Id = "duplicate-air-edge" }).ToArray()
        };
        bool rejected = false;
        try { _ = duplicatePort.Compile(arch, template.Cylinders); }
        catch (ArgumentException) { rejected = true; }
        Require(rejected, "rechazo de doble contabilización de un puerto de cilindro");
        bool unsupported = false;
        try
        {
            var future = graph with
            {
                Components = components.Select(c => c.Id == "air-plenum"
                    ? c with { Kind = GasNetworkComponentKind.Compressor }
                    : c).ToArray()
            };
            _ = future.Compile(arch, template.Cylinders);
        }
        catch (NotSupportedException) { unsupported = true; }
        Require(unsupported, "componentes futuros no se simulan con física de colector");
    }
    if (Run("V12"))
        RunGeneralized(GasTemplate(GeneralizedTemplates.Vee(12, 60), GasGrouping.ByBank, GasGrouping.ByBank ), "V12 por bancada ");
    if (Run("W12"))
        RunGeneralized(GasTemplate(GeneralizedTemplates.W12(), GasGrouping.ByBank, GasGrouping.ByBank ), "W12 4 filas por macro-bancada ");
    if (Run("V16"))
        RunGeneralized(GasTemplate(GeneralizedTemplates.Vee(16, 90), GasGrouping.ByBank, GasGrouping.ByBank ), "V16 por bancada ");
    if (Run("W16"))
        RunGeneralized(GasTemplate(GeneralizedTemplates.W16(), GasGrouping.ByBank, GasGrouping.ByBank ), "W16 ");
    Console.WriteLine("PASS red gaseosa generalizada 4T (casos solicitados).");
}

static void PhysicalNetworkChecks(string? destination)
{
    var historical = GasTemplate(GeneralizedTemplates.Inline(4), GasGrouping.Common, GasGrouping.Common);
    var graph = PhysicalGasNetwork.FromGroups(historical);
    var original = RunGeneralized(historical, "L4 histórico 4-1");
    var explicitPoint = RunGeneralized(graph.Attach(historical), "L4 red física equivalente");
    Require(Math.Abs(original.Metrics!.NetWorkJ - explicitPoint.Metrics!.NetWorkJ) < 1e-7 &&
        original.AcceptedSteps == explicitPoint.AcceptedSteps, "La expansión del grupo conserva la solución histórica.");

    var inlet = graph.Nodes.Single(n => n is { Kind: GasNodeKind.Duct, Side: GasNetworkSide.Intake });
    var duct = inlet.Duct! with { ValveDiameterM = inlet.Duct.ReservoirDiameterM, Cells = 16 };
    var uniform = graph with { Nodes = graph.Nodes.Select(n => n == inlet ? n with { Duct = duct } : n).ToArray() };
    var mouth = uniform.Links.Single(l => l.To.NodeId == inlet.Id);
    var half = duct with { LengthM = duct.LengthM / 2, Cells = duct.Cells / 2 };
    const string firstHalf = "inlet-first-half";
    var divided = uniform with
    {
        Nodes = [.. uniform.Nodes.Select(n => n.Id == inlet.Id ? n with { Duct = half } : n),
            new(firstHalf, GasNetworkSide.Intake, GasNodeKind.Duct, Duct: half)],
        Links = [.. uniform.Links.Select(l => l == mouth ? l with { To = new(firstHalf, GasNodePort.Start) } : l),
            new("inlet-serial", new(firstHalf, GasNodePort.End), new(inlet.Id, GasNodePort.Start))]
    };
    var unsplit = RunGeneralized(uniform.Attach(historical), "L4 conducto uniforme 16 celdas");
    var split = RunGeneralized(divided.Attach(historical), "L4 dos tramos de 8 celdas");
    Require(Math.Abs(split.Metrics!.NetWorkJ - unsplit.Metrics!.NetWorkJ) < .01,
        "El corte del conducto uniforme no debe alterar el trabajo con discretización equivalente.");

    var collector = divided.Nodes.Single(n => n.Kind == GasNodeKind.Collector);
    var secondary = new DuctGeometry(.24, .044, .052, 8);
    var branched = divided with
    {
        Nodes = [.. divided.Nodes,
            new("junction-a", GasNetworkSide.Exhaust, GasNodeKind.Junction, .00032),
            new("junction-b", GasNetworkSide.Exhaust, GasNodeKind.Junction, .00039),
            new("secondary-a", GasNetworkSide.Exhaust, GasNodeKind.Duct, Duct: secondary),
            new("secondary-b", GasNetworkSide.Exhaust, GasNodeKind.Duct, Duct: secondary with { LengthM = .29 })],
        Links = [.. divided.Links,
            new("secondary-a-start", new(collector.Id, GasNodePort.Mixed), new("secondary-a", GasNodePort.Start)),
            new("secondary-a-end", new("secondary-a", GasNodePort.End), new("junction-a", GasNodePort.Mixed)),
            new("secondary-b-start", new(collector.Id, GasNodePort.Mixed), new("secondary-b", GasNodePort.Start)),
            new("secondary-b-end", new("secondary-b", GasNodePort.End), new("junction-b", GasNodePort.Mixed))],
        Runners = divided.Runners.Select((r, i) => r.Side == GasNetworkSide.Exhaust ?
            r with { VolumeId = i % 2 == 0 ? "junction-a" : "junction-b" } : r).ToArray()
    };
    var candidate = branched.Attach(historical);
    var point = RunGeneralized(candidate, "L4 admisión con plenum y escape 4-2-1 asimétrico");
    var reverse = branched with { Nodes = branched.Nodes.Reverse().ToArray(), Links = branched.Links.Reverse().ToArray(),
        Runners = branched.Runners.Reverse().ToArray() };
    var permuted = RunGeneralized(reverse.Attach(historical), "L4 4-2-1 permutado");
    Require(point.Metrics == permuted.Metrics && point.Balance == permuted.Balance, "Orden de declaración invariante.");
    var flows = point.Cycle.Select(p => p.NetworkNodes!["secondary-a"].MassFlowKgPerS!.Value);
    Console.WriteLine($"Caudal firmado secondary-a: [{flows.Min():G9}, {flows.Max():G9}] kg/s (positivo hacia los cilindros)");
    Require(flows.Min() < 0 && flows.Max() > 0, "Se requiere inversión de caudal en el secundario.");

    try
    {
        (branched with { Links = branched.Links.SkipLast(1).ToArray() }).Attach(historical);
        throw new InvalidOperationException("Se aceptó un conducto desconectado.");
    }
    catch (ArgumentException) { }

    string path = destination ?? Path.Combine(Path.GetTempPath(), $"dino2-physical-{Guid.NewGuid():N}.d4m");
    try
    {
        GeneralizedFourStrokeFiles.Save(path, new(candidate) { LastResult = new(candidate, [point], point.ElapsedMilliseconds) });
        var restored = GeneralizedFourStrokeFiles.Load(path);
        Require(restored.Current.PhysicalNetwork!.Links.SequenceEqual(branched.Links) &&
            restored.LastResult!.Points.Single().Cycle[0].NetworkNodes!.Count == branched.Nodes.Count,
            "Reapertura v3: puertos, enlaces y trazas.");
    }
    finally { if (destination is null) File.Delete(path); }
}

static void PhysicalNetworkMatrix()
{
    var matrix = new (string Name, GeneralizedArchitecture Architecture, GasGrouping Intake, GasGrouping Exhaust)[]
    {
        ("L6 escape 6-1", GeneralizedTemplates.Inline(6), GasGrouping.Common, GasGrouping.Common),
        ("V8 por bancada", GeneralizedTemplates.Vee(8, 90), GasGrouping.ByBank, GasGrouping.ByBank),
        ("V12 por bancada", GeneralizedTemplates.Vee(12, 60), GasGrouping.ByBank, GasGrouping.ByBank),
        ("W12 por fila", GeneralizedTemplates.W12(), GasGrouping.ByRow, GasGrouping.ByRow),
        ("W16 admisión por bancada y escape por fila", GeneralizedTemplates.W16(), GasGrouping.ByBank, GasGrouping.ByRow)
    };
    foreach (var (name, architecture, intake, exhaust) in matrix)
    {
        var config = GasTemplate(architecture, intake, exhaust);
        var graph = PhysicalGasNetwork.FromGroups(config);
        if (architecture.Count == 16)
        {
            var first = graph.Runners.First(r => r.Side == GasNetworkSide.Exhaust);
            string other = graph.Runners.First(r => r.Side == first.Side && r.VolumeId != first.VolumeId).VolumeId;
            graph = graph with { Runners = graph.Runners.Select(r => r == first ? r with { VolumeId = other } : r).ToArray() };
        }
        RunGeneralized(graph.Attach(config), name);
    }

    var paired = GeneralizedTemplates.Inline(4);
    paired = paired with { Cylinders = paired.Cylinders.Select((c, i) => c with
        { CyclePhaseDeg = i < 2 ? 0 : 360, CrankPhaseDeg = 0 }).ToArray() };
    var simultaneous = GasTemplate(paired, GasGrouping.Common, GasGrouping.Common);
    RunGeneralized(PhysicalGasNetwork.FromGroups(simultaneous).Attach(simultaneous), "L4 encendido simultáneo 2+2");

    var resolution = new List<double>();
    foreach (int cells in new[] { 8, 16, 32 })
    {
        var meshConfig = GasTemplate(GeneralizedTemplates.Inline(4), GasGrouping.Common, GasGrouping.Common, cells: cells);
        var graph = PhysicalGasNetwork.FromGroups(meshConfig);
        resolution.Add(RunGeneralized(graph.Attach(meshConfig), $"L4 resolución espacial {cells}").Metrics!.NetWorkJ);
    }
    Console.WriteLine($"ΔW espacial 8→16: {Math.Abs(resolution[0] - resolution[1]):G9} J · 16→32: {Math.Abs(resolution[1] - resolution[2]):G9} J");
    Require(Math.Abs(resolution[2] / resolution[0] - 1) < .002,
        "La sensibilidad de trabajo a esta resolución espacial debe permanecer por debajo de 0.2%.");
    resolution.Clear();
    foreach (double step in new[] { .4, .2, .1 })
    {
        var baseConfig = GasTemplate(GeneralizedTemplates.Inline(4), GasGrouping.Common, GasGrouping.Common);
        var timed = baseConfig with
        {
            Cylinders = baseConfig.Cylinders.Select(c => c with { Solver = c.Solver with { MaximumStepDeg = step } }).ToArray()
        };
        resolution.Add(RunGeneralized(PhysicalGasNetwork.FromGroups(timed).Attach(timed), $"L4 paso máximo {step}°").Metrics!.NetWorkJ);
    }
    Console.WriteLine($"ΔW temporal .4→.2: {Math.Abs(resolution[0] - resolution[1]):G9} J · .2→.1: {Math.Abs(resolution[1] - resolution[2]):G9} J");
    Require(Math.Abs(resolution[2] / resolution[0] - 1) < .002,
        "La sensibilidad de trabajo a esta resolución temporal debe permanecer por debajo de 0.2%.");
}

static TwoStrokeConfiguration Template2T(int rpm = 5000) =>
    MultiTwoStrokeConfiguration.Example(2).Cylinder with { Speeds = new(rpm, rpm, 1) };

static GeneralizedTwoStrokeRun Run2T(GeneralizedTwoStrokeConfiguration config, string label)
{
    var clock = System.Diagnostics.Stopwatch.StartNew();
    var sweep = TwoStrokeSimulator.Sweep(config);
    clock.Stop();
    var run = sweep.Runs.Single();
    var point = run.Point;
    Console.WriteLine(FormattableString.Invariant($"{label}: n={config.Count} intakeGroups={config.IntakeGroups.Count} exhaustGroups={config.ExhaustGroups.Count} sharedCase={config.SharedCrankcase} status={run.Status} cycles={point?.Cylinders.FirstOrDefault()?.Point.Cycles} Pshaft={point?.ShaftPowerW:G9} PbakeTorque={point?.ShaftTorqueNm:G9} bsfc={point?.BsfcGPerKwh:G9} mass={point?.Balance.MassKg:E3} U={point?.Balance.EnergyJ:E3} marker={point?.Balance.FreshMarkerKg:E3} iface={point?.MaximumInterfaceSpeciesKg:E3}/{point?.MaximumInterfaceEnergyJ:E3} convergence={run.Convergence?.Residual:G6} ms={clock.Elapsed.TotalMilliseconds:F0} fail={run.Failure}"));
    Require(run.Status == TwoStrokeRunStatus.Periodic, $"{label}: periodicidad ({run.Failure})");
    var balance = point!.Balance;
    Require(Math.Abs(balance.MassKg) < 5e-12 && Math.Abs(balance.EnergyJ) < 1e-6 &&
        Math.Abs(balance.FreshMarkerKg) < 5e-12 && point.MaximumInterfaceSpeciesKg < 5e-12 &&
        point.MaximumInterfaceEnergyJ < 1e-6, $"{label}: conservación de red");
    Require(point.Cylinders.Count == config.Count, $"{label}: cilindros");
    return run;
}

static void Generalized2T(string requested)
{
    bool Run(string name) => requested == "all" || requested == name;
    var template = Template2T();
    var g = template.Geometry;
    if (Run("V4sim"))
    {
        var arch = GeneralizedTemplates.Vee(4, 90, PinMode.Shared, 360, g.BoreM, g.StrokeM, g.RodLengthM, .25,
            pinPhasesDeg: [0, 90]);
        Require(arch.FiringEventsDeg().Count(v => Math.Abs(v - 315) < 1e-9) == 2, "V4 big-bang: par simultáneo a 315°");
        var config = GeneralizedTwoStrokeConfiguration.Template(arch, template);
        Run2T(config, "V4 2T pines compartidos, encendidos simultáneos, escapes individuales");
    }
    if (Run("V4aux"))
    {
        var port = new PistonPort(.034, .016, .020, .0003, .72);
        var auxTemplate = template with
        {
            AdvancedExhaust = new(.0012, [new AuxiliaryExhaustPort("aux-directo", port with { WidthM = .010 })]),
            Numerics = template.Numerics with { Exterior = ExteriorBoundary.PressureReservoir }
        };
        var arch = GeneralizedTemplates.Vee(4, 90, PinMode.Independent, 360, g.BoreM, g.StrokeM, g.RodLengthM, .25);
        var config = GeneralizedTwoStrokeConfiguration.Template(arch, auxTemplate);
        var run = Run2T(config, "V4 2T con escape auxiliar por cilindro");
        Require(run.Point!.Cylinders.All(c => c.Point.ExhaustBranchMassKg is { Count: >= 2 }),
            "ramas de escape principal+auxiliar presentes por cilindro");
    }
    if (Run("V4groups"))
    {
        var arch = GeneralizedTemplates.Vee(4, 90, PinMode.Independent, 360, g.BoreM, g.StrokeM, g.RodLengthM, .25);
        var exhaust = MultiTwoStrokeConfiguration.Example(2).SharedExhaust!;
        var config = GeneralizedTwoStrokeConfiguration.Template(arch, template,
            exhaustGrouping: GasGrouping.ByBank, exhaustGroup: exhaust);
        var run = Run2T(config, "V4 2T escapes por bancada (2 grupos)");
        Require(run.Point!.Cycle.Any(s => s.ExhaustByGroup.Count == 2), "muestras por grupo de escape");
    }
    if (Run("sharedcase"))
    {
        var arch = GeneralizedTemplates.Inline(2, 360, g.BoreM, g.StrokeM, g.RodLengthM, .25);
        var shared = GeneralizedTwoStrokeConfiguration.Template(arch, template,
            sharedCrankcase: true, sharedCrankcaseMinimumM3: template.CrankcaseMinimumM3);
        double declaredMin = shared.SharedCrankcaseMinimumOverCycleM3;
        // Independent analytic sweep of the shared volume law.
        double analyticMin = double.PositiveInfinity;
        for (int step = 0; step < 1440; step++)
        {
            double theta = step * .25, volume = template.CrankcaseMinimumM3;
            foreach (var mech in arch.Cylinders)
            {
                double psi = ((theta + mech.CrankPhaseDeg - mech.AxisFromVerticalDeg) % 360 + 360) % 360;
                if (psi > 180) psi -= 360;
                double vc = SliderCrankVolume(g, psi);
                volume += g.DisplacementM3 + g.DisplacementM3 / (g.CompressionRatio - 1) - vc;
            }
            analyticMin = Math.Min(analyticMin, volume);
        }
        Require(Math.Abs(declaredMin - analyticMin) < 1e-9,
            $"volumen mínimo del cárter compartido analítico ({analyticMin:G9} vs {declaredMin:G9})");
        Require(declaredMin > 0, "volumen común mínimo positivo");
        var inPhaseArchitecture = arch.WithCylinder(1, c => c with
        {
            CrankPhaseDeg = arch.Cylinders[0].CrankPhaseDeg,
            CyclePhaseDeg = arch.Cylinders[0].CyclePhaseDeg
        });
        inPhaseArchitecture.Validate();
        var inPhase = shared with { Architecture = inPhaseArchitecture };
        double[] volumeSamples = Enumerable.Range(0, 720).Select(step => shared.SharedCrankcaseVolumeAt(step * .5)).ToArray();
        double[] inPhaseSamples = Enumerable.Range(0, 720).Select(step => inPhase.SharedCrankcaseVolumeAt(step * .5)).ToArray();
        double opposedRange = volumeSamples.Max() - volumeSamples.Min();
        double inPhaseRange = inPhaseSamples.Max() - inPhaseSamples.Min();
        Require(opposedRange < .1 * inPhaseRange && inPhaseRange > 10 * opposedRange,
            $"las fases 180° reducen el bombeo geométrico con biela finita ({opposedRange:E3}/{inPhaseRange:E3} m³)");
        const double finiteDifferenceDeg = .0001;
        double derivative = inPhase.SharedCrankcaseVolumeDerivativeAt(71.3);
        double derivativeOracle = (inPhase.SharedCrankcaseVolumeAt(71.3 + finiteDifferenceDeg) -
            inPhase.SharedCrankcaseVolumeAt(71.3 - finiteDifferenceDeg)) / (2 * finiteDifferenceDeg);
        Require(Math.Abs(derivative - derivativeOracle) < 1e-9 * Math.Max(1e-9, Math.Abs(derivativeOracle)),
            "derivada geométrica del volumen común contra diferencias finitas");

        var opposedRun = TwoStrokeSimulator.Sweep(shared).Runs.Single();
        Console.WriteLine(FormattableString.Invariant($"CRANKCASE shared phase180 status={opposedRun.Status} cycles={opposedRun.Point?.Cylinders.FirstOrDefault()?.Point.Cycles} residual={opposedRun.Convergence?.Residual:G6} power={opposedRun.Point?.ShaftPowerW:G9} mass={opposedRun.Point?.Balance.MassKg:E3} energy={opposedRun.Point?.Balance.EnergyJ:E3} detail={opposedRun.Failure}"));
        if (opposedRun.Status == TwoStrokeRunStatus.Periodic)
            Require(Math.Abs(opposedRun.Point!.Balance.MassKg) < 5e-12 && Math.Abs(opposedRun.Point.Balance.EnergyJ) < 1e-6,
                "el motor compartido a 180° conserva masa y energía si alcanza periodicidad");
        var independentOpposed = TwoStrokeSimulator.Sweep(shared with
            { SharedCrankcase = false, SharedCrankcaseMinimumM3 = 0 }).Runs.Single();
        Console.WriteLine(FormattableString.Invariant($"CRANKCASE independent phase180 status={independentOpposed.Status} residual={independentOpposed.Convergence?.Residual:G6} detail={independentOpposed.Failure}"));
        var acceleratedOpposed = TwoStrokeSimulator.Sweep(shared with { AcceleratePeriodicity = true }).Runs.Single();
        Console.WriteLine(FormattableString.Invariant($"CRANKCASE shared phase180 accelerated status={acceleratedOpposed.Status} residual={acceleratedOpposed.Convergence?.Residual:G6} shooting={acceleratedOpposed.Convergence?.Shooting} detail={acceleratedOpposed.Failure}"));
        var extendedOpposed = shared with
        {
            Cylinders = shared.Cylinders.Select(c => c with
                { Numerics = c.Numerics with { MaximumCycles = 400 } }).ToArray()
        };
        var extendedOpposedRun = TwoStrokeSimulator.Sweep(extendedOpposed).Runs.Single();
        Console.WriteLine(FormattableString.Invariant($"CRANKCASE shared phase180 maxcycles400 status={extendedOpposedRun.Status} residual={extendedOpposedRun.Convergence?.Residual:G6} cycles={extendedOpposedRun.Convergence?.Cycles} detail={extendedOpposedRun.Failure}"));
        var pressureBoundaryOpposed = shared with
        {
            Cylinders = shared.Cylinders.Select(c => c with
                { Numerics = c.Numerics with { Exterior = ExteriorBoundary.PressureReservoir } }).ToArray()
        };
        var pressureBoundaryRun = TwoStrokeSimulator.Sweep(pressureBoundaryOpposed).Runs.Single();
        Console.WriteLine(FormattableString.Invariant($"CRANKCASE shared phase180 pressure-boundary status={pressureBoundaryRun.Status} residual={pressureBoundaryRun.Convergence?.Residual:G6} cycles={pressureBoundaryRun.Convergence?.Cycles} detail={pressureBoundaryRun.Failure}"));

        var fractions = SpeciesThermodynamics.FreshMixture(template.Combustion.AirFuelRatio);
        double[] extendedFractions = [.. fractions, 0, 0];
        const double crankSpeedDegPerSecond = 18000;
        var sealedCase = SharedCrankcaseControlVolume.Initialize(extendedFractions, template.Intake.PressurePa,
            template.Intake.TemperatureK, inPhase.SharedCrankcaseVolumeAt(0), 1);
        var initialSealed = sealedCase.At(inPhase.SharedCrankcaseVolumeAt(0));
        double[] noCaseFlow = new double[SpeciesThermodynamics.ExtendedCount];
        double internalEnergy = initialSealed.InternalEnergyJ, pressureWork = 0, compressionInput = 0, expansionOutput = 0;
        double dUPerDeg(double theta, double energy) => sealedCase.Rate(inPhase.SharedCrankcaseVolumeAt(theta),
            inPhase.SharedCrankcaseVolumeDerivativeAt(theta) * crankSpeedDegPerSecond,
            noCaseFlow, 0, 0, energy).InternalEnergyW / crankSpeedDegPerSecond;
        const double sealedStep = .5;
        for (double theta = 0; theta < 360; theta += sealedStep)
        {
            double u0 = internalEnergy;
            double k1 = dUPerDeg(theta, u0);
            double k2 = dUPerDeg(theta + sealedStep / 2, u0 + sealedStep * k1 / 2);
            double k3 = dUPerDeg(theta + sealedStep / 2, u0 + sealedStep * k2 / 2);
            double k4 = dUPerDeg(theta + sealedStep, u0 + sealedStep * k3);
            double midpointU = u0 + sealedStep * k2 / 2;
            double midpointAngle = theta + sealedStep / 2;
            double midpointPressure = sealedCase.At(inPhase.SharedCrankcaseVolumeAt(midpointAngle), midpointU).PressurePa;
            double volumeChange = inPhase.SharedCrankcaseVolumeAt(theta + sealedStep) -
                inPhase.SharedCrankcaseVolumeAt(theta);
            pressureWork += midpointPressure * volumeChange;
            if (volumeChange < 0) compressionInput -= midpointPressure * volumeChange;
            else expansionOutput += midpointPressure * volumeChange;
            internalEnergy += sealedStep * (k1 + 2 * k2 + 2 * k3 + k4) / 6;
        }
        double sealedEnergyResidual = internalEnergy - initialSealed.InternalEnergyJ + pressureWork;
        Require(compressionInput > 0 && expansionOutput > 0 &&
            Math.Abs(compressionInput - expansionOutput) < 2e-5 * Math.Max(compressionInput, expansionOutput) &&
            Math.Abs(sealedEnergyResidual) < 2e-5 * Math.Max(compressionInput, expansionOutput),
            "cárter sellado: ΔU + integral independiente de p dV conserva energía");
        Console.WriteLine(FormattableString.Invariant($"CRANKCASE sealed two-piston phase180-range={opposedRange:E4} phase0-range={inPhaseRange:E4} m3; Wcomp={compressionInput:G9} Wexp={expansionOutput:G9} Wnet={pressureWork:G9} J; energyResidual={sealedEnergyResidual:E3} J"));
        var sealedMotor = shared with { Architecture = inPhaseArchitecture };
        var sharedPoint = Run2T(sealedMotor, "L2 2T cárter común, pistones en fase").Point!;
        var casePressures = sharedPoint.Cylinders.Select(c => c.Point.Trace.Select(s => s.CrankcasePressurePa).ToArray()).ToArray();
        Require(casePressures.All(p => p.Length == casePressures[0].Length && p.Any(value => value > 1000)) &&
            casePressures.Skip(1).All(p => p.Zip(casePressures[0]).All(pair => Math.Abs(pair.First - pair.Second) < 1e-8)),
            "ambos cilindros consultan el mismo inventario termodinámico compartido");
        var independentMotor = sealedMotor with { SharedCrankcase = false, SharedCrankcaseMinimumM3 = 0 };
        var independentPoint = Run2T(independentMotor, "L2 2T control con cárteres independientes").Point!;
        Require(Math.Abs(sharedPoint.ShaftPowerW - independentPoint.ShaftPowerW) > 1,
            "la presión y trabajo comunes difieren del control de cárteres independientes");
        Console.WriteLine("PASS cárter común activo: estado 0D único, trabajo común y balances periódicos.");
    }
    Console.WriteLine("PASS red gaseosa generalizada 2T (casos solicitados).");
}

static double SliderCrankVolume(CylinderGeometry geometry, double angleDeg)
{
    double psi = angleDeg * Math.PI / 180, r = geometry.StrokeM / 2;
    double travel = r * (1 - Math.Cos(psi)) + geometry.RodLengthM -
        Math.Sqrt(geometry.RodLengthM * geometry.RodLengthM - r * r * Math.Sin(psi) * Math.Sin(psi));
    double clearance = geometry.DisplacementM3 / (geometry.CompressionRatio - 1);
    return clearance + geometry.DisplacementM3 / geometry.StrokeM * travel;
}

static void SharedCrankcaseAcceptance(bool sweep)
{
    var template = Template2T();
    var geometry = template.Geometry;
    var inline = GeneralizedTemplates.Inline(2, 360, geometry.BoreM, geometry.StrokeM, geometry.RodLengthM);
    GeneralizedTwoStrokeConfiguration AtPhase(double phase) => GeneralizedTwoStrokeConfiguration.Template(
        inline.WithCylinder(1, c => c with
        {
            CyclePhaseDeg = phase,
            CrankPhaseDeg = MulticylinderArchitecture.Wrap360(-phase)
        }), template, sharedCrankcase: true, sharedCrankcaseMinimumM3: template.CrankcaseMinimumM3);

    var configurations = sweep ? new[] { 0, 30, 60, 90, 120, 150, 180 } : new[] { 30 };
    GeneralizedTwoStrokeConfiguration? oppositeCase = null;
    GeneralizedTwoStrokePoint? oppositePoint = null;
    foreach (int angle in configurations)
    {
        var config = AtPhase(angle);
        var volumes = Enumerable.Range(0, 1440).Select(i => config.SharedCrankcaseVolumeAt(i / 4.0)).ToArray();
        var run = TwoStrokeSimulator.Sweep(config).Runs.Single();
        var point = run.Point;
        int opposite = 0;
        double? minPressure = null, maxPressure = null, work = null, supplied = null, trapped = null;
        if (point is not null)
        {
            var first = point.Cylinders[0].Point.Trace;
            var second = point.Cylinders[1].Point.Trace;
            opposite = first.Zip(second).Count(p => p.First.TransferKgPerS * p.Second.TransferKgPerS < -1e-10);
            Require(first.Count == second.Count && first.Zip(second).All(p =>
                Math.Abs(p.First.CrankcasePressurePa - p.Second.CrankcasePressurePa) < 1e-8),
                "Los transfers observan la misma presión de cárter en cada muestra.");
            minPressure = first.Min(t => t.CrankcasePressurePa);
            maxPressure = first.Max(t => t.CrankcasePressurePa);
            work = 0;
            supplied = 0;
            trapped = point.Cylinders.Sum(c => c.Point.FreshTrappedKg);
            for (int i = 1; i < first.Count; i++)
            {
                double start = first[i - 1].AngleDeg, end = first[i].AngleDeg;
                work += (first[i - 1].CrankcasePressurePa + first[i].CrankcasePressurePa) / 2 *
                    (config.SharedCrankcaseVolumeAt(end) - config.SharedCrankcaseVolumeAt(start));
                supplied += (first[i - 1].TransferKgPerS + first[i].TransferKgPerS +
                    second[i - 1].TransferKgPerS + second[i].TransferKgPerS) / 2 * (end - start) / (run.Rpm * 6);
            }
            Require(Math.Abs(point.Balance.MassKg) < 5e-12 && Math.Abs(point.Balance.FreshMarkerKg) < 5e-12 &&
                Math.Abs(point.Balance.EnergyJ) < 1e-6 && point.MaximumInterfaceSpeciesKg < 5e-12,
                "Balances con transferencias independientes sobre el inventario común.");
            if (opposite > 0 && oppositeCase is null)
            {
                oppositeCase = config;
                oppositePoint = point;
            }
        }
        Console.WriteLine(FormattableString.Invariant($"CASE phase={angle} status={run.Status} cycles={run.Convergence?.Cycles} periodic={run.Convergence?.Residual:G9} minCm3={volumes.Min() * 1e6:G9} maxCm3={volumes.Max() * 1e6:G9} ratio={volumes.Max() / volumes.Min():G9} pMin={minPressure:G9} pMax={maxPressure:G9} pDV={work:G9} transferKg={supplied:G9} trappedKg={trapped:G9} oppositeSamples={opposite} power={point?.ShaftPowerW:G9} mass={point?.Balance.MassKg:E3} energy={point?.Balance.EnergyJ:E3} detail={run.Failure}"));
    }
    if (sweep) return;
    Require(oppositeCase is not null, "Se requiere un motor periódico con caudales simultáneos de transfer en sentidos opuestos.");
    var baseline = oppositeCase!;
    var backwards = baseline with
    {
        Architecture = baseline.Architecture with { Cylinders = baseline.Architecture.Cylinders.Reverse().ToArray() },
        Cylinders = baseline.Cylinders.Reverse().ToArray(), Assignments = baseline.Assignments.Reverse().ToArray()
    };
    var reversed = Run2T(backwards, "Cárter común, orden invertido").Point!;
    Require(Math.Abs(reversed.ShaftPowerW / oppositePoint!.ShaftPowerW - 1) < 1e-5,
        "Potencia invariante al orden de cilindros.");
    var limited = baseline with
    {
        Cylinders = baseline.Cylinders.Select(c => c with { Numerics = c.Numerics with { MaximumStepAttempts = 8000 } }).ToArray()
    };
    var interrupted = TwoStrokeSimulator.Sweep(limited).Runs.Single();
    Require(interrupted is { Status: TwoStrokeRunStatus.WorkBudgetExceeded, RestartState: not null },
        "El presupuesto debe producir un checkpoint conjunto.");
    var resumed = TwoStrokeSimulator.Resume(baseline, interrupted.RestartState!);
    Require(resumed is { Status: TwoStrokeRunStatus.Periodic, Point: not null } &&
        Math.Abs(resumed.Point.ShaftPowerW / oppositePoint.ShaftPowerW - 1) < 1e-10,
        "El checkpoint debe conservar el inventario común y reproducir el resultado.");
    Console.WriteLine("PASS cárter compartido: flujos opuestos, orden y reinicio.");

    var inPhase = AtPhase(0);
    var auxiliary = new AuxiliaryExhaustPort("aux-directo", new PistonPort(.034, .016, .010, .0003, .72));
    var boost = new BoostPortDefinition("boost", new PistonPort(.048, .004, .030, .0002, .70));
    var modified = template with
    {
        AdvancedExhaust = new(.0012, [auxiliary]),
        BoostPorts = [boost],
        Numerics = template.Numerics with { Exterior = ExteriorBoundary.PressureReservoir }
    };
    double bore = geometry.BoreM * 1.025;
    var variants = inPhase with
    {
        Architecture = inPhase.Architecture.WithCylinder(1, c => c with { BoreM = bore }),
        Cylinders = [modified, modified with { Geometry = modified.Geometry with { BoreM = bore } }]
    };
    var varied = Run2T(variants, "L2 2T cárter común, geometrías desiguales, auxiliar y boost").Point!;
    Require(varied.Cylinders.All(c => c.Point.ExhaustBranchMassKg is { Count: >= 2 }),
        "Los escapes auxiliares aportan sus balances al motor con cárter común.");
}

static void BenchmarkGeneralizedCase(int count, bool explicitNetwork = false)
{
    int rpm = 4000;
    var prototype = At(2, false).Cylinder with { Speeds = new(rpm, rpm, 1) };
    string architectureName;
    int cycles, states, cells;
    long accepted, rejected;
    long cellEvaluations;
    double periodicity, massResidual, speciesResidual, energyResidual, solverElapsedMs;
    double workJ, brakePowerW;
    string status;
    long allocatedBefore = GC.GetTotalAllocatedBytes(true);
    var process = System.Diagnostics.Process.GetCurrentProcess();
    if (count == 1)
    {
        architectureName = "L1";
        var point = ReactiveSimulator.Simulate(prototype, rpm);
        cycles = point.Cycles; states = point.Trace.Count;
        cells = prototype.Ducts!.Intake.Cells + prototype.Ducts.Exhaust.Cells;
        accepted = point.AcceptedSteps; rejected = point.RejectedSteps;
        cellEvaluations = point.GasDynamics?.CellEvaluations ?? 0;
        periodicity = point.PeriodicError; massResidual = point.MassResidualKg;
        speciesResidual = point.GasDynamics?.MaximumSpeciesResidualKg ?? 0;
        energyResidual = point.EnergyResidualJ; solverElapsedMs = point.ElapsedMilliseconds; status = "Converged";
        workJ = point.NetWorkJ; brakePowerW = point.BrakePowerW;
    }
    else
    {
        GeneralizedArchitecture architecture = count switch
        {
            2 => GeneralizedTemplates.Inline(2),
            4 => GeneralizedTemplates.Inline(4),
            6 => GeneralizedTemplates.Vee(6, 60),
            8 => GeneralizedTemplates.Vee(8, 90),
            12 => GeneralizedTemplates.W12(),
            16 => GeneralizedTemplates.W16(),
            _ => throw new ArgumentOutOfRangeException(nameof(count))
        };
        architectureName = architecture.Layout switch
        {
            GeneralizedLayout.Vee => $"V{count}",
            GeneralizedLayout.W => $"W{count}-4row",
            _ => $"L{count}"
        };
        var config = GeneralizedFourStrokeConfiguration.Template(architecture, prototype,
            GasGrouping.ByBank, GasGrouping.ByBank);
        if (explicitNetwork) config = PhysicalGasNetwork.FromGroups(config).Attach(config);
        var point = MultiSimulator.Run(config).Points.Single();
        if (point.Status != MultiStatus.Converged || point.Metrics is null)
            throw new InvalidOperationException($"Benchmark {architectureName} failed to converge: {point.Detail}");
        cycles = point.Cycles;
        states = point.Cycle.Count + point.Cylinders.Sum(c => c.Trace.Count);
        cells = config.Cylinders.Sum(c => c.Ducts!.Intake.Cells + c.Ducts.Exhaust.Cells) +
            config.IntakeGroups.Sum(g => g.Side.Trunk.Cells) + config.ExhaustGroups.Sum(g => g.Side.Trunk.Cells) +
            (config.PhysicalNetwork?.Nodes.Sum(n => n.Duct?.Cells ?? 0) ?? 0);
        accepted = point.AcceptedSteps; rejected = point.RejectedSteps;
        cellEvaluations = point.CellEvaluations; periodicity = point.PeriodicError;
        massResidual = point.Balance?.MassKg ?? double.NaN;
        speciesResidual = point.Balance is { } b ? Math.Max(b.MaximumElementKg, b.MaximumInterfaceSpeciesResidualKg) : double.NaN;
        energyResidual = point.Balance?.TotalEnergyJ ?? double.NaN;
        solverElapsedMs = point.ElapsedMilliseconds; status = point.Status.ToString();
        workJ = point.Metrics.NetWorkJ; brakePowerW = point.Metrics.BrakePowerW;
    }
    process.Refresh();
    long allocated = GC.GetTotalAllocatedBytes(true) - allocatedBefore;
    var row = new
    {
        cylinders = count, architecture = architectureName, rpm, trial = Environment.GetEnvironmentVariable("DINO2_BENCHMARK_TRIAL") ?? "1",
        cycles, elapsedMs = solverElapsedMs, peakWorkingSetBytes = process.PeakWorkingSet64,
        allocatedBytes = allocated, sampleStates = states, oneDCells = cells, acceptedSteps = accepted,
        rejectedSteps = rejected, cellEvaluations, periodicityError = periodicity,
        massResidualKg = massResidual, speciesResidualKg = speciesResidual, energyResidualJ = energyResidual, status,
        workJ, brakePowerW, representation = explicitNetwork ? "physical" : "grouped"
    };
    Console.WriteLine(System.Text.Json.JsonSerializer.Serialize(row));
}

static void SuperchargingChecks()
{
    // Independent analytic references (computed outside the production code, see
    // evidence/dino2-1.5-supercharging/VALIDACION-COMPONENTES.md). Air at 101325 Pa, 288.15 K.
    var inlet = new CompressorInlet(101325, 288.15, 101325 / (287 * 288.15), 1.4, 287);
    double cp = inlet.HeatCapacityJPerKgK;
    // Roots: lumped Cole form, Vg=1.6 L/rev, 8000 rpm, PR=1.8, leakage CdA=2e-5 m2.
    var roots = RootsCompressorModel.Evaluate(new(.0016, 2e-5, .95), inlet, 8000, 101325 * 1.8);
    Require(Math.Abs(roots.VolumetricEfficiency!.Value - .964707013) < 1e-6, $"Roots eta_v {roots.VolumetricEfficiency}");
    Require(Math.Abs(roots.SpecificWorkJPerKg - 68579.619645) < .01, $"Roots trabajo específico {roots.SpecificWorkJPerKg}");
    Require(Math.Abs(roots.DischargeTemperatureK - 356.422394) < .01, $"Roots T2 {roots.DischargeTemperatureK}");
    Require(Math.Abs(roots.IsentropicEfficiency!.Value - .771796702) < 1e-6, $"Roots eta_is {roots.IsentropicEfficiency}");
    Require(Math.Abs(roots.GasPowerW - 17292.8) < .01 && Math.Abs(roots.ShaftPowerW - roots.GasPowerW / .95) < 1e-6 &&
        Math.Abs(roots.MechanicalLossW - (roots.ShaftPowerW - roots.GasPowerW)) < 1e-9, "Roots balance gas/eje");
    Require(roots.DomainStatus == CompressorDomainStatus.Inside, "Roots dentro de dominio");
    Console.WriteLine($"ROOTS mdot={roots.MassFlowKgPerS:G9} eta_v={roots.VolumetricEfficiency:G9} eta_is={roots.IsentropicEfficiency:G9} T2={roots.DischargeTemperatureK:F4} Pgas={roots.GasPowerW:F3} Peje={roots.ShaftPowerW:F3}");
    var rootsReverse = RootsCompressorModel.Evaluate(new(.0016, .002, .95), inlet, 1000, 101325 * 1.8);
    Require(rootsReverse.MassFlowKgPerS < 0 && rootsReverse.DomainStatus == CompressorDomainStatus.ReverseFlow, "Roots reflujo por fuga");
    // Screw: matched built-in ratio must recover the exact isentropic work (eta_is = 1, no leakage).
    double viMatched = Math.Pow(2, 1 / 1.4);
    var screwMatched = ScrewCompressorModel.Evaluate(new(.0016, viMatched, 0, 1), inlet, 8000, 101325 * 2);
    Require(Math.Abs(screwMatched.IsentropicEfficiency!.Value - 1) < 1e-9, $"Tornillo acoplado eta_is {screwMatched.IsentropicEfficiency}");
    Require(Math.Abs(screwMatched.SpecificWorkJPerKg - cp * 288.15 * (Math.Pow(2, .4 / 1.4) - 1)) < .01, "Tornillo acoplado trabajo isentrópico");
    var screwOver = ScrewCompressorModel.Evaluate(new(.0016, 3, 0, .95), inlet, 8000, 101325 * 2);
    Require(Math.Abs(screwOver.IsentropicEfficiency!.Value - .732640736) < 1e-6, $"Tornillo sobrecomprimido eta_is {screwOver.IsentropicEfficiency}");
    Require(screwOver.Detail is not null && screwOver.Detail.Contains("Sobrecompresión"), "Tornillo sobrecompresión identificada");
    var screwUnder = ScrewCompressorModel.Evaluate(new(.0016, 1.3, 0, .95), inlet, 8000, 101325 * 2);
    Require(screwUnder.IsentropicEfficiency!.Value < 1 && screwUnder.IsentropicEfficiency!.Value > screwOver.IsentropicEfficiency!.Value &&
        screwUnder.Detail is not null && screwUnder.Detail.Contains("Subcompresión"), "Tornillo subcompresión identificada");
    Console.WriteLine($"TORNILLO acoplado w={screwMatched.SpecificWorkJPerKg:F3} sobre eta_is={screwOver.IsentropicEfficiency:G9} bajo eta_is={screwUnder.IsentropicEfficiency:G9}");
    // Centrifugal on the labelled synthetic map: solve, surge, choke, overspeed.
    var map = SyntheticCompressorMap.Generate();
    Require(map.Metadata.DataKind == CompressorMapDataKind.Synthetic, "Mapa sintético identificado como tal");
    var centrifugal = new CentrifugalCompressorModel(map, .97);
    var solved = centrifugal.Evaluate(inlet, 100000, 101325 * 1.8);
    Require(solved.DomainStatus == CompressorDomainStatus.Inside && Math.Abs(solved.PressureRatio - 1.8) < 1e-9,
        $"Centrífugo resuelve PR objetivo: {solved.PressureRatio} {solved.DomainStatus}");
    Require(Math.Abs(map.PressureRatioAt(solved.CorrectedMassFlowKgPerS, solved.CorrectedSpeedRpm) - 1.8) < 1e-9, "Centrífugo punto sobre la línea interpolada");
    Require(solved.MassFlowKgPerS > 0 && solved.ShaftPowerW > solved.GasPowerW && solved.DischargeTemperatureK > 288.15, "Centrífugo potencia y temperatura");
    var surge = centrifugal.Evaluate(inlet, 50000, 101325 * 3.5);
    Require(surge.DomainStatus == CompressorDomainStatus.Surge, $"Centrífugo surge {surge.DomainStatus}");
    var choke = centrifugal.Evaluate(inlet, 110000, 101325 * 1.05);
    Require(choke.DomainStatus == CompressorDomainStatus.Choke, $"Centrífugo choke {choke.DomainStatus}");
    var overspeed = new CentrifugalCompressorModel(map, .97, 90000).Evaluate(inlet, 100000, 101325 * 1.8);
    Require(overspeed.DomainStatus == CompressorDomainStatus.Overspeed, $"Centrífugo sobrevelocidad {overspeed.DomainStatus}");
    Console.WriteLine($"CENTRIFUGO mdot={solved.MassFlowKgPerS:G9} mdot_corr={solved.CorrectedMassFlowKgPerS:G9} eta_is={solved.IsentropicEfficiency:G9} T2={solved.DischargeTemperatureK:F3} Peje={solved.ShaftPowerW:F3}");
    // Map CSV round-trip and rejection of inadmissible data.
    var roundTrip = CompressorMap.FromCsv(map.ToCsv());
    Require(roundTrip.Metadata.DataKind == CompressorMapDataKind.Synthetic && roundTrip.Lines.Count == map.Lines.Count &&
        Math.Abs(roundTrip.Lines[0].Points[0].CorrectedFlowKgPerS - map.Lines[0].Points[0].CorrectedFlowKgPerS) < 1e-15, "Mapa CSV ida y vuelta");
    try
    {
        string withoutManufacturer = string.Join("\n", map.ToCsv().Split('\n').Where(l => !l.StartsWith("# manufacturer:")));
        CompressorMap.FromCsv(withoutManufacturer); Require(false, "Metadato corrupto aceptado");
    }
    catch (ArgumentException) { }
    var badEta = new CompressorMap(map.Metadata,
        [.. map.Lines.Select((l, i) => i == 0 ? new CompressorSpeedLine(l.CorrectedSpeedRpm,
            l.Points.Select((p, j) => j == 0 ? p with { IsentropicEfficiency = 1.05 } : p).ToArray()) : l)]);
    try { badEta.Validate(); Require(false, "Rendimiento >1 aceptado"); } catch (ArgumentException) { }
    var badPr = new CompressorMap(map.Metadata,
        [.. map.Lines.Select((l, i) => i == 0 ? new CompressorSpeedLine(l.CorrectedSpeedRpm,
            l.Points.Select((p, j) => j == l.Points.Count - 1 ? p with { PressureRatio = p.PressureRatio + .2 } : p).ToArray()) : l)]);
    try { badPr.Validate(); Require(false, "PR no monótona aceptada"); } catch (ArgumentException) { }
    // Intercooler: prescribed effectiveness and NTU against independent references.
    var hotInlet = new CompressorInlet(200000, 420, 200000 / (287 * 420), 1.4, 287);
    var basic = IntercoolerModel.Evaluate(new(IntercoolerModelKind.Effectiveness, .7, 0, 0, 300, .05, 2), hotInlet, .15);
    Require(Math.Abs(basic.OutletTemperatureK - 336) < 1e-9 && Math.Abs(basic.HeatExtractedW - .15 * cp * 84) < 1e-6, "Intercooler efectividad prescrita");
    var ntu = IntercoolerModel.Evaluate(new(IntercoolerModelKind.EffectivenessNTU, 0, 2.5, 300, 300, .05, 2), hotInlet, .15);
    Require(Math.Abs(ntu.OutletTemperatureK - 325.140645) < .01 && Math.Abs(ntu.HeatExtractedW - 14292.933359) < .01,
        $"Intercooler NTU T2={ntu.OutletTemperatureK} Q={ntu.HeatExtractedW}");
    Require(ntu.OutletTemperatureK >= 300 && basic.PressureDropPa > 0, "Intercooler límites físicos");
    Console.WriteLine($"INTERCOOLER básico T2={basic.OutletTemperatureK:F4} NTU T2={ntu.OutletTemperatureK:F4} Qntu={ntu.HeatExtractedW:F3} dp={ntu.PressureDropPa:F2}");
    // Bypass: choked reference flow, signed reversal, pressure-proportional opening.
    var bypassUp = new CompressorInlet(200000, 350, 200000 / (287 * 350), 1.4, 287);
    var bypassDown = new CompressorInlet(101325, 300, 101325 / (287 * 300), 1.4, 287);
    var bypassParams = new BypassParameters(BypassOpeningMode.Fixed, .002, .7, 1, null, 0, 0, 0);
    var bypass = BypassValveModel.Evaluate(bypassParams, bypassUp, bypassDown, 4000);
    Require(Math.Abs(bypass.MassFlowKgPerS - .715759891) < 1e-6, $"Bypass estrangulado {bypass.MassFlowKgPerS}");
    var bypassReverse = BypassValveModel.Evaluate(bypassParams, bypassDown, bypassUp, 4000);
    Require(bypassReverse.MassFlowKgPerS < 0, "Bypass flujo inverso firmado");
    var wastegateComponent = new GasLinkComponent(GasLinkComponentKind.Wastegate)
    { OpeningMode = BypassOpeningMode.PressureProportional, GeometricAreaM2 = .0004,
        DischargeCoefficient = .7, TargetPressurePa = 150000, PressureGainPerPa = 1e-5 };
    wastegateComponent.Validate();
    var wastegateOpen = GasLinkComponentEvaluator.Evaluate(wastegateComponent,
        bypassUp with { PressurePa = 200000 }, bypassDown, 4000);
    var wastegateClosed = GasLinkComponentEvaluator.Evaluate(wastegateComponent,
        bypassUp with { PressurePa = 120000 }, bypassDown, 4000);
    Require(wastegateOpen.MassFlowKgPerS > 0 && wastegateClosed.MassFlowKgPerS == 0,
        "Wastegate física regula área y caudal sin imponer presión de admisión");
    var bypassControl = new BypassParameters(BypassOpeningMode.PressureProportional, .002, .7, 0, null, 150000, 1e-5, 0);
    Require(bypassControl.OpeningFractionAt(4000, 150000) == 0 && Math.Abs(bypassControl.OpeningFractionAt(4000, 200000) - .5) < 1e-12,
        "Bypass apertura proporcional a presión");
    // Link component dispatch: crank speed uses its ratio; turbo speed is supplied by the common shaft state.
    var component = new GasLinkComponent(GasLinkComponentKind.CompressorCentrifugal)
    { DriveRatio = 18, MechanicalEfficiency = .97, Map = map };
    component.Validate();
    var dispatched = GasLinkComponentEvaluator.Evaluate(component, inlet, inlet with { PressurePa = 101325 * 1.8 }, 6000);
    Require(Math.Abs(dispatched.Compressor!.CorrectedSpeedRpm - 108000) < 1e-6 && dispatched.WorkIntoGasW > 0, "Relación de transmisión al eje");
    var turboDriven = component with { DriveSource = CompressorDriveSource.TurboShaft,
        TurboShaftId = "test-shaft", DriveRatio = 1 };
    turboDriven.Validate();
    var turboDispatched = GasLinkComponentEvaluator.Evaluate(turboDriven, inlet,
        inlet with { PressurePa = 101325 * 1.8 }, 6000, turboShaftSpeedRpm: 72000);
    Require(Math.Abs(turboDispatched.Compressor!.CorrectedSpeedRpm - 72000) < 1e-6 &&
            turboDispatched.CompressorShaftPowerW > 0,
        "El mismo compresor de mapa usa el régimen suministrado por el eje turbo.");
    try
    {
        _ = GasLinkComponentEvaluator.Evaluate(turboDriven, inlet, inlet with { PressurePa = 101325 * 1.8 }, 6000);
        Require(false, "Falta de estado del eje turbo aceptada.");
    }
    catch (InvalidOperationException) { }
    Console.WriteLine("PASS sobrealimentación: componentes analíticos, mapas, intercooler, bypass y transmisión.");
}

static GeneralizedFourStrokeConfiguration Supercharged(GeneralizedFourStrokeConfiguration historical,
    Func<GasLinkComponent> compressor, bool intercooler = false, bool bypass = false)
{
    var graph = PhysicalGasNetwork.FromGroups(historical);
    var plenums = graph.Nodes.Where(n => n.Kind == GasNodeKind.Plenum && n.Side == GasNetworkSide.Intake).ToArray();
    var nodes = graph.Nodes.ToList();
    var links = graph.Links.ToList();
    foreach (var plenum in plenums)
    {
        string boundaryId = plenum.Id + "-boundary", ductId = plenum.Id + "-duct";
        nodes.RemoveAll(n => n.Id == ductId);
        links.RemoveAll(l => l.To.NodeId == ductId || l.From.NodeId == ductId);
        var component = compressor();
        if (!intercooler)
        {
            links.Add(new GasLink($"comp-{plenum.Id}", new(boundaryId, GasNodePort.Mixed),
                new(plenum.Id, GasNodePort.Mixed)) { Component = component });
        }
        else
        {
            string boostNode = $"boost-{plenum.Id}";
            nodes.Add(new GasNode(boostNode, GasNetworkSide.Intake, GasNodeKind.Volume, plenum.VolumeM3));
            links.Add(new GasLink($"comp-{plenum.Id}", new(boundaryId, GasNodePort.Mixed),
                new(boostNode, GasNodePort.Mixed)) { Component = component });
            links.Add(new GasLink($"ic-{plenum.Id}", new(boostNode, GasNodePort.Mixed),
                new(plenum.Id, GasNodePort.Mixed))
            {
                Component = new(GasLinkComponentKind.Intercooler)
                {
                    IntercoolerKind = IntercoolerModelKind.Effectiveness, Effectiveness = .75,
                    CoolantTemperatureK = 300, FaceAreaM2 = .06, PressureLossCoefficient = 1.5
                }
            });
            if (bypass)
                links.Add(new GasLink($"bp-{plenum.Id}", new(boostNode, GasNodePort.Mixed),
                    new(plenum.Id, GasNodePort.Mixed))
                {
                    Component = new(GasLinkComponentKind.BypassRecirculation)
                    {
                        OpeningMode = BypassOpeningMode.PressureProportional, GeometricAreaM2 = .0004,
                        DischargeCoefficient = .7, TargetPressurePa = 200000, PressureGainPerPa = 3e-6,
                        BaseFraction = 0, Provenance = "genérico de prueba"
                    }
                });
        }
    }
    var rebuilt = new PhysicalGasNetwork([.. nodes], [.. links], graph.Runners);
    return rebuilt.Attach(historical);
}

static (double PressurePa, double TemperatureK) PlenumMean(GeneralizedMultiPoint point, string plenumId)
{
    var samples = point.Cycle.Select(s => s.NetworkNodes![plenumId]).ToArray();
    return (samples.Average(s => s.PressurePa), samples.Average(s => s.TemperatureK));
}

static void SuperchargingEngineChecks(bool full)
{
    static GasLinkComponent Roots(double displacement = .00065) => new(GasLinkComponentKind.CompressorRoots)
    { DriveRatio = 2, MechanicalEfficiency = .95, DisplacementM3PerRev = displacement, EffectiveLeakageAreaM2 = 1e-5, Provenance = "genérico de prueba" };
    bool bypassWithoutCoolerRejected = false;
    try { new SuperchargingPreset(SuperchargingPresetMode.Roots, Roots(), Bypass: true).Validate(); }
    catch (ArgumentException error) when (error.Message.Contains("intercooler", StringComparison.OrdinalIgnoreCase))
    { bypassWithoutCoolerRejected = true; }
    Require(bypassWithoutCoolerRejected, "el preset no ignora silenciosamente un bypass sin intercooler");
    var l4 = GasTemplate(GeneralizedTemplates.Inline(4), GasGrouping.Common, GasGrouping.Common);
    var atmospheric = RunGeneralized(PhysicalGasNetwork.FromGroups(l4).Attach(l4), "L4 físico atmosférico");
    void Report(string label, GeneralizedMultiPoint point, string plenumId)
    {
        var (p, t) = PlenumMean(point, plenumId);
        var s = point.Supercharging!;
        Console.WriteLine(FormattableString.Invariant(
            $"{label}: boostMeanPa={p:F0} plenumMeanK={t:F2} compWorkJ={point.Metrics!.CompressorWorkJ:G9} compPowerW={point.Metrics.CompressorPowerW:G9} brakeW={point.Metrics.BrakePowerW:G9} atmBrakeW={atmospheric.Metrics!.BrakePowerW:G9} worst={s.WorstDomainStatus} links={s.Links.Count}"));
        foreach (var link in s.Links)
            Console.WriteLine(FormattableString.Invariant(
                $"  {link.LinkId} kind={link.Kind} massCycleKg={link.MassPerCycleKg:G9} avgMdot={link.AverageMassFlowKgPerS:G9} WgasJ={link.WorkIntoGasJPerCycle:G9} WshaftJ={link.ShaftWorkJPerCycle:G9} heatJ={link.HeatIntoGasJPerCycle:G9} status={link.DomainStatus} detail={link.Detail}"));
    }
    // Roots (Case B): pressure emerges from the coupled plenum; shaft work booked once.
    var rootsPoint = RunGeneralized(Supercharged(l4, () => Roots()), "L4 Roots");
    Require(rootsPoint.Metrics!.CompressorWorkJ > 0 && rootsPoint.Metrics.CompressorPowerW > 0, "Roots: trabajo absorbido positivo");
    Require(Math.Abs(rootsPoint.Metrics.BrakePowerW -
        (rootsPoint.Metrics.NetWorkJ - rootsPoint.Metrics.FrictionWorkJ - rootsPoint.Metrics.CompressorWorkJ) * 4000 / 120) < 1e-6,
        "Roots: potencia neta = indicada − fricción − compresor (una sola vez)");
    Require(rootsPoint.Supercharging is { WorstDomainStatus: CompressorDomainStatus.Inside }, "Roots: punto dentro del mapa/dominio");
    var (rootsP, rootsT) = PlenumMean(rootsPoint, "Intake-intake-all");
    Require(rootsP > 115000, $"Roots: sobrepresión emergente en plenum {rootsP:F0} Pa");
    Require(rootsPoint.Metrics.BrakePowerW > atmospheric.Metrics!.BrakePowerW * 1.1, "Roots: potencia neta supera a la atmosférica");
    Report("L4-ROOTS", rootsPoint, "Intake-intake-all");
    // Roots + intercooler (Case A/B): outlet temperature falls, heat ledger is negative into gas.
    var icPoint = RunGeneralized(Supercharged(l4, () => Roots(), intercooler: true), "L4 Roots+intercooler");
    var (_, icT) = PlenumMean(icPoint, "Intake-intake-all");
    Require(icT < rootsT - 5, $"Intercooler: plenum más frío ({icT:F1} < {rootsT:F1} K)");
    Require(icPoint.Supercharging!.Links.Any(l => l.Kind == GasLinkComponentKind.Intercooler && l.HeatIntoGasJPerCycle < 0),
        "Intercooler: calor extraído registrado en el ledger");
    Report("L4-ROOTS-IC", icPoint, "Intake-intake-all");
    // Screw + IC + pressure-controlled bypass (Case B): bypass acts on area, pressure emerges.
    var screwPoint = RunGeneralized(Supercharged(l4, () => new GasLinkComponent(GasLinkComponentKind.CompressorScrew)
    { DriveRatio = 2, MechanicalEfficiency = .95, DisplacementM3PerRev = .0007, BuiltInVolumeRatio = 2.2, EffectiveLeakageAreaM2 = 5e-6, Provenance = "genérico de prueba" },
        intercooler: true, bypass: true), "L4 tornillo+IC+bypass");
    Require(screwPoint.Supercharging!.Links.Any(l => l.Kind == GasLinkComponentKind.CompressorScrew && l.WorkIntoGasJPerCycle > 0),
        "Tornillo: trabajo al gas positivo");
    var (screwP, _) = PlenumMean(screwPoint, "Intake-intake-all");
    Require(screwP > 115000 && screwP < 260000, $"Tornillo+bypass: presión regulada físicamente {screwP:F0} Pa");
    Require(screwPoint.Supercharging!.Links.Single(l => l.Kind == GasLinkComponentKind.BypassRecirculation).MassPerCycleKg > -5e-4,
        "Tornillo+bypass: sin recirculación inversa neta apreciable con el área declarada");
    Report("L4-SCREW-IC-BP", screwPoint, "Intake-intake-all");
    // Centrifugal (Case B) on the labelled synthetic map + intercooler.
    var centrifugal = Supercharged(l4, () => new GasLinkComponent(GasLinkComponentKind.CompressorCentrifugal)
    { DriveRatio = 22, MechanicalEfficiency = .97, Map = SyntheticCompressorMap.Generate(120000, .18, 2.8, .74), MaximumShaftSpeedRpm = 130000, Provenance = "mapa sintético de prueba" },
        intercooler: true);
    var centPoint = RunGeneralized(centrifugal, "L4 centrífugo+IC");
    var (centP, _) = PlenumMean(centPoint, "Intake-intake-all");
    Require(centP > 110000, $"Centrífugo: sobrepresión emergente {centP:F0} Pa");
    Require(centPoint.Status == MultiStatus.Converged && centPoint.Supercharging!.WorstDomainStatus == CompressorDomainStatus.Inside,
        $"Centrífugo: el punto aceptado debe quedar dentro del mapa ({centPoint.Status}/{centPoint.Supercharging!.WorstDomainStatus})");
    Require(centPoint.Supercharging!.Links.Any(l => l.Kind == GasLinkComponentKind.CompressorCentrifugal && l.AverageMassFlowKgPerS > 0),
        "Centrífugo: caudal entregado positivo");
    Report("L4-CENT-IC", centPoint, "Intake-intake-all");
    var outOfMapConfig = Supercharged(l4, () => new GasLinkComponent(GasLinkComponentKind.CompressorCentrifugal)
    { DriveRatio = 22, MechanicalEfficiency = .97, Map = SyntheticCompressorMap.Generate(120000, .18, 2.8, .74),
        MaximumShaftSpeedRpm = 70000, Provenance = "mapa sintético (prueba fuera de dominio)" });
    var outOfMapPoint = MultiSimulator.Run(outOfMapConfig).Points.Single();
    Require(outOfMapPoint.Status == MultiStatus.OutsideDomain &&
        outOfMapPoint.Detail?.Contains("no se acepta como punto físico", StringComparison.OrdinalIgnoreCase) == true &&
        outOfMapPoint.Supercharging?.WorstDomainStatus != CompressorDomainStatus.Inside,
        $"Centrífugo fuera de dominio queda registrado como no aceptado ({outOfMapPoint.Status}/{outOfMapPoint.Supercharging?.WorstDomainStatus})");
    // V8 with one compressor per bank (Case C): each compressor booked exactly once.
    var v8 = GasTemplate(GeneralizedTemplates.Vee(8, 90), GasGrouping.ByBank, GasGrouping.ByBank);
    var v8Point = RunGeneralized(Supercharged(v8, () => Roots()), "V8 Roots por bancada");
    var v8Links = v8Point.Supercharging!.Links.Where(l => l.Kind == GasLinkComponentKind.CompressorRoots).ToArray();
    Require(v8Links.Length == 2 && v8Point.Metrics!.CompressorWorkJ > 0, "V8: dos compresores, trabajo total único");
    Require(Math.Abs(v8Point.Metrics!.CompressorWorkJ - v8Links.Sum(l => l.ShaftWorkJPerCycle)) < 1e-9,
        "V8: suma de ejes = trabajo de compresor agregado");
    Report("V8-ROOTS-BANK", v8Point, "Intake-intake-B1");
    var v8Common = GasTemplate(GeneralizedTemplates.Vee(8, 90), GasGrouping.Common, GasGrouping.Common);
    var v8CommonPoint = RunGeneralized(Supercharged(v8Common, () => Roots(.0013)), "V8 Roots común");
    var v8CommonLinks = v8CommonPoint.Supercharging!.Links.Where(l => l.Kind == GasLinkComponentKind.CompressorRoots).ToArray();
    Require(v8CommonLinks.Length == 1 && v8CommonPoint.Status == MultiStatus.Converged &&
        v8CommonPoint.Metrics!.CompressorPowerW > 0, "V8: un compresor común entrega y descuenta potencia una vez");
    Report("V8-ROOTS-COMMON", v8CommonPoint, "Intake-intake-all");
    // Prescribed reference mode (Case A/B boundary): no compressor work is booked.
    var prescribedConfig = l4 with { PrescribedBoost = new(185000, 320, 101325, .004, .02) };
    var prescribedPoint = RunGeneralized(prescribedConfig, "L4 admisión prescrita");
    Require(prescribedPoint.Supercharging is { PrescribedMode: true } && prescribedPoint.Metrics!.CompressorWorkJ == 0 &&
        prescribedPoint.Metrics!.CompressorPowerW == 0, "Prescrito: modo etiquetado sin trabajo de compresor");
    Require(Math.Abs(prescribedPoint.Metrics!.BrakePowerW -
        (prescribedPoint.Metrics!.NetWorkJ - prescribedPoint.Metrics!.FrictionWorkJ) * 4000 / 120) < 1e-6,
        "Prescrito: freno sin sustracción de compresor (limitación declarada)");
    Console.WriteLine(FormattableString.Invariant($"L4-PRESCRIBED: junctionMeanPa={prescribedPoint.Cycle.Average(s => s.IntakeByGroup.Values.First().JunctionPa):F0} brakeW={prescribedPoint.Metrics.BrakePowerW:G9}"));
    if (full)
    {
        var w12 = GasTemplate(GeneralizedTemplates.W12(), GasGrouping.ByRow, GasGrouping.ByRow);
        var w12Point = RunGeneralized(Supercharged(w12, () => Roots(.00035)), "W12 Roots por fila");
        Require(w12Point.Metrics!.CompressorWorkJ > 0, "W12: trabajo de compresor positivo");
        Report("W12-ROOTS-ROW", w12Point, "Intake-intake-R1");
        var w16 = GasTemplate(GeneralizedTemplates.W16(), GasGrouping.ByBank, GasGrouping.ByRow);
        var w16Point = RunGeneralized(Supercharged(w16, () => Roots(.00065)), "W16 Roots por bancada");
        Require(w16Point.Metrics!.CompressorWorkJ > 0 && w16Point.Status == MultiStatus.Converged, "W16: arquitectura conservada con sobrealimentación");
        Report("W16-ROOTS-BANK", w16Point, "Intake-intake-B1");
    }
    Console.WriteLine("PASS motores sobrealimentados: L4 Roots/tornillo/centrífugo, intercooler, bypass, V8 por bancada y modo prescrito.");
}

static void TurboNetworkSmoke()
{
    var l4Base = GasTemplate(GeneralizedTemplates.Inline(4), GasGrouping.Common, GasGrouping.Common);
    var l4 = l4Base with { Cylinders = l4Base.Cylinders.Select(c => c with
        { Solver = c.Solver with { MaximumCycles = 200, PeriodicTolerance = 1e-5 } }).ToArray() };
    var shaft = new TurboShaftConfiguration("turbo-1", .0003, .001, 30000, 220000);
    var compressor = new GasLinkComponent(GasLinkComponentKind.CompressorRoots)
    { DriveRatio = 1, MechanicalEfficiency = .95, DisplacementM3PerRev = .00008,
        EffectiveLeakageAreaM2 = 1e-5, Provenance = "genérico de prueba turbo" };
    var turbine = new GasLinkComponent(GasLinkComponentKind.Turbine)
    { TurbineEffectiveAreaM2 = .0002, TurbineDischargeCoefficient = .8,
        TurbineTotalToTotalEfficiency = .7, TurbineMechanicalEfficiency = .95,
        Provenance = "aproximación genérica de prueba" };
    var wastegate = new GasLinkComponent(GasLinkComponentKind.Wastegate)
    { OpeningMode = BypassOpeningMode.PressureProportional, GeometricAreaM2 = .0008,
        DischargeCoefficient = .75, TargetPressurePa = 150000, PressureGainPerPa = 1e-5 };
    var intercooler = new GasLinkComponent(GasLinkComponentKind.Intercooler)
    { IntercoolerKind = IntercoolerModelKind.Effectiveness, Effectiveness = .75,
        CoolantTemperatureK = 300, FaceAreaM2 = .06, PressureLossCoefficient = 1.5 };
    var turbo = TurbocompressorNetworkBuilder.ApplySingleTurbo(l4, shaft, compressor, turbine,
        intercooler: intercooler, wastegate: wastegate);
    var turboWithWastegate = TurbocompressorNetworkBuilder.ApplySingleTurbo(l4, shaft, compressor, turbine,
        wastegate: wastegate);
    Require(turboWithWastegate.PhysicalNetwork!.Links.Any(l => l.Component?.Kind == GasLinkComponentKind.Wastegate) &&
        turboWithWastegate.PhysicalNetwork.Links.Count(l => l.To.NodeId == "Exhaust-exhaust-all-boundary") == 2,
        "Wastegate: rama paralela física desde colector a frontera de escape");
    string path = Path.Combine(Path.GetTempPath(), $"dino2-turbo-{Guid.NewGuid():N}.d4m");
    GeneralizedFourStrokeFiles.Save(path, new(turbo));
    var restored = GeneralizedFourStrokeFiles.Load(path);
    Require(restored.Current.TurboShafts.SequenceEqual(turbo.TurboShafts) &&
        restored.Current.PhysicalNetwork!.Links.SequenceEqual(turbo.PhysicalNetwork!.Links),
        "L4 turbo guarda y reabre componentes, wastegate, intercooler y eje");
    long allocation = GC.GetTotalAllocatedBytes(true);
    var run = MultiSimulator.Run(restored.Current);
    var point = run.Points.Single();
    Console.WriteLine(FormattableString.Invariant(
        $"L4-TURBO: status={point.Status} periodic={point.PeriodicError:G6} cycles={point.Cycles} brakeW={point.Metrics?.BrakePowerW:G9} compTurboJ={point.Metrics?.TurboCompressorWorkJ:G9} turbineJ={point.Metrics?.TurbineShaftWorkJ:G9} lossJ={point.Metrics?.TurboMechanicalLossJ:G9} balanceE={point.Balance?.TotalEnergyJ:E3} detail={point.Detail}"));
    Benchmark("L4-Roots", point, allocation);
    if (point.Cycle.FirstOrDefault()?.NetworkNodes is { } networkSamples)
        Console.WriteLine(FormattableString.Invariant($"  pIntake={point.Cycle.Average(s => s.NetworkNodes!["Intake-intake-all"].PressurePa):G8} pExhaust={point.Cycle.Average(s => s.NetworkNodes!["Exhaust-exhaust-all"].PressurePa):G8}"));
    foreach (var link in point.Supercharging?.Links ?? []) Console.WriteLine($"  {link.LinkId}: m={link.MassPerCycleKg:G8}, Wgas={link.WorkIntoGasJPerCycle:G8}, Wshaft={link.ShaftWorkJPerCycle:G8}, Wturb={link.TurbineShaftWorkJPerCycle:G8}, loss={link.MechanicalLossJPerCycle:G8}");
    foreach (var rotor in point.Supercharging?.TurboShafts ?? []) Console.WriteLine($"  shaft {rotor.Id}: rpm={rotor.SpeedRpm:G8} dE={rotor.EnergyChangeJ:G8} residualP={rotor.CycleMeanNetPowerW:G8}");
    Require(point.Status == MultiStatus.Converged,
        $"L4 turbo: punto periódico aceptado dentro del dominio ({point.Detail})");
    Require(point.Supercharging is { TurboShafts.Count: 1, WorstDomainStatus: CompressorDomainStatus.Inside } &&
        point.Supercharging.Links.Any(l => l.Kind == GasLinkComponentKind.Turbine && l.TurbineShaftWorkJPerCycle > 0) &&
        point.Supercharging.Links.Any(l => l.Kind == GasLinkComponentKind.Wastegate && l.MassPerCycleKg > 0) &&
        point.Supercharging.Links.Any(l => l.Kind == GasLinkComponentKind.Intercooler && l.HeatIntoGasJPerCycle < 0),
        "L4 turbo: resumen del eje y turbina");
    Require(point.Metrics!.TurboCompressorWorkJ > 0 && point.Metrics.CrankCompressorWorkJ == 0,
        "L4 turbo: el compresor consume eje turbo y no se descuenta al cigüeñal");
    Require(point.Supercharging!.TurboShafts[0].SpeedRpm is > 0 and <= 220000,
        "L4 turbo: velocidad dinámica dentro de límites");
    Require(Math.Abs(point.Supercharging.TurboShafts[0].CycleMeanNetPowerW) < 1,
        $"L4 turbo: balance medio del eje {point.Supercharging.TurboShafts[0].CycleMeanNetPowerW:G6} W");
    Require(Math.Abs(point.Balance!.TotalEnergyJ) < 2e-6,
        $"L4 turbo: conservación de energía global {point.Balance.TotalEnergyJ:E3}");
    GeneralizedFourStrokeFiles.Save(path, new(restored.Current) { LastResult = run });
    var reopened = GeneralizedFourStrokeFiles.Load(path);
    Require(reopened.LastResult?.Points.Single().Supercharging?.TurboShafts.Single().SpeedRpm ==
        point.Supercharging?.TurboShafts.Single().SpeedRpm,
        "L4 turbo guarda y recupera el resultado periódico y el estado del eje");
    File.Delete(path);

    var seeded = turbo with { TurboShafts = [shaft with { InitialSpeedRpm = point.Supercharging!.TurboShafts[0].SpeedRpm }] };
    allocation = GC.GetTotalAllocatedBytes(true);
    var seededPoint = MultiSimulator.Run(seeded).Points.Single();
    Benchmark("L4-Roots-seeded", seededPoint, allocation);
    Require(seededPoint.Status == MultiStatus.Converged && Math.Abs(seededPoint.Supercharging!.TurboShafts[0].SpeedRpm -
        point.Supercharging.TurboShafts[0].SpeedRpm) < 40 && Math.Abs(seededPoint.Metrics!.BrakePowerW - point.Metrics!.BrakePowerW) < 100,
        "L4 turbo: convergencia al mismo punto con semilla de eje distinta");

    var pairs = new[] { "A", "B" }.Select(id => new TurbochargerPair(
        new TurboShaftConfiguration("turbo-" + id, .00015, .0005, 30000, 220000),
        compressor with { DisplacementM3PerRev = .00004 },
        turbine with { TurbineEffectiveAreaM2 = .0001 },
        wastegate with { GeometricAreaM2 = .0004 })).ToArray();
    var biturbo = TurbocompressorNetworkBuilder.ApplyParallelTurbos(l4, pairs, intercooler);
    allocation = GC.GetTotalAllocatedBytes(true);
    var biPoint = MultiSimulator.Run(biturbo).Points.Single();
    Benchmark("L4-biturbo", biPoint, allocation);
    Console.WriteLine(FormattableString.Invariant(
        $"L4-BITURBO: status={biPoint.Status} periodic={biPoint.PeriodicError:G6} brakeW={biPoint.Metrics?.BrakePowerW:G9} shafts={biPoint.Supercharging?.TurboShafts.Count} domain={biPoint.Supercharging?.WorstDomainStatus} balanceE={biPoint.Balance?.TotalEnergyJ:E3} detail={biPoint.Detail}"));
    foreach (var rotor in biPoint.Supercharging?.TurboShafts ?? [])
        Console.WriteLine(FormattableString.Invariant($"  {rotor.Id}: rpm={rotor.SpeedRpm:G8} meanResidual={rotor.CycleMeanNetPowerW:G8} W"));
    Require(biPoint.Status == MultiStatus.Converged && biPoint.Supercharging is
        { TurboShafts.Count: 2, WorstDomainStatus: CompressorDomainStatus.Inside } &&
        biPoint.Supercharging.TurboShafts.All(s => s.SpeedRpm is > 0 and <= 220000 && Math.Abs(s.CycleMeanNetPowerW) < 1) &&
        biPoint.Supercharging.Links.Count(l => l.Kind == GasLinkComponentKind.CompressorRoots) == 2 &&
        biPoint.Supercharging.Links.Count(l => l.Kind == GasLinkComponentKind.Turbine) == 2 &&
        biPoint.Supercharging.Links.Count(l => l.Kind == GasLinkComponentKind.Wastegate) == 2 &&
        biPoint.Supercharging.Links.Count(l => l.Kind == GasLinkComponentKind.Intercooler) == 1 &&
        Math.Abs(biPoint.Balance!.TotalEnergyJ) < 2e-6,
        $"L4 biturbo paralelo: periodicidad, dos ejes, dominio y conservación ({biPoint.Detail})");
}

static void Benchmark(string label, GeneralizedMultiPoint point, long allocation)
{
    using var process = System.Diagnostics.Process.GetCurrentProcess();
    double? residual = point.Supercharging?.TurboShafts.Select(s => Math.Abs(s.CycleMeanNetPowerW)).DefaultIfEmpty().Max();
    Console.WriteLine(FormattableString.Invariant($"BENCH,{label},{point.Rpm},{point.Status},{point.ElapsedMilliseconds:F0},{process.PeakWorkingSet64},{GC.GetTotalAllocatedBytes(true) - allocation},{point.Cycles},{point.AcceptedSteps},{point.RejectedSteps},{point.CellEvaluations},{residual:G9}"));
}

static void MappedTurboChecks()
{
    var compressorMap = SyntheticCompressorMap.Generate(150000, .12, 2.3, .78);
    double[] ratios = [1.00001, 1.1, 1.25, 1.5, 1.75, 2, 2.5, 3, 4];
    var turbineMap = new TurbineMap(new("Sintético Dino2", "L4 acoplado", "Fixture numérico", "2026",
        TurbineMapDataKind.Synthetic, 101325, 288.15, TurbineMapOutletConvention.TotalPressure,
        "Sin datos medidos"), new[] { 1000.0, 40000, 80000, 150000 }.Select(speed => new TurbineSpeedLine(speed,
        ratios.Select(ratio => new TurbineMapPoint(ratio,
            .043 * Math.Sqrt(Math.Min(1, (ratio - 1) / .85)), .74)).ToArray())).ToArray());
    var compressor = new GasLinkComponent(GasLinkComponentKind.CompressorCentrifugal)
    { Map = compressorMap, MechanicalEfficiency = .96 };
    var turbine = new GasLinkComponent(GasLinkComponentKind.Turbine)
    { TurbineMap = turbineMap, TurbineEffectiveAreaM2 = .0002, TurbineMechanicalEfficiency = .95 };
    var intercooler = new GasLinkComponent(GasLinkComponentKind.Intercooler)
    { Effectiveness = .75, CoolantTemperatureK = 300, FaceAreaM2 = .002, PressureLossCoefficient = 1.5 };
    var wastegate = new GasLinkComponent(GasLinkComponentKind.Wastegate)
    { OpeningMode = BypassOpeningMode.PressureProportional, GeometricAreaM2 = .0004,
        DischargeCoefficient = .75, TargetPressurePa = 160000, PressureGainPerPa = 1e-5 };
    foreach (int rpm in new[] { 4000, 3500, 3750 })
    {
        var l4 = GasTemplate(GeneralizedTemplates.Inline(4), GasGrouping.Common, GasGrouping.Common, rpm: rpm);
        l4 = l4 with { Cylinders = l4.Cylinders.Select(c => c with
            { Solver = c.Solver with { MaximumCycles = 200, PeriodicTolerance = 1e-5 } }).ToArray() };
        var config = TurbocompressorNetworkBuilder.ApplySingleTurbo(l4,
            new("centrifugal", .00003, .001, 120000, 150000), compressor, turbine, intercooler, wastegate: wastegate);
        var point = MultiSimulator.Run(config).Points.Single();
        var rotor = point.Supercharging?.TurboShafts.Single();
        Console.WriteLine(FormattableString.Invariant($"L4-MAPPED rpm={rpm} status={point.Status} periodic={point.PeriodicError:G6} cycles={point.Cycles} shaft={rotor?.SpeedRpm:G8} residualW={rotor?.CycleMeanNetPowerW:G6} brakeW={point.Metrics?.BrakePowerW:G8} mass={point.Balance?.MassKg:E3} energy={point.Balance?.TotalEnergyJ:E3} steps={point.AcceptedSteps}/{point.RejectedSteps} evaluations={point.CellEvaluations} ms={point.ElapsedMilliseconds:F0} detail={point.Detail}"));
        foreach (var link in point.Supercharging?.Links ?? [])
        {
            Console.WriteLine(FormattableString.Invariant($"  {link.Kind} domain={link.DomainStatus} kg/s={link.AverageMassFlowKgPerS:G8} compressorJ={link.ShaftWorkJPerCycle:G8} turbineJ={link.TurbineShaftWorkJPerCycle:G8} heatJ={link.HeatIntoGasJPerCycle:G8} {link.Detail}"));
            if (link.EndOfCycle is { } sample)
                Console.WriteLine(FormattableString.Invariant($"    end: inletPa={sample.InletPressurePa:G8} outletPa={sample.OutletPressurePa:G8} inletK={sample.InletTemperatureK:G8} outletNodeK={sample.OutletTemperatureK:G8} correctedRpm={sample.CorrectedSpeedRpm:G8} correctedKg/s={sample.CorrectedMassFlowKgPerS:G8} ratio={sample.PressureRatio:G8} eta={sample.IsentropicEfficiency:G6} opening={sample.OpeningFraction:G6}"));
        }
        if (point.Cycle.Count > 0)
            foreach (var (id, _) in point.Cycle[0].NetworkNodes!)
                Console.WriteLine(FormattableString.Invariant($"  {id} Pa={point.Cycle.Average(s => s.NetworkNodes![id].PressurePa):G8} K={point.Cycle.Average(s => s.NetworkNodes![id].TemperatureK):G8}"));
        Require(point.Status == MultiStatus.Converged && point.Supercharging!.WorstDomainStatus == CompressorDomainStatus.Inside &&
            point.PeriodicError < 1e-5 && rotor is { SpeedRpm: > 0 and < 150000 } && Math.Abs(rotor.CycleMeanNetPowerW) < 1 &&
            point.Metrics is { BrakePowerW: > 0, CrankCompressorWorkJ: 0, TurboCompressorWorkJ: > 0, TurbineShaftWorkJ: > 0 } &&
            Math.Abs(point.Balance!.MassKg) < 2e-12 && Math.Abs(point.Balance.TotalEnergyJ) < 2e-6,
            $"L4 centrífugo a {rpm} rpm: periodicidad, dominio, potencia y conservación");
        var components = point.Supercharging!.Links;
        foreach (var kind in new[] { GasLinkComponentKind.CompressorCentrifugal, GasLinkComponentKind.Turbine })
            Require(components.Single(l => l.Kind == kind).EndOfCycle is
                { DomainStatus: CompressorDomainStatus.Inside, CorrectedSpeedRpm: > 0, CorrectedMassFlowKgPerS: > 0,
                  PressureRatio: > 1, IsentropicEfficiency: > 0 and <= 1 }, $"{kind}: punto operativo cubierto");
        Require(components.Single(l => l.Kind == GasLinkComponentKind.Wastegate).MassPerCycleKg > 0 &&
            components.Single(l => l.Kind == GasLinkComponentKind.Intercooler).HeatIntoGasJPerCycle < 0,
            "Wastegate con derivación activa e intercooler con extracción de calor");
    }
}

if (args is ["--mapped-turbo"])
{
    MappedTurboChecks();
    return;
}

if (args is ["--turbo-sensitivity", var motorName] && motorName is "L4" or "V8")
{
    bool banked = motorName == "V8";
    var layout = banked ? GeneralizedTemplates.Vee(8, 90) : GeneralizedTemplates.Inline(4);
    var grouping = banked ? GasGrouping.ByBank : GasGrouping.Common;
    var motor = GasTemplate(layout, grouping, grouping);
    motor = motor with { Cylinders = motor.Cylinders.Select(c => c with
        { Solver = c.Solver with { MaximumCycles = 200, PeriodicTolerance = 1e-5 } }).ToArray() };
    var compressor = new GasLinkComponent(GasLinkComponentKind.CompressorRoots)
        { DisplacementM3PerRev = .00008, EffectiveLeakageAreaM2 = 1e-5, MechanicalEfficiency = .95 };
    var turbine = new GasLinkComponent(GasLinkComponentKind.Turbine)
        { TurbineEffectiveAreaM2 = .0002, TurbineTotalToTotalEfficiency = .7 };
    var wastegate = new GasLinkComponent(GasLinkComponentKind.Wastegate)
        { OpeningMode = BypassOpeningMode.PressureProportional, GeometricAreaM2 = .0008,
          DischargeCoefficient = .75, TargetPressurePa = 150000, PressureGainPerPa = 1e-5 };
    var intercooler = new GasLinkComponent(GasLinkComponentKind.Intercooler)
        { Effectiveness = .75, CoolantTemperatureK = 300, FaceAreaM2 = .0028, PressureLossCoefficient = 1.5 };
    var shaft = new TurboShaftConfiguration("turbo-1", .00008, .001, 53000, 220000);
    GeneralizedFourStrokeConfiguration Build(TurboShaftConfiguration rotor, GasLinkComponent comp,
        GasLinkComponent expander, GasLinkComponent gate, GasLinkComponent cooler, int rpm = 4000)
    {
        var engine = motor with { Cylinders = motor.Cylinders.Select(c => c with { Speeds = new(rpm, rpm, 1) }).ToArray() };
        return banked ? TurbocompressorNetworkBuilder.ApplyGroupedTurbos(engine,
            [new(rotor, comp, expander, gate, cooler), new(rotor with { Id = "turbo-2" }, comp, expander, gate, cooler)])
            : TurbocompressorNetworkBuilder.ApplySingleTurbo(engine, rotor, comp, expander, cooler, wastegate: gate);
    }
    var scenarios = new (string Name, GeneralizedFourStrokeConfiguration Config)[]
    {
        ("atmosferico", motor),
        ("mecanico", SuperchargingNetworkBuilder.ApplyPreset(motor, new(SuperchargingPresetMode.Roots,
            compressor with { DriveRatio = 13 }, true, intercooler))),
        ("turbo-base", Build(shaft, compressor, turbine, wastegate, intercooler)),
        ("area-turbina-110pct", Build(shaft, compressor, turbine with { TurbineEffectiveAreaM2 = .00022 }, wastegate, intercooler)),
        ("cilindrada-compresor-110pct", Build(shaft, compressor with { DisplacementM3PerRev = .000088 }, turbine, wastegate, intercooler)),
        ("wastegate-umbral-140kPa", Build(shaft, compressor, turbine, wastegate with { TargetPressurePa = 140000 }, intercooler)),
        ("intercooler-efectividad-050", Build(shaft, compressor, turbine, wastegate, intercooler with { Effectiveness = .5 })),
        ("inercia-150pct", Build(shaft with { PolarInertiaKgM2 = .00012 }, compressor, turbine, wastegate, intercooler)),
        ("perdidas-200pct", Build(shaft with { BearingLossTorqueNm = .002 }, compressor, turbine, wastegate, intercooler)),
        ("rpm-4250", Build(shaft, compressor, turbine, wastegate, intercooler, 4250))
    };
    Console.WriteLine("motor,caso,rpm,estado,potencia_W,par_Nm,bsfc_g_kWh,p_adm_Pa,p_esc_Pa,t_adm_K,t_esc_K,rotor_rpm,residuo_eje_W,masa_residuo_kg,energia_residuo_J,error_periodico,ciclos,ms,pasos_aceptados,pasos_rechazados,evaluaciones_celda");
    foreach (var (label, config) in scenarios)
    {
        var point = MultiSimulator.Run(config).Points.Single();
        double? Mean(bool intake, Func<GasNodeSample, double> value)
        {
            var ids = config.PhysicalNetwork?.Nodes.Where(n => n.Kind == (intake ? GasNodeKind.Plenum : GasNodeKind.Collector)).Select(n => n.Id).ToArray();
            return ids is { Length: > 0 } && point.Cycle.FirstOrDefault()?.NetworkNodes is not null
                ? point.Cycle.Average(s => ids.Average(id => value(s.NetworkNodes![id]))) : null;
        }
        double? Pres(bool intake) => Mean(intake, n => n.PressurePa) ?? (point.Cycle.Count == 0 ? null : point.Cycle.Average(
            s => (intake ? s.IntakeByGroup : s.ExhaustByGroup).Values.Select(v => v.JunctionPa).DefaultIfEmpty(double.NaN).Average()));
        var rotors = point.Supercharging?.TurboShafts;
        var metrics = point.Metrics;
        double? bsfc = metrics is { BrakePowerW: > 0 } ? metrics.FuelKgPerCycle * point.Rpm / 120 * 3.6e9 / metrics.BrakePowerW : null;
        Console.WriteLine(FormattableString.Invariant($"{motorName},{label},{point.Rpm},{point.Status},{metrics?.BrakePowerW:G9},{metrics?.BrakeTorqueNm:G9},{bsfc:G9},{Pres(true):G9},{Pres(false):G9},{Mean(true, n => n.TemperatureK):G9},{Mean(false, n => n.TemperatureK):G9},{(rotors is { Count: > 0 } ? rotors.Average(s => s.SpeedRpm) : (double?)null):G9},{(rotors is { Count: > 0 } ? rotors.Max(s => Math.Abs(s.CycleMeanNetPowerW)) : (double?)null):G9},{point.Balance?.MassKg:E3},{point.Balance?.TotalEnergyJ:E3},{point.PeriodicError:G8},{point.Cycles},{point.ElapsedMilliseconds:F0},{point.AcceptedSteps},{point.RejectedSteps},{point.CellEvaluations}"));
        Require(point.Status == MultiStatus.Converged && Math.Abs(point.Balance!.TotalEnergyJ) < 2e-6,
            $"{motorName} {label}: periodicidad y conservación ({point.Detail})");
    }
    return;
}

if (args is ["--grouped-turbo"])
{
    foreach (var (label, layout, grouping) in new[]
    {
        ("V6", GeneralizedTemplates.Vee(6, 60), GasGrouping.ByBank),
        ("V8", GeneralizedTemplates.Vee(8, 90), GasGrouping.ByBank),
        ("V12", GeneralizedTemplates.Vee(12, 60), GasGrouping.ByBank),
        ("W12", GeneralizedTemplates.W12(), GasGrouping.ByRow),
        ("W16", GeneralizedTemplates.W16(), GasGrouping.ByRow)
    })
    {
        var motor = GasTemplate(layout, grouping, grouping);
        motor = motor with { Cylinders = motor.Cylinders.Select(c => c with
            { Solver = c.Solver with { MaximumCycles = 200, PeriodicTolerance = 1e-5 } }).ToArray() };
        var pairs = motor.Assignments.GroupBy(a => a.IntakeGroupId).Select((group, index) =>
        {
            int n = group.Count();
            double asymmetry = index % 2 == 0 ? 1 : .88;
            return new TurbochargerPair(new($"turbo-{index + 1}", .00002 * n, .00025 * n, 53000, 220000),
                new(GasLinkComponentKind.CompressorRoots) { DisplacementM3PerRev = .00002 * n / asymmetry,
                    EffectiveLeakageAreaM2 = 2.5e-6 * n, MechanicalEfficiency = .95 },
                new(GasLinkComponentKind.Turbine) { TurbineEffectiveAreaM2 = .00005 * n * asymmetry,
                    TurbineTotalToTotalEfficiency = .7 },
                new(GasLinkComponentKind.Wastegate) { OpeningMode = BypassOpeningMode.PressureProportional,
                    GeometricAreaM2 = .0002 * n, DischargeCoefficient = .75, TargetPressurePa = 150000, PressureGainPerPa = 1e-5 },
                new(GasLinkComponentKind.Intercooler) { Effectiveness = .75, CoolantTemperatureK = 300,
                    FaceAreaM2 = .0007 * n, PressureLossCoefficient = 1.5 });
        }).ToArray();
        var network = TurbocompressorNetworkBuilder.ApplyGroupedTurbos(motor, pairs);
        var pair = pairs[0];
        var edited = TurbocompressorNetworkBuilder.ReplaceTurbo(network,
            pair with { Shaft = pair.Shaft with { InitialSpeedRpm = 52000 } });
        Require(network.Cylinders.SequenceEqual(edited.Cylinders) && network.PhysicalNetwork!.Nodes.SequenceEqual(edited.PhysicalNetwork!.Nodes) &&
            edited.TurboShafts[1] == network.TurboShafts[1] && edited.PhysicalNetwork.Runners.SequenceEqual(network.PhysicalNetwork.Runners),
            $"{label}: sustitución del turbo conserva el resto del motor y de la red");
        long allocated = GC.GetTotalAllocatedBytes(true);
        var point = RunGeneralized(edited, label + " turbo por grupo");
        Console.WriteLine($"  managedAllocationBytes={GC.GetTotalAllocatedBytes(true) - allocated} peakWorkingSetBytes={System.Diagnostics.Process.GetCurrentProcess().PeakWorkingSet64}");
        var summary = point.Supercharging!;
        foreach (var shaft in summary.TurboShafts)
        {
            var turbo = summary.Links.Single(l => l.Kind == GasLinkComponentKind.Turbine && l.TurboShaftId == shaft.Id);
            Console.WriteLine(FormattableString.Invariant($"  {shaft.Id} speedRpm={shaft.SpeedRpm:G8} residualW={shaft.CycleMeanNetPowerW:G8} exhaustKg/s={turbo.AverageMassFlowKgPerS:G8}"));
        }
        Require(summary.WorstDomainStatus == CompressorDomainStatus.Inside && summary.TurboShafts.Count == pairs.Length &&
            summary.TurboShafts.Max(s => s.SpeedRpm) - summary.TurboShafts.Min(s => s.SpeedRpm) > 100 &&
            summary.TurboShafts.All(s => Math.Abs(s.CycleMeanNetPowerW) < 1) &&
            summary.Links.Count(l => l.Kind == GasLinkComponentKind.Intercooler && l.HeatIntoGasJPerCycle < 0) == pairs.Length,
            $"{label}: ejes independientes asimétricos, intercoolers y balance");
    }
    return;
}

if (args is ["--supercharging-engines"] or ["--supercharging-engines-full"])
{
    SuperchargingEngineChecks(args[0] == "--supercharging-engines-full");
    return;
}

if (args is ["--turbo-network"])
{
    TurboNetworkSmoke();
    return;
}

if (args is ["--supercharging"])
{
    SuperchargingChecks();
    return;
}

if (args is ["--benchmark-generalized-case", var benchmarkCountText] &&
    int.TryParse(benchmarkCountText, out int benchmarkCount) && benchmarkCount is 1 or 2 or 4 or 6 or 8 or 12 or 16)
{
    BenchmarkGeneralizedCase(benchmarkCount);
    return;
}
if (args is ["--benchmark-physical-network", var physicalCountText] &&
    int.TryParse(physicalCountText, out int physicalCount) && physicalCount is 4 or 8 or 12 or 16)
{
    BenchmarkGeneralizedCase(physicalCount, true);
    return;
}

if (args.Length > 0 && args[0] == "--physical-network")
{
    PhysicalNetworkChecks(args.Length > 1 ? args[1] : null);
    return;
}
if (args is ["--shared-case-final"] or ["--shared-case-sweep"])
{
    SharedCrankcaseAcceptance(args[0] == "--shared-case-sweep");
    return;
}
if (args is ["--physical-network-matrix"])
{
    PhysicalNetworkMatrix();
    return;
}

Require(FiringPhases.Inline(4).FiringOrder().SequenceEqual([1, 3, 4, 2]), "Orden 4 en línea");
Require(new FiringPhases(270).FiringOrder().SequenceEqual([1, 2]), "Encendido irregular");
Require(MultiSimulator.Wrap(-360) == 360 && MultiSimulator.Wrap(720) == 0, "Fase modular");
ManifoldChecks.Run();
if (args is ["--junction"]) return;

if (args is ["--benchmark", var countText] && int.TryParse(countText, out int count) && count is >= 1 and <= 4)
{
    var c = At(Math.Max(count, 2));
    var times = new double[3];
    var bytes = new long[3];
    for (int i = 0; i < times.Length; i++)
    {
        long before = GC.GetTotalAllocatedBytes(true);
        var clock = System.Diagnostics.Stopwatch.StartNew();
        if (count == 1) ReactiveSimulator.Simulate(c.Cylinder, 4000);
        else Require(MultiSimulator.Run(c).Points.Single().Status == MultiStatus.Converged, "Benchmark periódico");
        times[i] = clock.Elapsed.TotalMilliseconds;
        bytes[i] = GC.GetTotalAllocatedBytes(true) - before;
    }
    var process = System.Diagnostics.Process.GetCurrentProcess();
    Console.WriteLine(System.Text.Json.JsonSerializer.Serialize(new { count, times, bytes, process.PeakWorkingSet64,
        Environment.ProcessorCount, runtime = Environment.Version.ToString() }));
    return;
}

if (args is ["--generalized-mechanics"])
{
    GeneralizedMechanics();
    return;
}

if (args is ["--generalized-gas", ..])
{
    GeneralizedGas(args.Length > 1 ? args[1] : "all");
    return;
}

if (args is ["--generalized-2t", ..])
{
    Generalized2T(args.Length > 1 ? args[1] : "all");
    return;
}

if (args is ["--probe"])
{
    for (int i = 2; i <= 4; i++) Check(At(i));
    return;
}

if (args is ["--campaign"])
{
    var c = At(2);
    c = c with { Cylinder = c.Cylinder with { Solver = c.Cylinder.Solver with { MaximumCycles = 65 } } };
    var b = c with { Manifolds = c.Manifolds! with { Intake = c.Manifolds.Intake with { VolumeM3 = .0036 } } };
    var ai = MultiSimulator.Run(c);
    var bi = MultiSimulator.Run(b);
    var v = MultiComparison.Verify(ai, bi, 4000).Single();
    Console.WriteLine($"A/B {v.Verdict}; band={v.ObservedBandW:G9}; raw={v.PowerDifferenceW:G9}");
    foreach (var l in v.Levels) Console.WriteLine(System.Text.Json.JsonSerializer.Serialize(l));
    Require(v.Verdict == StudyVerdict.Superior && v.ObservedBandW < v.Levels[^1].Advantage, "A/B a tres resoluciones");
    var timeOnly = c with { Cylinder = c.Cylinder with { Solver = c.Cylinder.Solver with { MaximumStepDeg = .125 } } };
    var loopOnly = c with { Cylinder = c.Cylinder with { Solver = c.Cylinder.Solver with { PeriodicTolerance = .000025 } } };
    var finerTime = Check(timeOnly, false);
    var stricter = Check(loopOnly, false);
    Console.WriteLine($"TIME deltaW={finerTime.Metrics!.NetWorkJ - ai.Points[0].Metrics!.NetWorkJ:G9} J; PERIODIC deltaW={stricter.Metrics!.NetWorkJ - ai.Points[0].Metrics!.NetWorkJ:G9} J");
    for (int n = 2; n <= 4; n++)
    {
        var ex = MultiConfiguration.Example(n);
        foreach (int rpm in ex.Cylinder.Speeds.Values())
            Check(ex with { Cylinder = ex.Cylinder with { Speeds = new(rpm, rpm, 1) } }, false);
    }
    return;
}

var configuration = At(2, false);
var timer = System.Diagnostics.Stopwatch.StartNew();
var mono = ReactiveSimulator.Simulate(configuration.Cylinder, 4000);
Console.WriteLine($"N=1,ms={timer.Elapsed.TotalMilliseconds:F0},P={mono.BrakePowerW:G9},W={mono.NetWorkJ:G9}");
var isolated = Check(configuration);
foreach (var c in isolated.Cylinders)
    Require(Math.Abs(c.NetWorkJ / mono.NetWorkJ - 1) < .002 &&
        Math.Abs(c.BrakePowerW / mono.BrakePowerW - 1) < .002, "Límite independiente frente al 4T de referencia");
Require(Math.Abs(isolated.Metrics!.BrakeTorqueNm / (mono.BrakeTorqueNm * 2) - 1) < .002, "Par independiente");

var shared = Check(At(2));
Require(Math.Abs(shared.Metrics!.NetWorkJ - isolated.Metrics.NetWorkJ) > 1, "Acoplamiento cambia el llenado y el trabajo");
Require(shared.Cycle.Max(s => s.IntakeJunctionPa) - shared.Cycle.Min(s => s.IntakeJunctionPa) > 100 &&
    shared.Cycle.Max(s => s.ExhaustJunctionPa) - shared.Cycle.Min(s => s.ExhaustJunctionPa) > 100, "Pulsaciones en ambas uniones");
Require(shared.Cylinders.Any(c => c.Trace.Any(s => s.IntakeFlowKgPerS < 0)), "Flujo de retorno calculado");
Check(At(3));
Check(At(4));
for (int n = 3; n <= 4; n++)
{
    var disconnected = Check(At(n, false), false);
    Require(Math.Abs(disconnected.Metrics!.NetWorkJ / (n * mono.NetWorkJ) - 1) < .002, "Límite aislado 3/4");
}
var asymmetric = Check(At(2) with { Phases = new(340) });
Require(Math.Abs(asymmetric.Cylinders[0].NetWorkJ - asymmetric.Cylinders[1].NetWorkJ) > .01 &&
    asymmetric.Cylinders[1].FiringOffsetDeg == 340, "Encendido irregular y combustión a través del corte global");
var study = new MultiStudy(new(At(2), [new(StudyParameter.IntakeLength, 380, 400, 20),
    new(StudyParameter.Spark, 19, 20, 1)], new(ObjectiveKind.PeakPower)));
var serial = study.Run();
var parallel = study.Run(2);
Require(serial.ExecutedCurves == 4 && parallel.ExecutedCurves == 4 &&
    serial.Evaluations.All(r => r.Status == StudyStatus.Completed) &&
    serial.Evaluations.SelectMany(r => r.Points).SequenceEqual(parallel.Evaluations.SelectMany(r => r.Points)) &&
    study.Definition.Base.Cylinder.Ducts!.Intake.LengthM == .38 && StudyRunner.Rank(study.Definition.Objective, serial.Evaluations).Count == 4,
    "Estudio físico factorial determinista, deduplicado y sin modificar A");
Console.WriteLine($"ESTUDIO casos={serial.Evaluations.Count}; ms1={serial.Milliseconds:F0}; ms2={parallel.Milliseconds:F0}");
Require(study.Run(cancellation: new CancellationToken(true)) is { Cancelled: true, ExecutedCurves: 0 }, "Cancelación de estudio");
// 1.4: las fases duplicadas (encendido simultáneo) son físicamente válidas y
// se admiten; su resolución acoplada se verifica en el modo --generalized.
(At(3) with { Phases = new(240, 240) }).Validate();
var shortRun = At(2);
shortRun = shortRun with { Cylinder = shortRun.Cylinder with { Solver = shortRun.Cylinder.Solver with { MaximumCycles = 3 } } };
Require(MultiSimulator.Run(shortRun).Points.Single() is { Status: MultiStatus.NotPeriodic, Metrics: null }, "No convergencia sin potencia aparente");
try { MultiSimulator.Run(shortRun, new CancellationToken(true)); throw new Exception("Cancelación ignorada"); }
catch (OperationCanceledException) { }
Console.WriteLine("PASS fases, límite monocilíndrico, 2–4 cilindros, conservación, periodicidad, no convergencia y cancelación.");
