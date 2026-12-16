using Dino2.Core.FourStroke;

namespace Dino2.Core.Multicylinder;

/// <summary>Disposition of a <see cref="GeneralizedArchitecture"/>.</summary>
public enum GeneralizedLayout { Inline, Vee, Boxer, W }

/// <summary>
/// Crankpin arrangement. <see cref="Independent"/>: one pin per cylinder.
/// <see cref="Shared"/>: cylinders of a pin group share one crankpin (same
/// crank phase). <see cref="SplitPin"/>: cylinders share a pin group but each
/// rod journal is angularly offset (split-pin), as in VW W engines.
/// </summary>
public enum PinMode { Independent, Shared, SplitPin }

/// <summary>A connecting-rod journal belonging to one explicit crankpin throw.</summary>
public sealed record CrankPinJournal(string CylinderId, double AngularOffsetDeg, double AxialOffsetM);

/// <summary>Physical crankpin throw: master phase/axial center plus its rod journals.</summary>
public sealed record CrankPinAssembly(string Id, double MainPhaseDeg, double AxialCenterM,
    IReadOnlyList<CrankPinJournal> Journals);

/// <summary>
/// One cylinder of the generalized multicylinder model (Dino2 1.4 §5).
/// Coordinates follow the legacy convention: crank axis = Z (axial stations),
/// plane of rotation = X-Y with +Y up; the cylinder axis unit vector is
/// (sin δ, cos δ, 0) and the crankpin angle is measured the same way, so the
/// cylinder is at its own TDC when ψ = θ + φ − δ ≡ 0 (mod 360°).
/// <see cref="CyclePhaseDeg"/> is the absolute crank angle, inside the cycle
/// period (360° for 2T, 720° for 4T), of this cylinder's firing TDC; its
/// residue mod 360° must equal <see cref="MechanicalTdcDeg"/>. Geometry
/// (bore/stroke/rod), masses and axial station are per cylinder: no template
/// copy is imposed.
/// </summary>
public sealed record GeneralizedCylinder(
    string Id, string BankId, string RowId, string StationId, string PinGroupId,
    double AxisFromVerticalDeg, double CrankPhaseDeg, double AxialStationM,
    double BoreM, double StrokeM, double RodLengthM,
    double ReciprocatingMassKg, double RotatingUnbalanceKgM,
    double CyclePhaseDeg)
{
    /// <summary>Own-TDC crank angle (mod 360°): δ − φ.</summary>
    public double MechanicalTdcDeg => MulticylinderArchitecture.Wrap360(AxisFromVerticalDeg - CrankPhaseDeg);

    /// <summary>Kinematics geometry of this cylinder (compression ratio is not mechanical; pass the gas template's when converting).</summary>
    public CylinderGeometry Geometry(double compressionRatio = 10) =>
        new(BoreM, StrokeM, RodLengthM, compressionRatio);

    public double DisplacementM3 => Math.PI / 4 * BoreM * BoreM * StrokeM;
}

/// <summary>Instantaneous state of one generalized cylinder (rigid-body kinematics; not structural analysis).</summary>
public sealed record GeneralizedCylinderState(int Cylinder, string Id, double CrankAngleRelativeToOwnTdcDeg,
    double TravelFromTdcM, double AxisVelocityMPerS, double AxisAccelerationMPerS2,
    double InertiaForceAlongAxisN, double InertiaTorqueNm,
    double ForceX_N, double ForceY_N, double MomentX_Nm, double MomentY_Nm, double MomentZ_Nm)
{
    /// <summary>Declared gas force along the cylinder axis (+away from the head), N.</summary>
    public double GasForceAlongAxisN { get; init; }
    /// <summary>Conjugate gas torque F·ds/dψ, N·m.</summary>
    public double GasTorqueNm { get; init; }
    /// <summary>Rotating-unbalance force components included in ForceX/Y, N.</summary>
    public double RotatingForceX_N { get; init; }
    public double RotatingForceY_N { get; init; }
}

