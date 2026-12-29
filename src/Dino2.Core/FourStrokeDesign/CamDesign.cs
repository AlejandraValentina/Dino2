using System.Security.Cryptography;
using System.Text;
using Dino2.Core.FourStroke;

namespace Dino2.Core.FourStrokeDesign;

public enum CamMotionLaw { Sinusoidal, Harmonic, Cycloidal, Polynomial345, Polynomial4567, ClampedSpline }
public enum ValveMechanism { DirectActing, RockerArm }
public enum FollowerKind { FlatTappet, Roller }
public enum CamContinuityOrder { C1, C2, C3 }

public sealed record CamControlPoint(double Phase, double LiftFraction);

/// <summary>
/// One symmetric valve event on a 720° crank cycle. Lift is defined at the valve. A rocker maps
/// the requested valve motion to cam-side displacement using its finite-angle geometry.
/// Roller radius enters the generated cam envelope and its undercut check.
/// </summary>
public sealed record CamLobeDesign
{
    public CamMotionLaw MotionLaw { get; init; } = CamMotionLaw.Polynomial345;
    public ValveMechanism Mechanism { get; init; } = ValveMechanism.DirectActing;
    public FollowerKind Follower { get; init; } = FollowerKind.Roller;
    public double BaseCircleRadiusM { get; init; } = .012;
    public double MaximumValveLiftM { get; init; } = .008;
    public double DurationCrankDeg { get; init; } = 240;
    public double CenterCrankDeg { get; init; } = 100;
    public double OpeningRampCrankDeg { get; init; } = 5;
    public double ClosingRampCrankDeg { get; init; } = 5;
    public double ValveClearanceM { get; init; } = .0002;
    public double RollerRadiusM { get; init; } = .006;
    public double CamSideArmM { get; init; } = .028;
    public double ValveSideArmM { get; init; } = .035;
    public double RockerInitialAngleDeg { get; init; } = 0;
    public int RockerInputSign { get; init; } = -1;
    public int RockerOutputSign { get; init; } = -1;
    public IReadOnlyList<CamControlPoint> ControlPoints { get; init; } = Array.Empty<CamControlPoint>();

    public double OpeningCrankDeg => CenterCrankDeg - DurationCrankDeg / 2;
    public double ClosingCrankDeg => CenterCrankDeg + DurationCrankDeg / 2;
    public double CrankLiftAtCamDeg(double crankAngleDeg)
    {
        Validate();
        double lobeStart = OpeningCrankDeg - OpeningRampCrankDeg;
        double eventPhase = PositiveModulo(crankAngleDeg - lobeStart, 720);
        double clearanceCamLift = CamLiftForValveLift(ValveClearanceM);
        if (eventPhase < OpeningRampCrankDeg)
            return clearanceCamLift * PolynomialRise4567(eventPhase / OpeningRampCrankDeg);
        double activePhase = eventPhase - OpeningRampCrankDeg;
        if (activePhase < DurationCrankDeg)
            return CamLiftForFraction(activePhase / DurationCrankDeg);
        double closeRampPhase = activePhase - DurationCrankDeg;
        if (closeRampPhase < ClosingRampCrankDeg)
            return clearanceCamLift * (1 - PolynomialRise4567(closeRampPhase / ClosingRampCrankDeg));
        return 0;
    }

    public double ValveLiftAtCrankDeg(double crankAngleDeg)
    {
        double camLift = CrankLiftAtCamDeg(crankAngleDeg);
        double valveMotion = Mechanism switch
        {
            ValveMechanism.DirectActing => camLift,
            ValveMechanism.RockerArm => RockerValveMotion(camLift),
            _ => throw new ArgumentOutOfRangeException(nameof(Mechanism))
        };
        return Math.Max(0, valveMotion - ValveClearanceM);
    }

