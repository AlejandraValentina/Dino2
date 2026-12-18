using Dino2.Core.FourStroke;
using Dino2.Core.GasDynamics;
using Dino2.Core.Multicylinder;
using Dino2.Core.TwoStroke;
using Dino2.Core.Combustion;

/// <summary>Comprobaciones Dino2 1.3: powervalve, escapes avanzados, boost, arquitectura, entrainment, knock, barrido geométrico y biblioteca Cd.</summary>
public static class Stage13Checks
{
    private static void Assert(bool c, string m) { if (!c) throw new Exception(m); }
    private static void Near(double a, double e, double tol, string m) =>
        Assert(double.IsFinite(a) && Math.Abs(a - e) <= tol, $"{m}: {a:R} != {e:R} (tol {tol:R})");
    private static void Reject(Action operation, string m)
    {
        try { operation(); }
        catch (Exception e) when (e is ArgumentException or ModelDomainException or InvalidOperationException) { return; }
        throw new Exception("Debe rechazarse: " + m);
    }

    private static readonly CylinderGeometry G54 = new(0.054, 0.0545, 0.110, 14);
    private static readonly PistonPort ExhaustPort = new(0.031, 0.022, 0.036, 0.0008, 0.74);

    private static TwoStrokeConfiguration FastBase() =>
        TwoStrokeConfiguration.RecoveryExample with
        {
            Speeds = new(5000, 5000, 1000),
            Expansion = TwoStrokeConfiguration.RecoveryExample.Expansion with { Cells = 24 }
        };