/// <summary>
/// Balance summary of a 360° sweep (inertia forces are 360°-periodic even for
/// 4T). Maxima of the exact resultant and of its Fourier harmonics 1/2/4,
/// rocking moment about the crankshaft origin, and inertia torque range.
/// Relatives are normalized by one cylinder's primary amplitude m₁·r₁·ω²
/// (cylinder 1 of the architecture), as corrected for the V4 in 1.3.
/// </summary>
public sealed record GeneralizedBalance(double Rpm, double PrimaryMaxN, double SecondaryMaxN, double FourthMaxN,
    double TotalMaxN, double PrimaryRelativeToSingleCylinder, double SecondaryRelativeToSingleCylinder,
    double TotalRelativeToSingleCylinder, double RockingMomentMaxNm, double InertiaTorqueMinNm,
    double InertiaTorqueMaxNm, IReadOnlyList<double> FiringEventsDeg, IReadOnlyList<double> FiringIntervalsDeg,
    IReadOnlyList<int> FiringOrder)
{
    public double SingleCylinderPrimaryAmplitudeN { get; init; }
}

/// <summary>
/// Generalized multicylinder mechanics (1.4): any count (templates verify up
/// to 16; the structure imposes no count limit), inline/V/boxer/W layouts,
/// per-cylinder geometry and masses, shared/split/independent pins, editable
/// firing order with simultaneous events allowed, and exact rigid-body
/// kinematics (travel, velocity, acceleration, inertia forces, resultant
/// force/moments, harmonics, inertia torque). Gas forces enter only when the
/// caller declares them per cylinder. This is not structural, torsional,
/// fatigue or balance-certification analysis.
/// </summary>
public sealed record GeneralizedArchitecture(
    GeneralizedLayout Layout, double BankAngleDeg, double InnerRowAngleDeg, PinMode PinMode,
    int CyclePeriodDeg, double SplitPinOffsetDeg, IReadOnlyList<GeneralizedCylinder> Cylinders)
{
    /// <summary>Explicit master throw and per-rod split offsets when the template has a defined crankshaft.</summary>
    public IReadOnlyList<CrankPinAssembly> CrankPins { get; init; } = [];
    public int Count => Cylinders.Count;

    public void Validate()
    {
        if (Cylinders is null || Cylinders.Count is < 2 or > 32 || !Enum.IsDefined(Layout) ||
            !Enum.IsDefined(PinMode) || CyclePeriodDeg is not (360 or 720) ||
            !double.IsFinite(BankAngleDeg) || BankAngleDeg < 0 || BankAngleDeg > 180 ||
            !double.IsFinite(InnerRowAngleDeg) || InnerRowAngleDeg < 0 ||
            (BankAngleDeg > 0 && InnerRowAngleDeg >= BankAngleDeg) ||
            !double.IsFinite(SplitPinOffsetDeg))
            throw new ArgumentException("Arquitectura generalizada: 2–32 cilindros (plantillas verificadas hasta 16), ciclo 360/720 y ángulos válidos.");
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var c in Cylinders)
        {
            if (c is null || string.IsNullOrWhiteSpace(c.Id) || string.IsNullOrWhiteSpace(c.BankId) ||
                string.IsNullOrWhiteSpace(c.RowId) || string.IsNullOrWhiteSpace(c.StationId) ||
                string.IsNullOrWhiteSpace(c.PinGroupId) || !ids.Add(c.Id))
                throw new ArgumentException("Cada cilindro requiere Id/BankId/RowId/StationId/PinGroupId no vacíos y únicos.");
            double[] values = [c.AxisFromVerticalDeg, c.CrankPhaseDeg, c.AxialStationM, c.BoreM, c.StrokeM,
                c.RodLengthM, c.ReciprocatingMassKg, c.RotatingUnbalanceKgM, c.CyclePhaseDeg];
            if (values.Any(v => !double.IsFinite(v)) || c.BoreM <= 0 || c.StrokeM <= 0 ||
                c.RodLengthM <= c.StrokeM / 2 || c.ReciprocatingMassKg < 0 || c.RotatingUnbalanceKgM < 0)
                throw new ArgumentException($"Cilindro {c.Id}: geometría y masas inválidas (biela > radio de manivela).");
            if (c.CyclePhaseDeg < 0 || c.CyclePhaseDeg >= CyclePeriodDeg)
                throw new ArgumentException($"Cilindro {c.Id}: la fase de ciclo debe estar en [0, {CyclePeriodDeg}).");
            double residue = ((c.CyclePhaseDeg % 360) + 360) % 360;
            if (Math.Abs(MulticylinderArchitecture.Wrap180(residue - c.MechanicalTdcDeg)) > 1e-6)
                throw new ArgumentException($"Cilindro {c.Id}: CyclePhaseDeg y (δ−φ) no coinciden mod 360°.");
        }
        if (PinMode == PinMode.Independent && Cylinders.GroupBy(c => c.PinGroupId).Any(g => g.Count() > 1))
            throw new ArgumentException("Pines independientes: cada PinGroupId debe ser único por cilindro.");
        if (PinMode == PinMode.Shared)
            foreach (var group in Cylinders.GroupBy(c => c.PinGroupId))
                if (group.Any(c => Math.Abs(MulticylinderArchitecture.Wrap180(c.CrankPhaseDeg -
                        group.First().CrankPhaseDeg)) > 1e-9))
                    throw new ArgumentException($"Pin compartido {group.Key}: todos los cilindros deben tener la misma fase de muñequilla.");
        if (PinMode == PinMode.SplitPin)
        {
            if (CrankPins is null || CrankPins.Count == 0)
                throw new ArgumentException("Split-pin requiere ensambles explícitos de muñequilla y ojos de biela.");
            var cylinderById = Cylinders.ToDictionary(c => c.Id, StringComparer.Ordinal);
            var covered = new HashSet<string>(StringComparer.Ordinal);
            var pinIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (var pin in CrankPins)
            {
                if (pin is null || string.IsNullOrWhiteSpace(pin.Id) || !pinIds.Add(pin.Id) ||
                    !double.IsFinite(pin.MainPhaseDeg) || !double.IsFinite(pin.AxialCenterM) ||
                    pin.Journals is null || pin.Journals.Count != 2)
                    throw new ArgumentException("Cada split-pin requiere ID único, centro finito y dos ojos de biela explícitos.");
                foreach (var journal in pin.Journals)
                {
                    if (journal is null || !cylinderById.TryGetValue(journal.CylinderId, out var cylinder) ||
                        !covered.Add(journal.CylinderId) || !double.IsFinite(journal.AngularOffsetDeg) ||
                        !double.IsFinite(journal.AxialOffsetM) || cylinder.PinGroupId != pin.Id ||
                        Math.Abs(MulticylinderArchitecture.Wrap180(cylinder.CrankPhaseDeg -
                            (pin.MainPhaseDeg + journal.AngularOffsetDeg))) > 1e-8 ||
                        Math.Abs(cylinder.AxialStationM - (pin.AxialCenterM + journal.AxialOffsetM)) > 1e-9)
                        throw new ArgumentException($"Split-pin {pin.Id}: cilindro, fase o estación axial no coincide con el ojo de biela declarado.");
                }
                double angularSplit = Math.Abs(MulticylinderArchitecture.Wrap180(
                    pin.Journals[1].AngularOffsetDeg - pin.Journals[0].AngularOffsetDeg));
                if (Math.Abs(angularSplit - Math.Abs(SplitPinOffsetDeg)) > 1e-8 ||
                    Math.Abs(pin.Journals[0].AxialOffsetM + pin.Journals[1].AxialOffsetM) > 1e-9)
                    throw new ArgumentException($"Split-pin {pin.Id}: separación angular y simetría axial deben coincidir con el contrato de muñequilla.");
            }
            if (covered.Count != Count)
                throw new ArgumentException("Split-pin: todos los cilindros deben estar asociados exactamente a una muñequilla.");
        }
        switch (Layout)
        {
            case GeneralizedLayout.Inline:
                if (Cylinders.Any(c => Math.Abs(MulticylinderArchitecture.Wrap180(c.AxisFromVerticalDeg)) > 1e-9))
                    throw new ArgumentException("En línea: todos los ejes δ=0.");
                if (PinMode != PinMode.Independent)
                    throw new ArgumentException("En línea: cada cilindro tiene su propia muñequilla (pines independientes).");
                break;
            case GeneralizedLayout.Vee:
                if (Cylinders.Select(c => c.BankId).Distinct().Count() != 2 ||
                    Cylinders.Any(c => Math.Abs(Math.Abs(MulticylinderArchitecture.Wrap180(c.AxisFromVerticalDeg)) -
                        BankAngleDeg / 2) > 1e-9))
                    throw new ArgumentException("V: dos bancadas a ±bancada/2 de la vertical.");
                break;
            case GeneralizedLayout.Boxer:
                if (Cylinders.Select(c => c.BankId).Distinct().Count() != 2 ||
                    Cylinders.Any(c => Math.Abs(Math.Abs(MulticylinderArchitecture.Wrap180(c.AxisFromVerticalDeg)) - 90) > 1e-9))
                    throw new ArgumentException("Bóxer: dos bancadas horizontales enfrentadas (δ=±90°).");
                if (PinMode != PinMode.Independent)
                    throw new ArgumentException("Bóxer verdadero: pines independientes (un pin compartido a 180° es una V180, no un bóxer).");
                foreach (var pair in Cylinders.GroupBy(c => c.RowId))
                {
                    var members = pair.ToArray();
                    if (members.Length != 2 ||
                        Math.Abs(MulticylinderArchitecture.Wrap180(members[0].CrankPhaseDeg - members[1].CrankPhaseDeg) - 180) > 1e-6 &&
                        Math.Abs(Math.Abs(MulticylinderArchitecture.Wrap180(members[0].CrankPhaseDeg - members[1].CrankPhaseDeg)) - 180) > 1e-6)
                        throw new ArgumentException("Bóxer: cada pareja enfrentada (RowId) requiere dos cilindros con pines desfasados 180°.");
                }
                break;
            case GeneralizedLayout.W:
            {
                var axes = Cylinders.Select(c => Math.Round(MulticylinderArchitecture.Wrap180(c.AxisFromVerticalDeg), 9))
                    .Distinct().Order().ToArray();
                double[] Expected() => axes.Length == 4
                    ? [-BankAngleDeg / 2 - InnerRowAngleDeg / 2, -BankAngleDeg / 2 + InnerRowAngleDeg / 2,
                       BankAngleDeg / 2 - InnerRowAngleDeg / 2, BankAngleDeg / 2 + InnerRowAngleDeg / 2]
                    : [-BankAngleDeg / 2, 0, BankAngleDeg / 2];
                if (axes.Length is not (3 or 4) || !axes.SequenceEqual(Expected().Select(a => Math.Round(a, 9))))
                    throw new ArgumentException("W: 4 filas en ±bancada/2 ± fila-interna/2, o 3 bancadas en −bancada/2, 0, +bancada/2.");
                break;
            }
        }
    }

    /// <summary>Firing TDC offsets in the cycle (duplicates = simultaneous firing).</summary>
    public double[] FiringEventsDeg() => Cylinders.Select(c => c.CyclePhaseDeg).ToArray();

    /// <summary>Firing order (1-based physical numbering), stable for simultaneous events.</summary>
    public int[] FiringOrder() => Cylinders.Select((c, i) => (c.CyclePhaseDeg, i))
        .OrderBy(t => t.CyclePhaseDeg).ThenBy(t => t.i).Select(t => t.i + 1).ToArray();

    /// <summary>Cyclic firing intervals over the cycle period (0° for simultaneous pairs).</summary>
    public double[] FiringIntervalsDeg()
    {
        double[] sorted = FiringEventsDeg().Order().ToArray();
        var intervals = new List<double>();
        for (int i = 1; i < sorted.Length; i++) intervals.Add(sorted[i] - sorted[i - 1]);
        intervals.Add(CyclePeriodDeg - (sorted[^1] - sorted[0]));
        return intervals.ToArray();
    }

    /// <summary>Phases for the 4T coupled simulator (local 360° = firing TDC).</summary>
    public double[] SimulatorPhases4T() =>
        Cylinders.Select(c => WrapPeriod(c.CyclePhaseDeg - 360, CyclePeriodDeg)).ToArray();

    /// <summary>Phases for the 2T joint simulator, given each cylinder's exhaust-opening angle.</summary>
    public double[] SimulatorPhases2T(IReadOnlyList<double> exhaustOpenDegPerCylinder)
    {
        if (exhaustOpenDegPerCylinder.Count != Count) throw new ArgumentException("Se requieren los ángulos de apertura por cilindro.");
        return Cylinders.Select((c, i) => WrapPeriod(c.CyclePhaseDeg - 360 + exhaustOpenDegPerCylinder[i], 360)).ToArray();
    }

    internal static double WrapPeriod(double angle, double period)
    {
        double wrapped = ((angle % period) + period) % period;
        return wrapped < 1e-9 || period - wrapped < 1e-9 ? 0 : wrapped;
    }

    public GeneralizedArchitecture WithCylinder(int index, Func<GeneralizedCylinder, GeneralizedCylinder> edit) =>
        this with { Cylinders = Cylinders.Select((c, i) => i == index ? edit(c) : c).ToArray() };

    /// <summary>Same mechanics in the legacy record (single geometry applied by the caller in At/Sweep).</summary>
    public MulticylinderArchitecture ToLegacyArchitecture()
    {
        var legacyLayout = Layout switch
        {
            GeneralizedLayout.Inline => CrankLayout.Inline,
            GeneralizedLayout.Vee => CrankLayout.V,
            GeneralizedLayout.Boxer => CrankLayout.Boxer,
            _ => CrankLayout.W
        };
        double bank = Layout switch
        {
            GeneralizedLayout.Inline => 0,
            GeneralizedLayout.Boxer => 180,
            _ => BankAngleDeg
        };
        return new(legacyLayout, bank, Cylinders.Select(c => new ArchitectureCylinder(
            c.AxisFromVerticalDeg, c.CrankPhaseDeg, c.AxialStationM, c.ReciprocatingMassKg,
            c.RotatingUnbalanceKgM, c.PinGroupId)).ToArray());
    }

    /// <summary>Legacy architecture with one mechanics geometry per cylinder (cycle period must be declared).</summary>
    public static GeneralizedArchitecture FromLegacy(MulticylinderArchitecture legacy, double boreM,
        double strokeM, double rodM, int cyclePeriodDeg)
    {
        ArgumentNullException.ThrowIfNull(legacy);
        legacy.Validate();
        var layout = legacy.Layout switch
        {
            CrankLayout.Inline => GeneralizedLayout.Inline,
            CrankLayout.V => GeneralizedLayout.Vee,
            CrankLayout.Boxer => GeneralizedLayout.Boxer,
            _ => GeneralizedLayout.W
        };
        var pinMode = legacy.Cylinders.GroupBy(c => c.PinGroupId).Any(g => g.Count() > 1)
            ? PinMode.Shared : PinMode.Independent;
        double[] tdc = legacy.FiringEventsDeg();
        var cylinders = legacy.Cylinders.Select((c, i) => new GeneralizedCylinder(
            $"C{i + 1:00}", c.AxisFromVerticalDeg >= 0 ? "B2" : "B1",
            layout == GeneralizedLayout.Boxer ? $"R{i / 2 + 1}" : "R1", $"S{i / 2 + 1}",
            c.PinGroupId ?? $"pin-{i + 1}",
            c.AxisFromVerticalDeg, c.CrankPhaseDeg, c.AxialStationM,
            boreM, strokeM, rodM, c.ReciprocatingMassKg, c.RotatingUnbalanceKgM,
            cyclePeriodDeg == 720 && i % 2 == 1 ? tdc[i] + 360 : tdc[i])).ToArray();
        // The alternating +360 above is only a placeholder convention for 4T
        // legacy conversions; callers needing a specific firing turn must set
        // CyclePhaseDeg (and φ) explicitly through WithCylinder.
        var result = new GeneralizedArchitecture(layout, legacy.BankAngleDeg, 0, pinMode, cyclePeriodDeg, 0, cylinders);
        result.Validate();
        return result;
    }

    // --- exact slider-crank travel derivatives (same equations as the legacy model) ---

    private static double Travel(double strokeM, double rodM, double psiRad)
    {
        double r = strokeM / 2, sin = Math.Sin(psiRad);
        return r * (1 - Math.Cos(psiRad)) + rodM - Math.Sqrt(rodM * rodM - r * r * sin * sin);
    }

    private static double TravelD1(double strokeM, double rodM, double psiRad)
    {
        double r = strokeM / 2, sin = Math.Sin(psiRad), cos = Math.Cos(psiRad);
        double d = Math.Sqrt(rodM * rodM - r * r * sin * sin);
        return r * sin + r * r * sin * cos / d;
    }

    private static double TravelD2(double strokeM, double rodM, double psiRad)
    {
        double r = strokeM / 2, sin = Math.Sin(psiRad), cos = Math.Cos(psiRad);
        double d = Math.Sqrt(rodM * rodM - r * r * sin * sin);
        return r * cos + r * r * (Math.Cos(2 * psiRad) / d + Math.Pow(r * sin * cos, 2) / (d * d * d));
    }

    /// <summary>
    /// Instantaneous state at global crank angle θ. Declared gas forces (N
    /// along each cylinder axis, +away from the head) contribute their
    /// conjugate torque F·ds/dψ and their pin force/moment.
    /// </summary>
    public IReadOnlyList<GeneralizedCylinderState> At(double crankAngleDeg, int rpm,
        IReadOnlyList<Func<double, double>>? gasForceAlongAxisN = null)
    {
        Validate();
        if (rpm <= 0 || !double.IsFinite(crankAngleDeg)) throw new ArgumentException("Régimen y ángulo válidos requeridos.");
        double omega = rpm * 2 * Math.PI / 60;
        var states = new GeneralizedCylinderState[Count];
        for (int i = 0; i < Count; i++)
        {
            var c = Cylinders[i];
            double psiDeg = MulticylinderArchitecture.Wrap180(crankAngleDeg + c.CrankPhaseDeg - c.AxisFromVerticalDeg);
            double psi = psiDeg * Math.PI / 180;
            double ds = TravelD1(c.StrokeM, c.RodLengthM, psi);
            double accel = omega * omega * TravelD2(c.StrokeM, c.RodLengthM, psi);
            double axisRad = c.AxisFromVerticalDeg * Math.PI / 180;
            double ex = Math.Sin(axisRad), ey = Math.Cos(axisRad);
            double forceAlong = -c.ReciprocatingMassKg * accel;
            double gas = gasForceAlongAxisN is null ? 0 : gasForceAlongAxisN[i](crankAngleDeg);
            double r = c.StrokeM / 2;
            double pinRad = (crankAngleDeg + c.CrankPhaseDeg) * Math.PI / 180;
            double px = r * Math.Sin(pinRad), py = r * Math.Cos(pinRad), pz = c.AxialStationM;
            double rotX = c.RotatingUnbalanceKgM * omega * omega * Math.Sin(pinRad);
            double rotY = c.RotatingUnbalanceKgM * omega * omega * Math.Cos(pinRad);
            double fx = (forceAlong + gas) * ex + rotX, fy = (forceAlong + gas) * ey + rotY;
            states[i] = new(i + 1, c.Id, psiDeg, Travel(c.StrokeM, c.RodLengthM, psi),
                omega * ds, accel, forceAlong, forceAlong * ds, fx, fy,
                -pz * fy, pz * fx, px * fy - py * fx)
            {
                GasForceAlongAxisN = gas,
                GasTorqueNm = gas * ds,
                RotatingForceX_N = rotX,
                RotatingForceY_N = rotY
            };
        }
        return states;
    }

    /// <summary>360° sweep: exact resultant/moments plus exact Fourier projections (harmonics 1, 2, 4) per distinct geometry.</summary>
    public GeneralizedBalance Sweep(int rpm, int samples = 720)
    {
        Validate();
        if (samples < 36) throw new ArgumentOutOfRangeException(nameof(samples));
        if (rpm <= 0) throw new ArgumentException("Régimen positivo requerido.");
        double omega = rpm * 2 * Math.PI / 60;
        double Harmonic(GeneralizedCylinder c, int k)
        {
            double sum = 0;
            for (int j = 0; j < samples; j++)
            {
                double psi = 2 * Math.PI * j / samples;
                sum += TravelD2(c.StrokeM, c.RodLengthM, psi) * Math.Cos(k * psi);
            }
            return 2 * sum / samples;
        }
        var harmonics = Cylinders.Select(c => (Harmonic(c, 1), Harmonic(c, 2), Harmonic(c, 4),
            Cylinders[0].StrokeM == c.StrokeM && Cylinders[0].RodLengthM == c.RodLengthM)).ToArray();
        // Reuse the reference-geometry coefficients when geometries match exactly.
        var reference = (c: Cylinders[0], a1: harmonics[0].Item1, a2: harmonics[0].Item2, a4: harmonics[0].Item3);
        var coeffs = Cylinders.Select(c => c.StrokeM == reference.c.StrokeM && c.RodLengthM == reference.c.RodLengthM
            ? (reference.a1, reference.a2, reference.a4) : (Harmonic(c, 1), Harmonic(c, 2), Harmonic(c, 4))).ToArray();

        double primaryMax = 0, secondaryMax = 0, fourthMax = 0, totalMax = 0, rockingMax = 0, axisMomentMax = 0;
        double torqueMin = double.PositiveInfinity, torqueMax = double.NegativeInfinity;
        for (int j = 0; j < samples; j++)
        {
            double theta = 360.0 * j / samples;
            var states = At(theta, rpm);
            double p1x = 0, p1y = 0, p2x = 0, p2y = 0, p4x = 0, p4y = 0, fx = 0, fy = 0, mx = 0, my = 0, mz = 0, tq = 0;
            for (int i = 0; i < Count; i++)
            {
                var c = Cylinders[i];
                var (a1, a2, a4) = coeffs[i];
                double psi = (theta + c.CrankPhaseDeg - c.AxisFromVerticalDeg) * Math.PI / 180;
                double axisRad = c.AxisFromVerticalDeg * Math.PI / 180;
                double ex = Math.Sin(axisRad), ey = Math.Cos(axisRad);
                double m = c.ReciprocatingMassKg * omega * omega;
                p1x += -m * a1 * Math.Cos(psi) * ex; p1y += -m * a1 * Math.Cos(psi) * ey;
                p2x += -m * a2 * Math.Cos(2 * psi) * ex; p2y += -m * a2 * Math.Cos(2 * psi) * ey;
                p4x += -m * a4 * Math.Cos(4 * psi) * ex; p4y += -m * a4 * Math.Cos(4 * psi) * ey;
                fx += states[i].ForceX_N; fy += states[i].ForceY_N;
                mx += states[i].MomentX_Nm; my += states[i].MomentY_Nm; mz += states[i].MomentZ_Nm;
                tq += states[i].InertiaTorqueNm;
            }
            primaryMax = Math.Max(primaryMax, Math.Sqrt(p1x * p1x + p1y * p1y));
            secondaryMax = Math.Max(secondaryMax, Math.Sqrt(p2x * p2x + p2y * p2y));
            fourthMax = Math.Max(fourthMax, Math.Sqrt(p4x * p4x + p4y * p4y));
            totalMax = Math.Max(totalMax, Math.Sqrt(fx * fx + fy * fy));
            rockingMax = Math.Max(rockingMax, Math.Sqrt(mx * mx + my * my));
            axisMomentMax = Math.Max(axisMomentMax, Math.Abs(mz));
            torqueMin = Math.Min(torqueMin, tq); torqueMax = Math.Max(torqueMax, tq);
        }
        double single = Cylinders[0].ReciprocatingMassKg * Cylinders[0].StrokeM / 2 * omega * omega;
        return new(rpm, primaryMax, secondaryMax, fourthMax, totalMax,
            single > 0 ? primaryMax / single : 0, single > 0 ? secondaryMax / single : 0,
            single > 0 ? totalMax / single : 0, rockingMax, torqueMin, torqueMax,
            FiringEventsDeg(), FiringIntervalsDeg(), FiringOrder())
        { SingleCylinderPrimaryAmplitudeN = single };
    }
}