    /// <summary>Builds the trace consumed by ValveFlow/CylinderEquations, including exact event points.</summary>
    public IReadOnlyList<ValveLiftPoint> CreateValveLiftProfile(double stepCrankDeg = .5)
    {
        Validate();
        if (!double.IsFinite(stepCrankDeg) || stepCrankDeg <= 0 || stepCrankDeg > 4)
            throw new ArgumentOutOfRangeException(nameof(stepCrankDeg), "El paso debe estar en (0, 4] grados de cigüeñal.");
        var angles = new SortedSet<double> { 0, 720 };
        int count = (int)Math.Ceiling(720 / stepCrankDeg);
        for (int i = 1; i < count; i++) angles.Add(Math.Min(720, i * stepCrankDeg));
        angles.Add(PositiveModulo(OpeningCrankDeg, 720));
        angles.Add(PositiveModulo(ClosingCrankDeg, 720));
        angles.Add(PositiveModulo(CenterCrankDeg, 720));
        var result = angles.Select(angle => new ValveLiftPoint(angle, ValveLiftAtCrankDeg(angle))).ToArray();
        // Make the periodic endpoint bitwise equal, as required by the persisted valve-profile contract.
        result[^1] = result[^1] with { LiftM = result[0].LiftM };
        return Array.AsReadOnly(result);
    }