    public static void Register(Action<string, Action> check)
    {
        check("1.7 entrainment components: confined sphere geometry and conservative two-step burn-up", () =>
        {
            const double r = .01;
            var large = new CylindricalChamber(.1, .1);
            var full = ConfinedFlameGeometry.Evaluate(large, new SphericalFlame(0, 0, .05, r), 128);
            Near(full.FrontAreaM2, 4 * Math.PI * r * r, 2e-7, "full sphere area");
            Near(full.SweptVolumeM3, 4 * Math.PI * r * r * r / 3, 2e-7, "full sphere volume");
            var half = ConfinedFlameGeometry.Evaluate(large, new SphericalFlame(0, 0, 0, r), 128);
            Near(half.FrontAreaM2, 2 * Math.PI * r * r, 2e-7, "hemisphere area at piston plane");
            Near(half.SweptVolumeM3, 2 * Math.PI * r * r * r / 3, 2e-7, "hemisphere volume at piston plane");
            var clippedChamber = new CylindricalChamber(.01, .1);
            var clippedFlame = new SphericalFlame(0, 0, .05, r);
            var sideClipped = ConfinedFlameGeometry.Evaluate(clippedChamber, clippedFlame, 64);
            var refined = ConfinedFlameGeometry.Evaluate(clippedChamber, clippedFlame, 256);
            var reference = ConfinedFlameGeometry.Evaluate(clippedChamber, clippedFlame, 2048);
            Assert(sideClipped.FrontAreaM2 > 0 && sideClipped.FrontAreaM2 < full.FrontAreaM2,
                "bore clipping retains only the in-chamber flame surface");
            Assert(Math.Abs(refined.FrontAreaM2 - reference.FrontAreaM2) <
                    Math.Abs(sideClipped.FrontAreaM2 - reference.FrontAreaM2) &&
                Math.Abs(refined.SweptVolumeM3 - reference.SweptVolumeM3) <
                    Math.Abs(sideClipped.SweptVolumeM3 - reference.SweptVolumeM3),
                "geometric integral converges toward a separately refined reference");
            var offset = ConfinedFlameGeometry.Evaluate(large, new(.045, 0, .05, r), 128);
            Assert(offset.SweptVolumeM3 < full.SweptVolumeM3, "off-center flame is clipped by the bore");

            const double total = .01, rate = .002, tau = .25, dt = .5;
            var state = new EntrainmentMassState(total, 0, 0).Advance(dt, rate, tau);
            double expectedEntrained = rate * dt;
            double expectedBurned = rate * (dt - tau * (1 - Math.Exp(-dt / tau)));
            Near(state.EntrainedKg, expectedEntrained, 1e-14, "constant entrainment mass");
            Near(state.BurnedKg, expectedBurned, 1e-14, "exact first-order burn-up");
            var exhausted = new EntrainmentMassState(.001, .0009, .0002).Advance(1, .001, .1);
            Assert(exhausted.EntrainedKg == exhausted.AvailableKg && exhausted.BurnedKg <= exhausted.EntrainedKg &&
                exhausted.BurnedKg > .00099 && exhausted.PendingBurnKg >= 0,
                "available mixture exhausts monotonically without instant conversion");
        });

        check("1.3 powervalve: ley por régimen, ventana efectiva y CR atrapada", () =>
        {
            var valve = new Powervalve(4000, 8000, 0.45);
            Near(valve.OpenFraction(3000), 0, 0, "cerrada bajo el umbral");
            Near(valve.OpenFraction(6000), .5, 1e-12, "intermedia lineal");
            Near(valve.OpenFraction(9000), 1, 0, "abierta sobre el umbral");
            var (roofClosed, heightClosed) = valve.EffectiveWindow(ExhaustPort, 3000);
            Near(roofClosed, ExhaustPort.RoofM + .45 * ExhaustPort.HeightM, 1e-15, "techo desplazado cerrada");
            Near(roofClosed + heightClosed, ExhaustPort.RoofM + ExhaustPort.HeightM, 1e-15, "borde inferior invariante (RoofShift)");
            var (roofOpen, heightOpen) = valve.EffectiveWindow(ExhaustPort, 9000);
            Near(roofOpen, ExhaustPort.RoofM, 0, "techo abierto = nominal");
            Near(heightOpen, ExhaustPort.HeightM, 0, "altura abierta = nominal");
            var scale = new Powervalve(4000, 8000, 0.4, PowervalveMode.HeightScale);
            var (roofS, heightS) = scale.EffectiveWindow(ExhaustPort, 0);
            Near(roofS, ExhaustPort.RoofM, 0, "HeightScale no desplaza el techo");
            Near(heightS, .4 * ExhaustPort.HeightM, 1e-15, "HeightScale altura cerrada");
            // CR atrapada: cerrada (RoofShift) cierra antes en la carrera ascendente -> mayor CR atrapada.
            var config = FastBase() with { Powervalve = valve };
            Assert(config.TrappedCompressionRatioAt(3000) > config.TrappedCompressionRatioAt(9000),
                "La CR atrapada cerrada debe superar la abierta (RoofShift)");
            Near(config.TrappedCompressionRatioAt(9000), config.TrappedCompressionRatio, 1e-12,
                "Abierta por completo la CR coincide con la nominal");
            Reject(() => new Powervalve(8000, 4000, .4).Validate(), "umbrales invertidos");
            Reject(() => new Powervalve(4000, 8000, 1.0).Validate(), "fracción cerrada 1");
            Assert(config.ConfigurationNotices().Any(n => n.Contains("Powervalve")), "Aviso de powervalve ausente");
        });

        check("1.3 architecture: V4 candidates reproduce the independent balance script (corrected normalization)", () =>
        {
            // Script V4 (viabilidad.py): r·ω² a 12000 rpm con r=27,25 mm = 43021 N/kg.
            double amp = .02725 * Math.Pow(12000 * 2 * Math.PI / 60, 2);
            Near(amp, 43031.5, 1, "amplitud primaria por kg (script V4: 43,0 kN/kg redondeado)");
            var candidateA = MulticylinderArchitecture.Vee(2, 90, [0, 90], sharedPins: true, reciprocatingMassKg: 1);
            var balanceA = candidateA.Sweep(G54, 12000);
            Near(balanceA.PrimaryMaxN, 60856, .03 * 60856, "A primaria (script 60856)");
            Assert(balanceA.SecondaryRelativeToSingleCylinder < .02,
                $"A secundaria ≈0 (obtenida {balanceA.SecondaryRelativeToSingleCylinder:0.000}×)");
            // Normalización corregida: el informe V4 llamaba a 60856 «0,71× un cilindro» usando
            // 2·r·ω² como unidad; relativo a un cilindro (r·ω²) es √2≈1,414.
            Assert(balanceA.PrimaryRelativeToSingleCylinder is > 1.38 and < 1.45,
                $"A relativa a un cilindro debe ser ≈√2 (obtenida {balanceA.PrimaryRelativeToSingleCylinder:0.000})");
            Assert(balanceA.FiringIntervalsDeg.Order().SequenceEqual(new double[] { 0, 90, 90, 180 }),
                "A intervalos 180-90-0-90");
            // 1.4: los encendidos simultáneos (intervalo 0°) ya son representables
            // como fases duplicadas y los resuelve el integrador acoplado.
            Assert(candidateA.FiringPhases2T().Values().SequenceEqual(new double[] { 0, 90, 270, 0 }),
                "A fases 2T con simultaneidad conservada (1.4)");
            // Orden del constructor (bancadas alternadas -45/+45): el conjunto de pares
            // (δ,φ) {(45,45),(-45,225),(45,135),(-45,135)} del script V4 se escribe aquí
            // como fases [225,45,135,135] en ese orden.
            var candidateB = MulticylinderArchitecture.Vee(2, 90, [225, 45, 135, 135], sharedPins: false, reciprocatingMassKg: 1);
            var balanceB = candidateB.Sweep(G54, 12000);
            Near(balanceB.PrimaryMaxN, 86063, .03 * 86063, "B primaria (script 86063)");
            Assert(balanceB.PrimaryRelativeToSingleCylinder is > 1.9 and < 2.1,
                $"B relativa a un cilindro ≈2 (obtenida {balanceB.PrimaryRelativeToSingleCylinder:0.000})");
            Assert(balanceB.FiringIntervalsDeg.All(i => Math.Abs(i - 90) < 1e-9), "B encendido regular 90°");
            var inline = new MulticylinderArchitecture(CrankLayout.Inline, 0,
                [new(0, 0, 0, 1), new(0, 180, .06, 1), new(0, 180, .12, 1), new(0, 0, .18, 1)]);
            var balanceInline = inline.Sweep(G54, 12000);
            Assert(balanceInline.PrimaryMaxN < .02 * amp, "inline-4 plano: primaria cancelada");
            Near(balanceInline.SecondaryMaxN, 42636, .08 * 42636, "inline-4 secundaria (script 42636)");
            // 1.4 corrección documentada: el preset 1.3 "Boxer" compartía la fase
            // entre lados enfrentados (cinemática de V180, primaria ≈2×). Un
            // bóxer verdadero usa pines independientes desfasados 180°: la pareja
            // se cancela en primaria y secundaria. El valor ≈2× se conserva y se
            // verifica bajo su nombre correcto (V de 180° con pin compartido).
            var boxer = MulticylinderArchitecture.Boxer(1, [0], reciprocatingMassKg: 1);
            var balanceBoxer = boxer.Sweep(G54, 12000);
            Assert(balanceBoxer.PrimaryRelativeToSingleCylinder < .02,
                $"bóxer verdadero twin: primaria cancelada (obtenida {balanceBoxer.PrimaryRelativeToSingleCylinder:0.000})");
            Assert(balanceBoxer.SecondaryRelativeToSingleCylinder < .02, "bóxer verdadero twin: secundaria cancelada");
            var flatV = MulticylinderArchitecture.Vee(1, 180, [0], sharedPins: true, reciprocatingMassKg: 1);
            var balanceFlatV = flatV.Sweep(G54, 12000);
            Assert(balanceFlatV.PrimaryRelativeToSingleCylinder is > 1.9 and < 2.1,
                $"V180 con pin compartido: primaria ≈2× (obtenida {balanceFlatV.PrimaryRelativeToSingleCylinder:0.000})");
            var even = MulticylinderArchitecture.InlineEvenFiring2T(4, .25);
            Assert(even.FiringPhases2T().Values().SequenceEqual(new double[] { 0, 270, 180, 90 }) ||
                   even.FiringEventsDeg().Order().SequenceEqual(new double[] { 0, 90, 180, 270 }),
                "inline 2T uniforme: eventos cada 90°");
            // Par de gas conjugado: F·ds/dψ con signo y magnitud slider-crank.
            var single = new MulticylinderArchitecture(CrankLayout.Inline, 0, [new(0, 0, 0, .25), new(0, 180, .06, .25)]);
            var state = single.At(G54, 90, 6000, [θ => 1000, θ => 0])[0];
            Assert(state.GasTorqueNm > 1000 * .020 && state.GasTorqueNm < 1000 * .035,
                $"par de gas en 90° fuera de banda slider-crank: {state.GasTorqueNm}");
            Near(state.TravelFromTdcM, DesignTravel(90), 1e-12, "recorrido a 90°");
        });

        check("1.3 entrainment: quasi-dimensional burn, phases and turbulence effect", () =>
        {
            var options = new TwoStrokeEntrainmentCombustion(1.5);
            var estimate = EntrainmentBurn2T.Estimate(G54, 8000, 330, 580, 1.1e6, 1, .08, 3.2e-4, 287, 1.33,
                options, endAngleDeg: 440);
            Assert(estimate.BurnedFractionByAngle.Count > 2, "trayectoria en el dominio");
            Assert(estimate.BurnedFractionByAngle.Zip(estimate.BurnedFractionByAngle.Skip(1)).All(p => p.Second >= p.First),
                "fracción quemada monótona");
            Assert(estimate.BurnedFractionByAngle.Zip(estimate.EntrainedFractionByAngle).All(
                p => p.First >= 0 && p.First <= p.Second && p.Second <= 1), "0 ≤ Mb ≤ Me ≤ M");
            Assert(estimate.BurnedFractionAtLastAngle > 0 && estimate.BurnedFractionAtLastAngle < 1 &&
                double.IsNaN(estimate.EquivalentWiebeDurationDeg) && estimate.LastAngleDeg <= 440,
                "fracción remanente representada y sin conversión a Wiebe");
            var laminar = EntrainmentBurn2T.Estimate(G54, 8000, 330, 580, 1.1e6, 1, .08, 3.2e-4, 287, 1.33,
                new TwoStrokeEntrainmentCombustion(0), endAngleDeg: 440);
            Assert(estimate.BurnedFractionByAngle[2] > laminar.BurnedFractionByAngle[2], "efecto de turbulencia a igual instante");
            var outside = EntrainmentBurn2T.Estimate(G54, 8000, 340, 880, 1.8e6, 1.05, .18, 3.2e-4, 287, 1.33, options);
            Assert(!outside.WithinPracticalRange && outside.BurnedFractionAtLastAngle == 0, "correlación fuera de dominio sin extrapolar");
        });

        check("1.3 knock: Douaud-Eyzat delay anchors and Livengood-Wu integral", () =>
        {
            double tau = KnockRisk2T.IgnitionDelaySeconds(20e5, 900, 95);
            Assert(tau is > .0055 and < .0075, $"τ(20 bar, 900 K, ON95) ancla ≈6,4 ms, obtenida {tau*1000:0.00} ms");
            double tauHot = KnockRisk2T.IgnitionDelaySeconds(20e5, 1100, 95);
            Assert(tauHot < tau, "τ decrece con T");
            double tauOn100 = KnockRisk2T.IgnitionDelaySeconds(20e5, 900, 100);
            Assert(tauOn100 > tau, "τ crece con el octanaje declarado");
            var mild = Enumerable.Range(0, 61).Select(i => (i * 1.0, 20e5, 900.0)).ToArray();
            var mildEstimate = KnockRisk2T.Integrate(mild, 6000, 95);
            Assert(mildEstimate.Integral < 1 && mildEstimate.OnsetAngleDeg is null, "historia suave sin onset");
            var hot = Enumerable.Range(0, 121).Select(i => (i * 1.0, 20e5, 1100.0)).ToArray();
            var hotEstimate = KnockRisk2T.Integrate(hot, 6000, 95);
            Assert(hotEstimate.Integral > 1 && hotEstimate.OnsetAngleDeg is > 0 and < 120,
                $"historia caliente con onset (I={hotEstimate.Integral:0.00})");
            var on90 = KnockRisk2T.Integrate(hot, 6000, 90);
            Assert(on90.Integral > hotEstimate.Integral, "ON menor -> integral mayor (riesgo)");
            Reject(() => new TwoStrokeKnockOptions(40).Validate(), "ON fuera de la correlación");
        });

        check("1.3 geometric scavenging: jet access bounds and SEv curve", () =>
        {
            Near(GeometricScavenging2T.JetAccess(.1, 90, .002, 40, 50, 1.2), 0, 1e-15, "chorro perpendicular: acceso cero");
            double far = GeometricScavenging2T.JetAccess(.05, 0, .01, 40, 50, 1.2);
            Assert(far is >= 0 and <= 1, "acceso acotado [0,1]");
            var jets = new[]
            {
                new ScavengingJetInput(15, .045, .5, 20, 10),
                new ScavengingJetInput(-15, .045, .5, 20, -10)
            };
            double exhaustMid = ExhaustPort.RoofM + ExhaustPort.HeightM / 2;
            var (access, direct) = GeometricScavenging2T.Aggregate(G54, ExhaustPort, jets, .0015, 35, 4000, 1.1);
            Assert(access is > 0 and <= 1, $"acceso de desplazamiento en rango ({access})");
            Assert(direct >= 0 && direct <= access, "cortocircuito directo acotado por el acceso");
            var curve = GeometricScavenging2T.ScavengingEfficiencyCurve(access, direct, 1.8);
            Assert(curve.Zip(curve.Skip(1)).All(p => p.Second.Se >= p.First.Se - 1e-12), "SEv monótona");
            Assert(curve.All(p => p.Se <= Math.Min(1, p.Sr) + 1e-12), "SEv ≤ min(1,SR)");
            var profile = GeometricScavenging2T.BuildProfile("geom-test", G54, ExhaustPort, jets, .0015, 35, 4000, 1.1);
            Assert(profile.MaximumSr == curve[^1].Sr, "perfil con dominio completo");
            _ = exhaustMid;
        });

        check("1.3 Cd library: declared domains, no silent extrapolation", () =>
        {
            var map = CdLibrary.ExhaustScalarAssumption(.74);
            Near(map.Evaluate(.5, .8), .74, 0, "Cd constante dentro del dominio");
            Assert(map.Metadata.Source.Contains("Hipótesis declarada"), "fuente/declaración trazable");
            Assert(map.Metadata.DataKind == "Assumption", "clase de dato declarada");
            Assert(map.SupportsPortContract("port_open_area"), "contrato ports-v4 de lumbrera");
            Reject(() => map.Evaluate(1.2, .8), "apertura fuera del dominio debe rechazarse");
            Reject(() => map.Evaluate(.5, .01), "presión fuera del dominio debe rechazarse");
            var grid = new[]
            {
                new DischargeMapPoint(0, .4, .55), new DischargeMapPoint(0, 1, .62),
                new DischargeMapPoint(1, .4, .70), new DischargeMapPoint(1, 1, .78)
            };
            var measured = CdLibrary.FromMeasuredGrid("forward", "banco de flujo sintético de verificación", "Measured", grid);
            Near(measured.Evaluate(.5, .7), (0.55 + .62 + .70 + .78) / 4, 1e-12, "bilineal en el centro (rectángulo)");
            Reject(() => map.Evaluate(.5, 1.2), "presión >1 rechazada");
        });

        check("1.3 solver powervalve: closed valve changes the cycle, fully open reproduces baseline", () =>
        {
            var baseline = TwoStrokeSimulator.Simulate(FastBase(), 5000);
            var valve = new Powervalve(4000, 8000, 0.45);
            var withValve = TwoStrokeSimulator.Simulate(FastBase() with { Powervalve = valve }, 5000);
            Assert(Math.Abs(withValve.ShaftPowerW - baseline.ShaftPowerW) > .01 * Math.Abs(baseline.ShaftPowerW),
                $"válvula intermedia debe cambiar la potencia (base {baseline.ShaftPowerW:0}, válvula {withValve.ShaftPowerW:0})");
            Near(withValve.Balance.EnergyJ, 0, 1e-5, "cierre de energía con powervalve");
            var openValve = TwoStrokeSimulator.Simulate(FastBase() with { Powervalve = valve }, 8500);
            var openBaseline = TwoStrokeSimulator.Simulate(FastBase(), 8500);
            Near(openValve.ShaftPowerW, openBaseline.ShaftPowerW, 1e-6 * Math.Abs(openBaseline.ShaftPowerW),
                "válvula abierta por completo reproduce el caso fijo");
        });

        check("1.3 solver advanced exhaust: direct auxiliary and 1D branch conserve and deliver", () =>
        {
            var direct = FastBase() with
            {
                AdvancedExhaust = new AdvancedExhaust(.0012,
                    [new("aux-der", new PistonPort(.034, .016, .020, .0003, .72))])
            };
            var point = TwoStrokeSimulator.Simulate(direct, 5000);
            Assert(point.ExhaustBranchMassKg is { Count: 2 }, "masas por rama principal+auxiliar");
            Assert(point.ExhaustBranchMassKg![1] > 0, "el auxiliar directo entrega masa al colector");
            Assert(point.ExhaustBranchMassKg[0] > 0, "el principal entrega masa al colector");
            Near(point.Balance.EnergyJ, 0, 1e-5, "cierre de energía (auxiliar directo)");
            Near(point.Balance.MassKg, 0, 1e-9, "cierre de masa (auxiliar directo)");
            Assert(point.Trace.Any(s => s.ExhaustBranches is { Count: 2 }), "muestras por rama en la traza");
            var branched = FastBase() with
            {
                AdvancedExhaust = new AdvancedExhaust(.0012,
                    [new("aux-der", new PistonPort(.034, .016, .020, .0003, .72), new DuctGeometry(.12, .030, .030, 12))])
            };
            var point2 = TwoStrokeSimulator.Simulate(branched, 5000);
            Assert(point2.ExhaustBranchMassKg![1] > 0, "la rama 1D del auxiliar entrega al colector");
            Near(point2.Balance.EnergyJ, 0, 1e-5, "cierre de energía (rama 1D)");
            Near(point2.Balance.MassKg, 0, 1e-9, "cierre de masa (rama 1D)");
        });

        check("1.3 solver JetReach multicara: extracción orientada por chorro con transfers 1D", () =>
        {
            var withJets = FastBase() with
            {
                Blair1990Scavenging = Blair1990ScavengingProfile.Yamaha6,
                BlairExtraction = new BlairZoneExtraction(ByVolume: false, JetReach: new BlairJetReach(.09, 40, 3)),
                IndependentTransfers = new TransferDuctSet([
                    new(new DuctGeometry(.15, .08, .08, 10), .5) { Jet = new TransferJetGeometry("A", 320, 35, 15) },
                    new(new DuctGeometry(.19, .07, .07, 12), .5) { Jet = new TransferJetGeometry("B", 40, 35, -15) }])
            };
            var point = TwoStrokeSimulator.Simulate(withJets, 5000);
            Near(point.Balance.EnergyJ, 0, 1e-5, "cierre de energía JetReach multicara");
            Near(point.Balance.MassKg, 0, 1e-9, "cierre de masa JetReach multicara");
            Assert(point.Trace.Any(s => s.BlairBypassKgPerS is > 0), "cortocircuito Blair presente en la traza");
            var byVolume = withJets with { BlairExtraction = new BlairZoneExtraction(ByVolume: true) };
            var pointVolume = TwoStrokeSimulator.Simulate(byVolume, 5000);
            Assert(Math.Abs(point.ShaftPowerW - pointVolume.ShaftPowerW) > 0 ||
                   point.Trace.Any(s => s.BlairScavengeRatio is > 0),
                "la extracción orientada debe ejecutarse (acceso por chorro)");
        });

        check("1.3 solver boost + knock + entrainment: periodic, conservative, diagnostic", () =>
        {
            var boosted = FastBase() with
            {
                BoostPorts = [new("boost", new PistonPort(.048, .004, .030, .0002, .70))]
            };
            var pointBoost = TwoStrokeSimulator.Simulate(boosted, 5000);
            Assert(pointBoost.BoostFreshMassKg is > 0, "el boost entrega carga fresca");
            Near(pointBoost.Balance.EnergyJ, 0, 1e-5, "cierre de energía con boost");
            Near(pointBoost.Balance.MassKg, 0, 1e-9, "cierre de masa con boost");
            var knock95 = TwoStrokeSimulator.Simulate(FastBase() with { Knock = new TwoStrokeKnockOptions(95) }, 5000);
            Assert(knock95.KnockIntegral is >= 0 and < 10, $"integral de knock finita ({knock95.KnockIntegral})");
            var knock90 = TwoStrokeSimulator.Simulate(FastBase() with { Knock = new TwoStrokeKnockOptions(90) }, 5000);
            Assert(knock90.KnockIntegral > knock95.KnockIntegral, "ON 90 arriesga más que ON 95 en la correlación");
            Reject(() => TwoStrokeSimulator.Simulate(FastBase() with
            { EntrainmentCombustion = new TwoStrokeEntrainmentCombustion(1.5) }, 5000),
                "el proyecto entrainment se conserva pero no predice un ciclo");
        });
    }

    private static double DesignTravel(double angleDeg)
    {
        double th = angleDeg * Math.PI / 180, r = G54.StrokeM / 2, sin = Math.Sin(th);
        return r * (1 - Math.Cos(th)) + G54.RodLengthM - Math.Sqrt(G54.RodLengthM * G54.RodLengthM - r * r * sin * sin);
    }
}
