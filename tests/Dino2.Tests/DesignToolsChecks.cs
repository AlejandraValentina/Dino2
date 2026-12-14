using System.Text.Json;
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