    /// <summary>Apply a generated profile without changing the project's other valve/map metadata.</summary>
    public PoppetValve ApplyTo(PoppetValve valve, double sampleStepCrankDeg = .5)
    {
        ArgumentNullException.ThrowIfNull(valve);
        var points = CreateValveLiftProfile(sampleStepCrankDeg);
        string canonical = string.Join("\n", points.Select(p =>
            FormattableString.Invariant($"{p.CrankAngleDeg:R},{p.LiftM:R}")));
        string digest = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(canonical))).ToLowerInvariant();
        return valve with
        {
            MaximumLiftM = MaximumValveLiftM,
            OpensDeg = OpeningCrankDeg,
            ClosesDeg = ClosingCrankDeg,
            LiftProfile = points,
            LiftProfileSource = $"generated-cam:{MotionLaw}:{Mechanism}:{Follower}",
            LiftProfileSha256 = digest,
            CamDesign = this
        };
    }

    public void Validate()
    {
        if (!Enum.IsDefined(MotionLaw) || !Enum.IsDefined(Mechanism) || !Enum.IsDefined(Follower))
            throw new ArgumentException("Familia de movimiento, mecanismo o seguidor desconocido.");
        Range(BaseCircleRadiusM, .004, .1, "Radio de círculo base [m]");
        Range(MaximumValveLiftM, .0001, .025, "Alzada máxima de válvula [m]");
        Range(DurationCrankDeg, 20, 360, "Duración [° cigüeñal]");
        Range(CenterCrankDeg, 0, 720, "Centro de leva [° cigüeñal]");
        Range(OpeningRampCrankDeg, 0, 40, "Rampa de apertura [° cigüeñal]");
        Range(ClosingRampCrankDeg, 0, 40, "Rampa de cierre [° cigüeñal]");
        Range(ValveClearanceM, 0, .002, "Holgura [m]");
        Range(RollerRadiusM, .001, .05, "Radio de rodillo [m]");
        if (RockerInputSign is not (-1 or 1) || RockerOutputSign is not (-1 or 1))
            throw new ArgumentException("La orientación cinemática del balancín debe usar signos -1 o +1.");
        if (Mechanism == ValveMechanism.RockerArm)
        {
            Range(CamSideArmM, .005, .2, "Brazo de leva [m]");
            Range(ValveSideArmM, .005, .2, "Brazo de válvula [m]");
            Range(RockerInitialAngleDeg, -70, 70, "Ángulo inicial del balancín [°]");
            double phi0 = RockerInitialAngleDeg * Math.PI / 180;
            double targetSine = Math.Sin(phi0) + (MaximumValveLiftM + ValveClearanceM) / (RockerOutputSign * ValveSideArmM);
            double camTravel = (targetSine - Math.Sin(phi0)) * CamSideArmM / RockerInputSign;
            if (Math.Abs(targetSine) >= 1 || camTravel <= 0)
                throw new ArgumentException("La geometría de balancín no puede alcanzar la alzada sin exceder su intervalo angular.");
        }
        if (MotionLaw == CamMotionLaw.ClampedSpline) ValidateSpline();
        if (ControlPoints is null) throw new ArgumentException("La lista de puntos de control no puede ser nula.");
        if (DurationCrankDeg + OpeningRampCrankDeg + ClosingRampCrankDeg > 360)
            throw new ArgumentException("Evento más rampas excede media vuelta de cigüeñal.");
        if (ValveClearanceM > 0 && (OpeningRampCrankDeg <= 0 || ClosingRampCrankDeg <= 0))
            throw new ArgumentException("Con holgura positiva se requiere rampa de apertura y de cierre para evitar toma de holgura discontinua.");
    }

    /// <summary>Pitch-curve polar radius [m], before roller-envelope offset.</summary>
    public double PitchRadiusAtCamAngleRad(double crankAngleDeg) =>
        BaseCircleRadiusM + (Follower == FollowerKind.Roller ? RollerRadiusM : 0) + CrankLiftAtCamDeg(crankAngleDeg);

    public double ValveLiftRatio => Mechanism == ValveMechanism.DirectActing ? 1 : ValveSideArmM / CamSideArmM;
    public CamContinuityOrder ContinuityOrder => MotionLaw switch
    {
        CamMotionLaw.Cycloidal or CamMotionLaw.Polynomial345 => CamContinuityOrder.C2,
        CamMotionLaw.Polynomial4567 => CamContinuityOrder.C3,
        _ => CamContinuityOrder.C1
    };

    internal double CamLiftForFraction(double fraction)
    {
        double normalized = MotionLaw switch
        {
            CamMotionLaw.Sinusoidal => Math.Pow(Math.Sin(Math.PI * fraction), 2),
            CamMotionLaw.Harmonic => .5 * (1 - Math.Cos(2 * Math.PI * fraction)) + .08 * (1 - Math.Cos(4 * Math.PI * fraction)),
            CamMotionLaw.Cycloidal => CycloidalPulse(fraction),
            CamMotionLaw.Polynomial345 => PolynomialPulse(fraction, [10, -15, 6]),
            CamMotionLaw.Polynomial4567 => PolynomialPulse(fraction, [35, -84, 70, -20]),
            CamMotionLaw.ClampedSpline => SplinePulse(fraction),
            _ => throw new ArgumentOutOfRangeException(nameof(MotionLaw))
        };
        normalized = Math.Clamp(normalized, 0, 1);
        return CamLiftForValveLift(ValveClearanceM + MaximumValveLiftM * normalized);
    }

    private double CamLiftForValveLift(double target)
    {
        if (Mechanism == ValveMechanism.DirectActing) return target;
        double displacement = CamTravelForValveLift(target);
        if (displacement < 0) throw new ArgumentException("La orientación del balancín hace que la leva cierre la válvula al elevar el seguidor.");
        return displacement;
    }

    private double CamTravelForValveLift(double valveLift)
    {
        double phi0 = RockerInitialAngleDeg * Math.PI / 180;
        double requested = Math.Sin(phi0) + valveLift / (RockerOutputSign * ValveSideArmM);
        if (requested is <= -1 or >= 1)
            throw new ArgumentException("La alzada excede el recorrido geométrico del balancín.");
        double phi = Math.Asin(requested);
        return CamSideArmM * (Math.Sin(phi) - Math.Sin(phi0)) / RockerInputSign;
    }

    private double RockerValveMotion(double camLift)
    {
        double phi0 = RockerInitialAngleDeg * Math.PI / 180;
        double sine = Math.Sin(phi0) + RockerInputSign * camLift / CamSideArmM;
        if (sine is <= -1 or >= 1) throw new ArgumentException("La leva excede el recorrido angular del balancín.");
        double phi = Math.Asin(sine);
        return RockerOutputSign * ValveSideArmM * (Math.Sin(phi) - Math.Sin(phi0));
    }

    private static double CycloidalPulse(double x)
    {
        if (x <= .5) { double u = 2 * x; return u - Math.Sin(2 * Math.PI * u) / (2 * Math.PI); }
        else { double u = 2 * (1 - x); return u - Math.Sin(2 * Math.PI * u) / (2 * Math.PI); }
    }

    private static double PolynomialRise4567(double x) =>
        35 * Math.Pow(x, 4) - 84 * Math.Pow(x, 5) + 70 * Math.Pow(x, 6) - 20 * Math.Pow(x, 7);

    private static double PolynomialPulse(double x, double[] coefficients)
    {
        double u = x <= .5 ? 2 * x : 2 * (1 - x);
        double value = 0, power = u * u * u;
        foreach (double coefficient in coefficients) { value += coefficient * power; power *= u; }
        return value;
    }

    private double SplinePulse(double x)
    {
        var controls = ControlPoints;
        if (x <= .5) return SplineRise(x, controls);
        return SplineRise(1 - x, controls);
    }

    private double SplineRise(double x, IReadOnlyList<CamControlPoint> controls)
    {
        int interval = 0;
        while (interval + 1 < controls.Count - 1 && x > controls[interval + 1].Phase) interval++;
        var a = controls[interval]; var b = controls[interval + 1];
        double h = b.Phase - a.Phase, t = (x - a.Phase) / h;
        double ma = SplineSlope(controls, interval), mb = SplineSlope(controls, interval + 1);
        return (2 * t * t * t - 3 * t * t + 1) * a.LiftFraction +
            (t * t * t - 2 * t * t + t) * h * ma +
            (-2 * t * t * t + 3 * t * t) * b.LiftFraction +
            (t * t * t - t * t) * h * mb;
    }

    private static double SplineSlope(IReadOnlyList<CamControlPoint> p, int i)
    {
        if (i == 0 || i == p.Count - 1) return 0;
        double h0 = p[i].Phase - p[i - 1].Phase, h1 = p[i + 1].Phase - p[i].Phase;
        double d0 = (p[i].LiftFraction - p[i - 1].LiftFraction) / h0;
        double d1 = (p[i + 1].LiftFraction - p[i].LiftFraction) / h1;
        if (d0 <= 0 || d1 <= 0) return 0;
        double w0 = 2 * h1 + h0, w1 = h1 + 2 * h0;
        return (w0 + w1) / (w0 / d0 + w1 / d1);
    }

    private void ValidateSpline()
    {
        if (ControlPoints.Count is < 3 or > 32 || ControlPoints[0] != new CamControlPoint(0, 0) ||
            ControlPoints[^1] != new CamControlPoint(.5, 1))
            throw new ArgumentException("Spline: use de 3 a 32 controles desde (0,0) hasta (.5,1) en la mitad de subida.");
        double previousPhase = -1, previousLift = -1;
        foreach (var point in ControlPoints)
        {
            if (!double.IsFinite(point.Phase) || !double.IsFinite(point.LiftFraction) || point.Phase <= previousPhase ||
                point.Phase < 0 || point.Phase > .5 || point.LiftFraction < previousLift || point.LiftFraction is < 0 or > 1)
                throw new ArgumentException("Spline: fases crecientes y fracciones de alzada monótonas entre 0 y 1.");
            previousPhase = point.Phase; previousLift = point.LiftFraction;
        }
    }

    private static double PositiveModulo(double value, double modulus) => (value % modulus + modulus) % modulus;
    private static void Range(double value, double min, double max, string label)
    {
        if (!double.IsFinite(value) || value < min || value > max) throw new ArgumentException($"{label}: rango [{min:G4}, {max:G4}].");
    }
}

