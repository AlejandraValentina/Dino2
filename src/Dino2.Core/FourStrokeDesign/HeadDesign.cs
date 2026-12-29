using Dino2.Core.FourStroke;

namespace Dino2.Core.FourStrokeDesign;

public sealed record HeadValveGeometry(int Count, double DiameterM, double SeatDiameterM, double ThroatDiameterM,
    double MaximumLiftM, double SeatAngleDeg, double SplayAngleDeg, double CenterDistanceFromCylinderAxisM);

public sealed record FourStrokeHeadDesign(CylinderGeometry Cylinder, HeadValveGeometry Intake,
    HeadValveGeometry Exhaust, double BowlVolumeM3, double DeckVolumeM3, string Provenance)
{
    /// <summary>Editable generic single-cylinder concept. Values are not an OEM 125 cc head specification.</summary>
    public static FourStrokeHeadDesign Editable125CcConcept => new(
        new CylinderGeometry(.054, .0545, .09, 10.5),
        new HeadValveGeometry(2, .024, .022, .020, .008, 45, 10, .012),
        new HeadValveGeometry(2, .020, .018, .0165, .007, 45, 10, .012),
        BowlVolumeM3: Math.PI / 4 * .054 * .054 * .0545 / 9.5, DeckVolumeM3: 0,
        Provenance: "concepto editable genérico; no representa un motor comercial");

    public void Validate()
    {
        FourStrokeConfiguration.ValidateGeometry(Cylinder);
        if (!double.IsFinite(BowlVolumeM3) || BowlVolumeM3 < 0 || !double.IsFinite(DeckVolumeM3) || DeckVolumeM3 < 0)
            throw new ArgumentException("Volúmenes de cámara/deck deben ser finitos y no negativos.");
        if (string.IsNullOrWhiteSpace(Provenance)) throw new ArgumentException("Declare procedencia del concepto de tapa.");
        ValidateValve(Intake, "admisión"); ValidateValve(Exhaust, "escape");
        if (BowlVolumeM3 + DeckVolumeM3 <= 0)
            throw new ArgumentException("Volumen de cámara más volumen de deck debe ser positivo.");
    }

    public HeadGeometryReport Analyze(double rpm, double stepCrankDeg = .25,
        CamLobeDesign? intakeCam = null, CamLobeDesign? exhaustCam = null)
    {
        Validate();
        if (!double.IsFinite(rpm) || rpm <= 0 || !double.IsFinite(stepCrankDeg) || stepCrankDeg is < .05 or > 4)
            throw new ArgumentOutOfRangeException(nameof(rpm));
        var intake = AnalyzeValve(Intake, Cylinder.DisplacementM3, rpm, stepCrankDeg, intakeCam);
        var exhaust = AnalyzeValve(Exhaust, Cylinder.DisplacementM3, rpm, stepCrankDeg, exhaustCam);
        double displacement = Cylinder.DisplacementM3;
        double clearance = BowlVolumeM3 + DeckVolumeM3;
        double calculatedCompressionRatio = 1 + displacement / clearance;
        return new(displacement, clearance, calculatedCompressionRatio,
            intake, exhaust,
            Intake.CenterDistanceFromCylinderAxisM + Exhaust.CenterDistanceFromCylinderAxisM -
                (Intake.SeatDiameterM + Exhaust.SeatDiameterM) / 2,
            Provenance,
            "Estimación 2D de puente proyectado entre asientos. Interferencia pistón-válvula, puentes 3D, agua, espesor de fundición y deformación térmica no evaluados: falta geometría completa y tolerancias.");
    }

    private static HeadValveReport AnalyzeValve(HeadValveGeometry valve, double displacementM3, double rpm,
        double step, CamLobeDesign? lobe)
    {
        if (lobe is not null)
        {
            lobe.Validate();
            if (Math.Abs(lobe.MaximumValveLiftM - valve.MaximumLiftM) > Math.Max(1e-9, valve.MaximumLiftM * 1e-6))
                throw new ArgumentException("Alzada de tapa y perfil de leva deben coincidir para calcular área-tiempo.");
        }
        double curtainPeak = valve.Count * Math.PI * valve.DiameterM * valve.MaximumLiftM;
        double throat = valve.Count * Math.PI * valve.ThroatDiameterM * valve.ThroatDiameterM / 4;
        double seat = valve.Count * Math.PI * valve.SeatDiameterM * valve.SeatDiameterM / 4;
        double? geometricAreaTime = null;
        if (lobe is not null)
        {
            int count = (int)Math.Ceiling(720 / step);
            double actualStep = 720.0 / count, integral = 0;
            double Area(double angle) => Math.Min(valve.Count * Math.PI * valve.DiameterM * lobe.ValveLiftAtCrankDeg(angle), throat);
            for (int i = 0; i < count; i++)
            {
                double a = i * actualStep, b = (i + 1) * actualStep;
                integral += .5 * (Area(a) + Area(b)) * actualStep / (6 * rpm);
            }
            geometricAreaTime = integral;
        }
        return new(valve.Count, valve.DiameterM, valve.SeatDiameterM, valve.ThroatDiameterM,
            curtainPeak, throat, seat, Math.Min(curtainPeak, throat), geometricAreaTime,
            geometricAreaTime / displacementM3,
            valve.SeatAngleDeg, valve.SplayAngleDeg);
    }

    private void ValidateValve(HeadValveGeometry valve, string name)
    {
        if (valve.Count is < 1 or > 5) throw new ArgumentException($"Número de válvulas de {name} debe ser 1–5.");
        Range(valve.DiameterM, .005, Cylinder.BoreM * .55, $"Diámetro válvula {name}");
        Range(valve.SeatDiameterM, valve.DiameterM * .8, valve.DiameterM * 1.2, $"Diámetro de asiento {name}");
        Range(valve.ThroatDiameterM, valve.DiameterM * .65, valve.DiameterM * 1.05, $"Diámetro de garganta {name}");
        Range(valve.MaximumLiftM, .0001, .025, $"Alzada {name}");
        Range(valve.SeatAngleDeg, 20, 60, $"Ángulo de asiento {name}");
        Range(valve.SplayAngleDeg, 0, 45, $"Inclinación de válvula {name}");
        Range(valve.CenterDistanceFromCylinderAxisM, 0, Cylinder.BoreM / 2, $"Posición de válvula {name}");
        if (valve.CenterDistanceFromCylinderAxisM + valve.SeatDiameterM / 2 > Cylinder.BoreM / 2)
            throw new ArgumentException($"La proyección de asiento de {name} sale del diámetro de cilindro.");
    }

    private static void Range(double value, double min, double max, string label)
    {
        if (!double.IsFinite(value) || value < min || value > max)
            throw new ArgumentException($"{label}: debe estar entre {min:G6} y {max:G6} m/unidad física.");
    }
}

public sealed record HeadValveReport(int Count, double DiameterM, double SeatDiameterM, double ThroatDiameterM,
    double PeakCurtainAreaM2, double TotalThroatAreaM2, double SeatAreaM2, double GoverningGeometricAreaM2,
    double? GeometricAreaTimeM2S, double? SpecificAreaTimeSM, double SeatAngleDeg, double SplayAngleDeg);

public sealed record HeadGeometryReport(double DisplacementM3, double ClearanceVolumeM3,
    double CompressionRatio, HeadValveReport Intake, HeadValveReport Exhaust,
    double ProjectedSeatBridgeM, string Provenance, string GeometryLimitations);

