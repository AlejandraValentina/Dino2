using System.Text.Json;
using System.Globalization;
using Dino2.Core.DesignTools;
using Dino2.Core.FourStroke;
using Dino2.Core.TwoStroke;

/// <summary>Comprobaciones de las herramientas de diseño 1.1 (Core, sin solver).</summary>
public static class DesignToolsChecks
{
    private static void Assert(bool c, string m) { if (!c) throw new Exception(m); }
    private static void Near(double a, double e, double tol, string m) =>
        Assert(Math.Abs(a - e) <= tol, $"{m}: {a:R} != {e:R} (tol {tol:R})");

    // Geometría de demostración del encargo: 54 x 54,5 mm, biela 110 mm.
    private static readonly CylinderGeometry G = new(0.054, 0.0545, 0.110, 14);
    private static readonly PortDesign Escape = new("Escape principal", PortKind.ExhaustMain,
        0.027, 0.0274, 0.046, CenterAngleDeg: 90, CornerRadiusM: 0.002, ThroatM2: 0.0012, Cd: 0.74);
    private static readonly PortDesign Transfer = new("Transfer principal", PortKind.TransferMain,
        0.044, 0.0104, 0.060, CenterAngleDeg: 270, ThroatM2: 0.0008, Cd: 0.73);

    public static void Register(Action<string, Action> check)
    {
        check("DesignTools kinematics: TDC/BDC and opening symmetry", () =>
        {
            Near(DesignKinematics.TravelFromTdc(G, 0), 0, 1e-12, "TDC");
            Near(DesignKinematics.TravelFromTdc(G, 180), G.StrokeM, 1e-12, "BDC");
            double r = G.StrokeM / 2;
            Near(DesignKinematics.TravelFromTdc(G, 90), r + G.RodLengthM - Math.Sqrt(G.RodLengthM * G.RodLengthM - r * r), 1e-12, "90° formula");
            var d = PortDesigner.Evaluate(G, Escape);
            Assert(d.ClosingDeg + d.OpeningDeg == 360, "Apertura/cierre no simétricos respecto a BDC");
            Assert(d.DurationDeg > 150 && d.DurationDeg < 210, $"Duración escape implausible: {d.DurationDeg}");
            // a 90° el pistón ha descendido ~30 mm: el techo de 27 mm ya está descubierto
            Assert(PortDesigner.GeometricArea(G, Escape, 90) > 0, "Área a 90° nula");
            Near(PortDesigner.GeometricArea(G, Escape, 0), 0, 1e-15, "Área en PMS");
        });

        check("DesignTools areas: throat cap, developed vs chord width, overlap detection", () =>
        {
            var d = PortDesigner.Evaluate(G, Escape);
            // rectangular: 46 x 27,4 mm = 1254,4 mm² > garganta 1200 mm² -> manda la garganta
            Near(d.MaxGeometricAreaM2, 0.0012, 1e-12, "Cap por garganta");
            Assert(d.DevelopedWidthM > d.ChordWidthM, "La cuerda debe ser menor que el arco desarrollado");
            Assert(Math.Abs(d.WidthBoreRatio - 0.046 / 0.054) < 1e-12, "Relación anchura/desarrollo");
            var gemela = Escape with { Id = "Copia", CenterAngleDeg = 95 };
            var lejos = Escape with { Id = "Lejos", CenterAngleDeg = 270, RoofM = 0.1 };
            Assert(PortDesigner.DetectOverlaps(G, [Escape, gemela]).Count == 1, "Solape no detectado");
            Assert(PortDesigner.DetectOverlaps(G, [Escape, lejos]).Count == 0, "Falso positivo de solape");
            Assert(PortDesigner.BlowdownDeg(G, Escape, Transfer) > 20, "Blowdown EVO-TPO no positivo");
            double tcr = PortDesigner.TrappedCompressionRatio(G, Escape);
            Assert(tcr > 5 && tcr < G.CompressionRatio, $"CR atrapada fuera de rango: {tcr}");
        });

        check("DesignTools area-time: rpm scaling, step convergence, Blair order of magnitude", () =>
        {
            var a12 = AreaTimeCalculator.Compute(G, Escape, 12000);
            var a15 = AreaTimeCalculator.Compute(G, Escape, 15000);
            Near(a15.AreaTimeM2S / a12.AreaTimeM2S, 12000.0 / 15000.0, 1e-9, "Escalado 1/N exacto");
            var grueso = AreaTimeCalculator.Compute(G, Escape, 12000, stepDeg: 1.0);
            var fino = AreaTimeCalculator.Compute(G, Escape, 12000, stepDeg: 0.0625);
            Assert(Math.Abs(grueso.AreaTimeM2S - fino.AreaTimeM2S) / fino.AreaTimeM2S < 0.01,
                "La integral no converge al refinar el paso angular");
            // orden de magnitud frente a la regresión de Blair (B96 Ec. 6.1.12): BMEP = 1050·Asv − 5,975 bar
            double bmepRegresion = 1050 * a12.SpecificTimeAreaSM - 5.975;
            Assert(bmepRegresion is > 0 and < 25, $"Asv fuera de orden de magnitud Blair: {a12.SpecificTimeAreaSM} s/m -> BMEP {bmepRegresion}");
            var bd = AreaTimeCalculator.Blowdown(G, Escape, Transfer, 12000);
            Assert(bd.AreaTimeM2S > 0 && bd.AreaTimeM2S < a12.AreaTimeM2S, "Área-tiempo de blowdown fuera de (0,total)");
            Assert(AreaTimeCalculator.Compute(G, Escape, 12000, cdConocido: false).EffectiveAreaTimeM2S is null,
                "Sin Cd conocido el área efectiva debe quedar indeterminada");
            Near(AreaTimeCalculator.AnalyticConstantAreaTime(0.001, 12000), 0.001 * 60.0 / 12000, 1e-15, "Caso analítico constante");
        });

        check("DesignTools expansion: wave-timing lengths, volume, cone development", () =>
        {
            var input = new ExpansionDesignInput(81, 279, 13000, 900, 0.042, 0.147, 0.075, 0.018);
            var d = ExpansionDesigner.Generate(input);
            double a = Math.Sqrt(1.35 * 287 * 900);
            // L_apex = a·(279−81)/(6·13000·2) en metros, por construcción la resonancia es el objetivo
            Near(d.ApexLengthM, a * 198 / (6.0 * 13000) / 2, 1e-9, "Longitud al vértice (tiempos de onda)");
            Near(d.ResonanceRpmEstimate, 13000, 1.0, "Resonancia estimada = objetivo");
            Near(d.DiffuserLengthM, (0.075 - 0.042) / (2 * Math.Tan(7 * Math.PI / 180)), 1e-9, "Longitud de difusor por semiángulo");
            double vEsperado = ExpansionDesigner.FrustumVolume(0.042, 0.042, d.HeaderLengthM)
                + ExpansionDesigner.FrustumVolume(0.042, 0.075, d.DiffuserLengthM)
                + ExpansionDesigner.FrustumVolume(0.075, 0.075, d.BellyLengthM)
                + ExpansionDesigner.FrustumVolume(0.075, 0.018, d.RearConeLengthM)
                + ExpansionDesigner.FrustumVolume(0.018, 0.018, d.StingerLengthM);
            Near(d.TotalVolumeM3, vEsperado, 1e-12, "Volumen por troncos de cono");
            var chamber = ExpansionDesigner.ToExpansionChamber(d, input);
            Assert(chamber.BellyDiameterM == 0.075 && chamber.DiffuserSegments is { Count: 1 }
                && Math.Abs(chamber.LengthM - d.TotalLengthM) < 1e-12, "Conversión a ExpansionChamber");
            var dev = ExpansionDesigner.Develop(0.075, 0.042, d.DiffuserLengthM);
            Near(dev.RadiusBigM * dev.SectorAngleRad, Math.PI * 0.075, 1e-12, "Arco mayor desarrollado = πD");
            Near(dev.RadiusSmallM * dev.SectorAngleRad, Math.PI * 0.042, 1e-12, "Arco menor desarrollado = πd");
            Near(dev.SlantM, Math.Sqrt(Math.Pow(d.DiffuserLengthM, 2) + Math.Pow((0.075 - 0.042) / 2, 2)), 1e-12, "Generatriz");
            Assert(ExpansionDesigner.DevelopmentSvg(0.075, 0.042, 0.13, "Difusor").Contains("Difusor"), "SVG de desarrollo");
            Assert(ExpansionDesigner.DevelopmentDxf(0.075, 0.042, 0.13).Contains("EOF"), "DXF de desarrollo");
        });

        check("DesignTools expansion: rejects invalid/negative geometry without clipping", () =>
        {
            var basis = new ExpansionDesignInput(81, 279, 13000, 900, .042, .147, .075, .018);
            void Rejected(ExpansionDesignInput value, string name)
            {
                try { ExpansionDesigner.Generate(value); }
                catch (ArgumentException) { return; }
                throw new Exception($"Geometría inválida aceptada: {name}.");
            }
            Rejected(basis with { TargetRpm = 0 }, "RPM cero");
            Rejected(basis with { GasTemperatureK = double.NaN }, "temperatura NaN");
            Rejected(basis with { GasTemperatureK = double.MaxValue }, "temperatura desborda la velocidad de onda");
            Rejected(basis with { BellyDiameterM = .03 }, "cámara menor que colector");
            Rejected(basis with { TargetRpm = 50000 }, "longitud de cámara negativa");
            var shortBelly = ExpansionDesigner.Generate(basis with { TargetRpm = 34000 });
            Assert(shortBelly.BellyLengthM > 0 && shortBelly.BellyLengthM < .035 &&
                shortBelly.Avisos.Any(message => message.Contains("35 mm", StringComparison.Ordinal)),
                "Una cámara bajo el mínimo del solver debe conservar su dimensión calculada y advertir que no se aplica.");
            Near(shortBelly.HeaderLengthM + shortBelly.DiffuserLengthM + shortBelly.BellyLengthM,
                shortBelly.ApexLengthM, 1e-12, "La cámara calculada conserva el vértice acústico");
            try
            {
                (TwoStrokeConfiguration.Example with { Expansion = ExpansionDesigner.ToExpansionChamber(shortBelly, basis) }).Validate();
                throw new Exception("Una cámara por debajo del mínimo del solver se pudo aplicar al proyecto.");
            }
            catch (ArgumentException ex) when (ex.Message.Contains("Longitud de sección", StringComparison.Ordinal)) { }
        });

        check("DesignTools cone DXF: independent entity reader verifies units and exact annular sector", () =>
        {
            const double bigD = .075, smallD = .042, length = .13;
            var previous = CultureInfo.CurrentCulture;
            string dxf;
            try
            {
                CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
                dxf = ExpansionDesigner.DevelopmentDxf(bigD, smallD, length);
            }
            finally { CultureInfo.CurrentCulture = previous; }

            // Independent minimal DXF group-code reader: it does not use the exporter or a shared DXF object model.
            string[] lines = dxf.Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
            Assert(lines.Length % 2 == 0, "DXF group-code stream has an unmatched value.");
            var pairs = new List<(int Code, string Value)>();
            for (int i = 0; i < lines.Length; i += 2)
                pairs.Add((int.Parse(lines[i], CultureInfo.InvariantCulture), lines[i + 1]));
            int unitsIndex = pairs.FindIndex(p => p.Code == 9 && p.Value == "$INSUNITS");
            Assert(unitsIndex >= 0 && pairs.Skip(unitsIndex + 1).Take(1).Single() == (70, "4"),
                "DXF declares millimetres (INSUNITS=4).");
            var entities = new List<(string Kind, Dictionary<int, double> Values)>();
            for (int i = 0; i < pairs.Count; i++)
            {
                if (pairs[i].Code != 0 || pairs[i].Value is not ("ARC" or "LINE")) continue;
                string kind = pairs[i].Value;
                var fields = new Dictionary<int, double>();
                for (int j = i + 1; j < pairs.Count && pairs[j].Code != 0; j++)
                    if (pairs[j].Code is 10 or 20 or 11 or 21 or 40 or 50 or 51)
                        fields.Add(pairs[j].Code, double.Parse(pairs[j].Value, CultureInfo.InvariantCulture));
                entities.Add((kind, fields));
            }
            var arcs = entities.Where(e => e.Kind == "ARC").Select(e => e.Values).ToArray();
            var radial = entities.Where(e => e.Kind == "LINE").Select(e => e.Values).ToArray();
            Assert(arcs.Length == 2 && radial.Length == 2, "Annular sector is represented by two exact arcs and two radial edges.");
            double slant = Math.Sqrt(length * length + Math.Pow((bigD - smallD) / 2, 2));
            double outerRadiusMm = slant * bigD / (bigD - smallD) * 1000;
            double innerRadiusMm = slant * smallD / (bigD - smallD) * 1000;
            double halfAngleDeg = Math.PI * (bigD - smallD) / slant / 2 * 180 / Math.PI;
            var orderedArcs = arcs.OrderByDescending(a => a[40]).ToArray();
            Near(orderedArcs[0][40], outerRadiusMm, 1e-12, "Outer developed radius in mm");
            Near(orderedArcs[1][40], innerRadiusMm, 1e-12, "Inner developed radius in mm");
            foreach (var arc in orderedArcs)
            {
                Near(arc[10], 0, 0, "Arc center X"); Near(arc[20], 0, 0, "Arc center Y");
                Near(arc[50], -halfAngleDeg, 1e-12, "Arc start angle");
                Near(arc[51], halfAngleDeg, 1e-12, "Arc end angle");
            }
            static (double X, double Y) Point(double radius, double degrees)
            {
                double angle = degrees * Math.PI / 180;
                return (radius * Math.Cos(angle), radius * Math.Sin(angle));
            }
            static double Distance(double x, double y, (double X, double Y) p) => Math.Sqrt(Math.Pow(x - p.X, 2) + Math.Pow(y - p.Y, 2));
            foreach (double edgeAngle in new[] { -halfAngleDeg, halfAngleDeg })
            {
                var edge = radial.Single(l =>
                {
                    double angle = Math.Atan2(l[20], l[10]) * 180 / Math.PI;
                    return Math.Abs(angle - edgeAngle) < 1e-10;
                });
                var outer = Point(outerRadiusMm, edgeAngle); var inner = Point(innerRadiusMm, edgeAngle);
                Assert(Distance(edge[10], edge[20], outer) < 1e-10 && Distance(edge[11], edge[21], inner) < 1e-10,
                    "Radial edge endpoints close exactly onto the two arcs.");
            }
            Near(orderedArcs[0][40] * (orderedArcs[0][51] - orderedArcs[0][50]) * Math.PI / 180,
                Math.PI * bigD * 1000, 1e-10, "Outer developed arc length is the source circumference");
            Near(orderedArcs[1][40] * (orderedArcs[1][51] - orderedArcs[1][50]) * Math.PI / 180,
                Math.PI * smallD * 1000, 1e-10, "Inner developed arc length is the source circumference");
        });

        check("DesignTools exhaust CSV: round-trip precision and invariant numeric format", () =>
        {
            var input = new ExpansionDesignInput(81, 279, 13000, 900, .042123, .147321, .075456, .018789);
            var design = ExpansionDesigner.Generate(input);
            var previous = CultureInfo.CurrentCulture;
            string csv;
            try { CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR"); csv = ExpansionDesigner.GeometryCsv(input, design); }
            finally { CultureInfo.CurrentCulture = previous; }
            string[] rows = csv.Split('\n', StringSplitOptions.RemoveEmptyEntries);
            Assert(rows.Length == 6 && rows[0] == "tramo,longitud_mm,diametro_entrada_mm,diametro_salida_mm", "CSV header/segment count.");
            double[] firstSegment = rows[1].Split(',').Skip(1).Select(v => double.Parse(v, CultureInfo.InvariantCulture)).ToArray();
            Near(firstSegment[0], design.HeaderLengthM * 1000, 1e-12, "Exported header length");
            Near(firstSegment[1], input.HeaderDiameterM * 1000, 1e-12, "Exported header diameter");
            string[] belly = rows[3].Split(',');
            Near(double.Parse(belly[1], CultureInfo.InvariantCulture), design.BellyLengthM * 1000, 1e-12, "Exported belly length");
            Assert(rows.All(row => row.Split(',').Length == 4), "CSV values use an invariant decimal point without introducing extra columns.");
        });

        check("DesignTools rotary disk: trapezoidal law, wrap through 0 deg, validation", () =>
        {
            var disk = new RotaryIntake(350, 170, 0.01, 0.03, 60, 0.7, 0.65);
            disk.Validate();
            double sector = 0.5 * (0.03 * 0.03 - 0.01 * 0.01) * Math.PI / 180;
            Near(disk.GeometricAreaM2(350), 0, 1e-15, "closed at opening");
            Near(disk.GeometricAreaM2(20), sector * 30, 1e-15, "ramp across 0 deg (elapsed 30)");
            Near(disk.GeometricAreaM2(80), sector * 60, 1e-15, "plateau at window width");
            Near(disk.GeometricAreaM2(170), 0, 1e-15, "closed at closing");
            Assert(disk.DurationDeg == 180, "duration wrapping through 0 deg");
            bool rejected = false;
            try { new RotaryIntake(0, 100, 0.01, 0.03, 200, 0.7, 0.7).Validate(); }
            catch (ArgumentException) { rejected = true; }
            Assert(rejected, "window wider than duration must be rejected");
        });

        check("DesignTools reed dynamics: cantilever frequency and damped free decay", () =>
        {
            var leaf = new ReedLeaf(0.038, 0.0227, 0.00042, 1850, 21.5e9, 0.05, 0.013, 0.00025);
            leaf.Validate();
            // viga exacta: f1 = (1.875104^2/2pi)*sqrt(EI/(rho*A*L^4)); el modelo modal
            // (k=3EI/L^3, masa modal 0.236*M) debe quedar dentro del 2 %
            double exact = Math.Pow(1.875104068711961, 2) / (2 * Math.PI)
                * Math.Sqrt(leaf.YoungModulusPa * leaf.SecondMomentM4 / (leaf.DensityKgM3 * leaf.WidthM * leaf.ThicknessM * Math.Pow(leaf.LengthM, 4)));
            Assert(Math.Abs(leaf.NaturalFrequencyHz / exact - 1) < 0.02,
                $"Frecuencia modal {leaf.NaturalFrequencyHz} vs exacta {exact}");
            // decaimiento libre amortiguado: envolvente exp(-zeta*wn*t)
            var st = new ReedState(0.004, 0);
            double dt = 1.0 / (leaf.NaturalFrequencyHz * 200);
            double t = 0;
            for (int i = 0; i < 2000; i++) { st = ReedDynamics.Advance(leaf, st, 0, dt); t += dt; }
            double envelope = 0.004 * Math.Exp(-leaf.DampingRatio * 2 * Math.PI * leaf.NaturalFrequencyHz * t);
            Assert(Math.Abs(st.LiftM) <= envelope * 1.15 + 1e-9, "La envolvente de decaimiento no acota la oscilación");
            Assert(st.LiftM >= 0 && st.LiftM <= leaf.LimitM, "Lift fuera de [0,tope] en decaimiento");
            // estático: dP uniforme -> lift de equilibrio ~ dP*Aeff_modal/k (Aeff modal de franja completa)
            double aFull = leaf.ModalEffectivePressureAreaM2(0, leaf.LengthM, leaf.WidthM);
            var leafFull = leaf with { EffectivePressureAreaM2 = aFull };
            var eq = ReedDynamics.Acceleration(leafFull, new ReedState(0.002, 0), 5000);
            Assert(eq > 0, "Bajo dP la lámina debe abrir");
        });

        check("DesignTools turbulent burn: MK laminar speed, domain flags, Ct scaling", () =>
        {
            var opt = new TwoStrokeTurbulentCombustion(1.5);
            var dentro = TurbulentBurn2T.Estimate(G, 12000, 600, 20e5, 1.1, 0.0, opt);
            Assert(dentro.WithinPracticalRange, "600 K / 1.1 phi debería estar en dominio práctico");
            var fuera = TurbulentBurn2T.Estimate(G, 12000, 900, 40e5, 1.3, 0.1, opt);
            Assert(!fuera.WithinPracticalRange && fuera.Avisos.Count > 0, "900 K debe marcarse fuera de dominio");
            var altoCt = TurbulentBurn2T.Estimate(G, 12000, 600, 20e5, 1.1, 0.0, new TwoStrokeTurbulentCombustion(3.0));
            Assert(altoCt.DurationDeg < dentro.DurationDeg, "Más turbulencia declarada -> duración menor");
            Assert(dentro.TurbulentSpeedMps > dentro.LaminarSpeedMps, "S_T debe superar S_L con Ct>0");
            Assert(dentro.DurationDeg is > 5 and < 120, "Duración orientativa fuera de banda sin aviso");
        });

        check("DesignTools persistence and exports: JSON round-trip, SVG/CSV ports", () =>
        {
            string json = JsonSerializer.Serialize(Escape);
            var back = JsonSerializer.Deserialize<PortDesign>(json);
            Assert(back == Escape, "Round-trip JSON de PortDesign no idéntico");
            string svg = PortDesigner.ExportSvg(G, [Escape, Transfer]);
            Assert(svg.Contains("Escape principal") && svg.Contains("Transfer principal"), "SVG sin lumbreras");
            string csv = PortDesigner.ExportCsv(G, [Escape]);
            Assert(csv.Contains("Escape principal") && csv.Contains("sup_izq"), "CSV de coordenadas incompleto");
            var (port, perdidas) = Escape.ToPistonPort();
            Assert(perdidas.Count == 1 && perdidas[0].Contains("esquina"), "La pérdida del radio de esquina debe avisarse");
            Assert(port.RoofM == Escape.RoofM && port.Cd == Escape.Cd, "Conversión a PistonPort");
        });
    }
}