public sealed record CamKinematicSample(double CrankAngleDeg, double CamAngleDeg, double ValveLiftM,
    double ValveVelocityMPerS, double ValveAccelerationMPerS2, double ValveJerkMPerS3);

public sealed record CamKinematicAnalysis(double Rpm, IReadOnlyList<CamKinematicSample> Samples,
    double OpeningCrankDeg, double ClosingCrankDeg, double DurationCrankDeg, double LobeSeparationCamDeg,
    double PeakLiftM, double PeakVelocityMPerS, double PeakAccelerationMPerS2, double PeakJerkMPerS3,
    double? DurationAt050MmCrankDeg, double? DurationAt100MmCrankDeg);

public static class CamKinematics
{
    public static CamKinematicAnalysis Analyze(CamLobeDesign intake, CamLobeDesign exhaust, double rpm,
        double sampleStepCrankDeg = 1)
    {
        intake.Validate(); exhaust.Validate();
        if (!double.IsFinite(rpm) || rpm <= 0) throw new ArgumentOutOfRangeException(nameof(rpm));
        if (!double.IsFinite(sampleStepCrankDeg) || sampleStepCrankDeg is < .05 or > 4)
            throw new ArgumentOutOfRangeException(nameof(sampleStepCrankDeg));
        int count = (int)Math.Ceiling(720 / sampleStepCrankDeg);
        double step = 720.0 / count, omega = rpm * 2 * Math.PI / 60;
        double derivativeStep = Math.Min(step / 4, .05);
        var samples = new CamKinematicSample[count + 1];
        for (int i = 0; i <= count; i++)
        {
            double angle = i == count ? 720 : i * step;
            double f0 = intake.ValveLiftAtCrankDeg(angle);
            double fm1 = intake.ValveLiftAtCrankDeg(angle - derivativeStep), fm2 = intake.ValveLiftAtCrankDeg(angle - 2 * derivativeStep);
            double fp1 = intake.ValveLiftAtCrankDeg(angle + derivativeStep), fp2 = intake.ValveLiftAtCrankDeg(angle + 2 * derivativeStep);
            double d1 = (fm2 - 8 * fm1 + 8 * fp1 - fp2) / (12 * derivativeStep) * 180 / Math.PI;
            double d2 = (-fp2 + 16 * fp1 - 30 * f0 + 16 * fm1 - fm2) / (12 * derivativeStep * derivativeStep) * Math.Pow(180 / Math.PI, 2);
            double d3 = (fp2 - 2 * fp1 + 2 * fm1 - fm2) / (2 * Math.Pow(derivativeStep, 3)) * Math.Pow(180 / Math.PI, 3);
            samples[i] = new(angle, angle / 2, f0, d1 * omega, d2 * omega * omega, d3 * omega * omega * omega);
        }
        var interior = samples[..^1];
        double lsa = LobeSeparationCamDeg(intake.CenterCrankDeg, exhaust.CenterCrankDeg);
        return new(rpm, Array.AsReadOnly(samples), intake.OpeningCrankDeg, intake.ClosingCrankDeg,
            intake.DurationCrankDeg, lsa, interior.Max(p => p.ValveLiftM),
            interior.Max(p => Math.Abs(p.ValveVelocityMPerS)), interior.Max(p => Math.Abs(p.ValveAccelerationMPerS2)),
            interior.Max(p => Math.Abs(p.ValveJerkMPerS3)), DurationAtLift(intake, .0005), DurationAtLift(intake, .001));
    }

