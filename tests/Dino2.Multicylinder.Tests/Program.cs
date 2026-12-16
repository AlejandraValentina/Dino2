using System.Globalization;
using Dino2.Core.FourStroke;
using Dino2.Core.GasDynamics;
using Dino2.Core.Multicylinder;
using Dino2.Core.Thermochemistry;
using Dino2.Core.Studies;
using Dino2.Core.TwoStroke;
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

static void BenchmarkGeneralizedCase(int count)
{
    int rpm = 4000;
    var prototype = At(2, false).Cylinder with { Speeds = new(rpm, rpm, 1) };
    string architectureName;
    int cycles, states, cells;
    long accepted, rejected;
    long cellEvaluations;
    double periodicity, massResidual, speciesResidual, energyResidual, solverElapsedMs;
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
        var point = MultiSimulator.Run(config).Points.Single();
        if (point.Status != MultiStatus.Converged || point.Metrics is null)
            throw new InvalidOperationException($"Benchmark {architectureName} failed to converge: {point.Detail}");
        cycles = point.Cycles;
        states = point.Cycle.Count + point.Cylinders.Sum(c => c.Trace.Count);
        cells = config.Cylinders.Sum(c => c.Ducts!.Intake.Cells + c.Ducts.Exhaust.Cells) +
            config.IntakeGroups.Sum(g => g.Side.Trunk.Cells) + config.ExhaustGroups.Sum(g => g.Side.Trunk.Cells);
        accepted = point.AcceptedSteps; rejected = point.RejectedSteps;
        cellEvaluations = point.CellEvaluations; periodicity = point.PeriodicError;
        massResidual = point.Balance?.MassKg ?? double.NaN;
        speciesResidual = point.Balance is { } b ? Math.Max(b.MaximumElementKg, b.MaximumInterfaceSpeciesResidualKg) : double.NaN;
        energyResidual = point.Balance?.TotalEnergyJ ?? double.NaN;
        solverElapsedMs = point.ElapsedMilliseconds; status = point.Status.ToString();
    }
    process.Refresh();
    long allocated = GC.GetTotalAllocatedBytes(true) - allocatedBefore;
    var row = new
    {
        cylinders = count, architecture = architectureName, rpm, trial = Environment.GetEnvironmentVariable("DINO2_BENCHMARK_TRIAL") ?? "1",
        cycles, elapsedMs = solverElapsedMs, peakWorkingSetBytes = process.PeakWorkingSet64,
        allocatedBytes = allocated, sampleStates = states, oneDCells = cells, acceptedSteps = accepted,
        rejectedSteps = rejected, cellEvaluations, periodicityError = periodicity,
        massResidualKg = massResidual, speciesResidualKg = speciesResidual, energyResidualJ = energyResidual, status
    };
    Console.WriteLine(System.Text.Json.JsonSerializer.Serialize(row));
}

if (args is ["--benchmark-generalized-case", var benchmarkCountText] &&
    int.TryParse(benchmarkCountText, out int benchmarkCount) && benchmarkCount is 1 or 2 or 4 or 6 or 8 or 12 or 16)
{
    BenchmarkGeneralizedCase(benchmarkCount);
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