    public static double LobeSeparationCamDeg(double centerACrankDeg, double centerBCrankDeg)
    {
        if (!double.IsFinite(centerACrankDeg) || !double.IsFinite(centerBCrankDeg))
            throw new ArgumentException("Centros de leva deben ser finitos.");
        double difference = (centerACrankDeg - centerBCrankDeg) / 2;
        difference = (difference % 360 + 360) % 360;
        return Math.Min(difference, 360 - difference);
    }

    private static double? DurationAtLift(CamLobeDesign lobe, double lift)
    {
        if (lift >= lobe.MaximumValveLiftM) return null;
        double target = lift / lobe.MaximumValveLiftM;
        double left = FindCrossing(lobe, target, 0, .5, rising: true);
        double right = FindCrossing(lobe, target, .5, 1, rising: false);
        return (right - left) * lobe.DurationCrankDeg;
    }

    private static double FindCrossing(CamLobeDesign lobe, double target, double lo, double hi, bool rising)
    {
        for (int i = 0; i < 60; i++)
        {
            double mid = (lo + hi) / 2;
            double angle = lobe.OpeningCrankDeg + mid * lobe.DurationCrankDeg;
            double value = lobe.ValveLiftAtCrankDeg(angle) / lobe.MaximumValveLiftM;
            if (rising ? value < target : value > target) lo = mid; else hi = mid;
        }
        return (lo + hi) / 2;
    }
}

public sealed record CamContactSample(double CamAngleDeg, double XMetres, double YMetres,
    double PitchCurvatureRadiusM, double PressureAngleDeg, bool UndercutRisk);

public sealed record CamContactAnalysis(IReadOnlyList<CamContactSample> Samples, double MinimumCurvatureRadiusM,
    double MaximumPressureAngleDeg, bool UndercutRisk, string? Limitation);

public static class CamContactGeometry
{
    public static CamContactAnalysis Analyze(CamLobeDesign lobe, int samples = 1440)
    {
        lobe.Validate();
        if (lobe.Mechanism == ValveMechanism.RockerArm)
            throw new NotSupportedException("El contacto CAD de balancín requiere posición 2D de pivote y eje de árbol; esta versión solo exporta seguidores radiales directos.");
        if (samples is < 360 or > 14400) throw new ArgumentOutOfRangeException(nameof(samples));
        double h = 2 * Math.PI / samples;
        double[] r = new double[samples];
        double[] rp = new double[samples];
        for (int i = 0; i < samples; i++) r[i] = lobe.BaseCircleRadiusM +
            (lobe.Follower == FollowerKind.Roller ? lobe.RollerRadiusM : 0) + lobe.CrankLiftAtCamDeg(i * 720.0 / samples);
        var xSurface = new double[samples]; var ySurface = new double[samples];
        for (int i = 0; i < samples; i++)
            rp[i] = (r[(i + 1) % samples] - r[(i - 1 + samples) % samples]) / (2 * h);
        for (int i = 0; i < samples; i++)
        {
            double theta = i * h, radius = r[i], slope = rp[i];
            if (lobe.Follower == FollowerKind.FlatTappet)
            {
                xSurface[i] = radius * Math.Sin(theta) + slope * Math.Cos(theta);
                ySurface[i] = radius * Math.Cos(theta) - slope * Math.Sin(theta);
            }
            else
            {
                double normalScale = Math.Sqrt(radius * radius + slope * slope);
                double nx = radius / normalScale * Math.Cos(theta) + slope / normalScale * Math.Sin(theta);
                double ny = radius / normalScale * Math.Sin(theta) - slope / normalScale * Math.Cos(theta);
                xSurface[i] = radius * Math.Cos(theta) - lobe.RollerRadiusM * nx;
                ySurface[i] = radius * Math.Sin(theta) - lobe.RollerRadiusM * ny;
            }
        }
        var output = new CamContactSample[samples + 1];
        for (int i = 0; i < samples; i++)
        {
            int previous = (i - 1 + samples) % samples, next = (i + 1) % samples;
            double theta = i * h, radius = r[i], slope = rp[i];
            double curvature;
            bool undercut;
            if (lobe.Follower == FollowerKind.FlatTappet)
            {
                double dx = (xSurface[next] - xSurface[previous]) / (2 * h);
                double dy = (ySurface[next] - ySurface[previous]) / (2 * h);
                double ddx = (xSurface[next] - 2 * xSurface[i] + xSurface[previous]) / (h * h);
                double ddy = (ySurface[next] - 2 * ySurface[i] + ySurface[previous]) / (h * h);
                double cross = dx * ddy - dy * ddx;
                curvature = Math.Abs(cross) < 1e-24 ? double.PositiveInfinity :
                    Math.Pow(dx * dx + dy * dy, 1.5) / Math.Abs(cross);
                undercut = !double.IsFinite(curvature) || curvature < 1e-6;
            }
            else
            {
                double rpp = (r[next] - 2 * radius + r[previous]) / (h * h);
                double denominator = radius * radius + 2 * slope * slope - radius * rpp;
                curvature = denominator == 0 ? double.PositiveInfinity : Math.Pow(radius * radius + slope * slope, 1.5) / denominator;
                undercut = curvature <= lobe.RollerRadiusM || curvature <= 0;
            }
            double pressure = Math.Atan2(Math.Abs(slope), radius) * 180 / Math.PI;
            output[i] = new(theta * 180 / Math.PI, xSurface[i], ySurface[i], curvature, pressure, undercut);
        }
        output[^1] = output[0] with { CamAngleDeg = 360 };
        bool risk = output[..^1].Any(x => x.UndercutRisk);
        return new(Array.AsReadOnly(output), output[..^1].Where(p => double.IsFinite(p.PitchCurvatureRadiusM))
                .Min(p => p.PitchCurvatureRadiusM), output[..^1].Max(p => p.PressureAngleDeg), risk,
            risk ? lobe.Follower == FollowerKind.FlatTappet
                ? "La envolvente plana tiene curvatura degenerada en algún punto; revisar continuidad y superficie antes de fabricar."
                : "La curvatura del pitch curve no supera el radio del rodillo en toda la vuelta; riesgo de socavado geométrico." : null);
    }
}
