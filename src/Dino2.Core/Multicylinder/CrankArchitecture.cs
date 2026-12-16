using Dino2.Core.FourStroke;

namespace Dino2.Core.Multicylinder;

/// <summary>Disposición de cilindros representada por <see cref="MulticylinderArchitecture"/>.</summary>
public enum CrankLayout { Inline, V, Boxer, W }

/// <summary>
/// Un cilindro dentro de una arquitectura de cigüeñal. Coordenadas: eje del
/// cigüeñal = Z (estaciones axiales), plano de giro = X-Y con +Y vertical.
/// `AxisFromVerticalDeg` δ es el ángulo del eje del cilindro desde +Y hacia +X;
/// `CrankPhaseDeg` φ es el ángulo del pin en θ=0 medido igual (desde +Y hacia
/// +X). El PMS propio ocurre cuando ψ = θ+φ−δ ≡ 0. `PinGroupId` identifica
/// pines compartidos (misma muñequilla, dos bielas). `RotatingUnbalanceKgM` es
/// el momento rotante desequilibrado declarado de esa muñequilla (kg·m), cero
/// por defecto: no se deriva de ninguna geometría de contrapeso.
/// </summary>
public sealed record ArchitectureCylinder(double AxisFromVerticalDeg, double CrankPhaseDeg,
    double AxialStationM, double ReciprocatingMassKg, double RotatingUnbalanceKgM = 0, string? PinGroupId = null)
{
    internal void Validate()
    {
        if (!double.IsFinite(AxisFromVerticalDeg + CrankPhaseDeg + AxialStationM + ReciprocatingMassKg + RotatingUnbalanceKgM) ||
            ReciprocatingMassKg < 0 || RotatingUnbalanceKgM < 0)
            throw new ArgumentException("Cilindro de arquitectura inválido (ángulos finitos, masas no negativas).");
    }
}

/// <summary>Estado instantáneo por cilindro a un ángulo de cigüeñal.</summary>
public sealed record ArchitectureCylinderState(int Cylinder, double CrankAngleRelativeToOwnTdcDeg,
    double TravelFromTdcM, double AxisVelocityMPerS, double AxisAccelerationMPerS2,
    double InertiaForceAlongAxisN, double InertiaTorqueNm,
    double ForceX_N, double ForceY_N, double MomentX_Nm, double MomentY_Nm)
{
    /// <summary>Fuerza de gas opcional declarada por el llamante (a lo largo del eje, +alejándose de la culata).</summary>
    public double GasForceAlongAxisN { get; init; }
    public double GasTorqueNm { get; init; }
}

/// <summary>
/// Resumen de equilibrado en un barrido de 360°: máximos de los resultantes
/// vectoriales primario (armónico 1), secundario (armónico 2) y total exacto,
/// más el momento de vuelco máximo. Cada máximo se da en N con las masas
/// declaradas y relativo a la amplitud primaria de **un** cilindro
/// (`m₁·r·ω²` del cilindro 1): la normalización explícita que frames auditados
/// anteriores no declaraban (véase la evidencia 1.3, corrección del informe V4).
/// </summary>
public sealed record ArchitectureBalance(double Rpm, double PrimaryMaxN, double SecondaryMaxN,
    double FourthMaxN, double TotalMaxN, double PrimaryRelativeToSingleCylinder,
    double SecondaryRelativeToSingleCylinder, double TotalRelativeToSingleCylinder,
    double RockingMomentMaxNm, double InertiaTorqueMinNm, double InertiaTorqueMaxNm,
    IReadOnlyList<double> FiringEventsDeg, IReadOnlyList<double> FiringIntervalsDeg, IReadOnlyList<int> FiringOrder)
{
    /// <summary>Fases de encendido 2T (PMS propio) relativas al cilindro 1, en numeración física.</summary>
    public IReadOnlyList<double> FiringPhases2T { get; init; } = [];
    /// <summary>Amplitud primaria de un cilindro de referencia m₁·r·ω² [N] usada en las razones relativas.</summary>
    public double SingleCylinderPrimaryAmplitudeN { get; init; }
}

/// <summary>
/// Arquitectura mecánica multicilíndrica (en línea, V, bóxer): fases de pistón,
/// encendidos 2T y orden, fuerzas de inercia primarias/secundarias (proyección
/// de Fourier exacta de la cinemática biela-manivela), fuerza y par totales
/// exactos, momentos de desequilibrio sobre el origen del cigüeñal y par
/// instantáneo por cilindro. Es cinemática/dinámica de sólidos rígidos:
/// **no** es cálculo estructural, de fatiga ni certificación del cigüeñal.
/// </summary>
public sealed record MulticylinderArchitecture(CrankLayout Layout, double BankAngleDeg,
    IReadOnlyList<ArchitectureCylinder> Cylinders)
{
    public int Count => Cylinders.Count;

    public void Validate()
    {
        if (Cylinders is null || Cylinders.Count is < 2 or > 16 || !Enum.IsDefined(Layout) ||
            !double.IsFinite(BankAngleDeg) || BankAngleDeg < 0 || BankAngleDeg > 180)
            throw new ArgumentException("Arquitectura: 2–16 cilindros y ángulo de bancada en [0,180]°.");
        foreach (var cylinder in Cylinders) cylinder?.Validate();
        if (Layout == CrankLayout.Inline && Cylinders.Any(c => Math.Abs(Wrap180(c.AxisFromVerticalDeg)) > 1e-9))
            throw new ArgumentException("Una arquitectura en línea exige ejes verticales (δ=0).");
        if (Layout == CrankLayout.V && Cylinders.Any(c =>
                Math.Abs(Math.Abs(Wrap180(c.AxisFromVerticalDeg)) - BankAngleDeg / 2) > 1e-9))
            throw new ArgumentException("En una V, cada eje debe estar a ±bancada/2 de la vertical.");
        if (Layout == CrankLayout.Boxer && Cylinders.Any(c =>
                Math.Abs(Math.Abs(Wrap180(c.AxisFromVerticalDeg)) - 90) > 1e-9))
            throw new ArgumentException("En un bóxer, los ejes son horizontales enfrentados (δ=±90°).");
        if (Layout == CrankLayout.W)
        {
            // Legacy record carries a single angle; a W is accepted when its axes
            // are symmetric about the vertical in 3 or 4 rows (the generalized
            // model in GeneralizedArchitecture carries both W angles explicitly).
            var axes = Cylinders.Select(c => Math.Round(Wrap180(c.AxisFromVerticalDeg), 9)).Distinct().Order().ToArray();
            bool symmetric = axes.Length is 3 or 4 && axes.Zip(axes.Reverse()).All(p => Math.Abs(p.First + p.Second) < 1e-9);
            if (!symmetric)
                throw new ArgumentException("En una W (modelo legacy), los ejes deben ser simétricos en 3 o 4 filas.");
        }
    }

    /// <summary>En línea con encendidos 2T uniformes: PMS propios separados 360/n.</summary>
    public static MulticylinderArchitecture InlineEvenFiring2T(int cylinders, double reciprocatingMassKg,
        double stationPitchM = .06)
    {
        if (cylinders is < 2 or > 16) throw new ArgumentOutOfRangeException(nameof(cylinders));
        var result = new List<ArchitectureCylinder>();
        for (int i = 0; i < cylinders; i++)
            result.Add(new(0, -i * 360.0 / cylinders, i * stationPitchM, reciprocatingMassKg));
        return new(CrankLayout.Inline, 0, result);
    }

    /// <summary>
    /// V con `cylindersPerBank` por bancada. `pinPhasesDeg` da una fase por
    /// muñequilla en orden axial (con pines compartidos hay una muñequilla por
    /// pareja de bancada; sin compartir, una por cilindro en orden
    /// bancada-izquierda/bancada-derecha alternado por estación). Las estaciones
    /// axiales se asignan equiespaciadas con el paso dado a cada cilindro físico.
    /// </summary>
    public static MulticylinderArchitecture Vee(int cylindersPerBank, double bankAngleDeg,
        IReadOnlyList<double> pinPhasesDeg, bool sharedPins, double reciprocatingMassKg, double stationPitchM = .06)
    {
        if (cylindersPerBank < 1 || pinPhasesDeg is null || pinPhasesDeg.Count == 0)
            throw new ArgumentOutOfRangeException(nameof(pinPhasesDeg));
        var result = new List<ArchitectureCylinder>();
        int station = 0;
        if (sharedPins)
        {
            if (pinPhasesDeg.Count != cylindersPerBank)
                throw new ArgumentException("Con pines compartidos se requiere una fase por pareja de bancada.");
            for (int pair = 0; pair < cylindersPerBank; pair++)
                foreach (double axis in new[] { -bankAngleDeg / 2, bankAngleDeg / 2 })
                {
                    result.Add(new(axis, pinPhasesDeg[pair], station * stationPitchM, reciprocatingMassKg,
                        0, $"pin-{pair + 1}"));
                    station++;
                }
        }
        else
        {
            if (pinPhasesDeg.Count != 2 * cylindersPerBank)
                throw new ArgumentException("Sin pines compartidos se requiere una fase por cilindro.");
            int pin = 0;
            for (int k = 0; k < cylindersPerBank; k++)
                foreach (double axis in new[] { -bankAngleDeg / 2, bankAngleDeg / 2 })
                {
                    result.Add(new(axis, pinPhasesDeg[pin++], station * stationPitchM, reciprocatingMassKg));
                    station++;
                }
        }
        return new(CrankLayout.V, bankAngleDeg, result);
    }

    /// <summary>
    /// Bóxer verdadero: cilindros horizontales enfrentados con pines
    /// independientes; los pines de una pareja enfrentada difieren 180°, de modo
    /// que ambos pistones están en PMS (o en PMI) a la vez y se mueven en
    /// espejo. Esto lo distingue de una V de 180° con pin compartido, donde la
    /// pareja comparte muñequilla y los pistones se mueven en la misma
    /// dirección espacial (uno en PMS cuando el otro está en PMI). La versión
    /// 1.3 asignaba la misma fase a ambos lados: era cinemáticamente una V180,
    /// no un bóxer; se corrige en 1.4 (véase REGRESION.md). `pinPhasesDeg`
    /// da la fase del pin del lado δ=−90° de cada pareja.
    /// </summary>
    public static MulticylinderArchitecture Boxer(int opposedPairs, IReadOnlyList<double> pinPhasesDeg,
        double reciprocatingMassKg, double stationPitchM = .06)
    {
        if (opposedPairs < 1 || pinPhasesDeg is null || pinPhasesDeg.Count != opposedPairs)
            throw new ArgumentException("El bóxer requiere una fase por pareja enfrentada.");
        var result = new List<ArchitectureCylinder>();
        int station = 0;
        for (int pair = 0; pair < opposedPairs; pair++)
        {
            result.Add(new(-90.0, pinPhasesDeg[pair], station++ * stationPitchM, reciprocatingMassKg,
                0, $"pin-{pair + 1}-a"));
            result.Add(new(90.0, pinPhasesDeg[pair] + 180, station++ * stationPitchM, reciprocatingMassKg,
                0, $"pin-{pair + 1}-b"));
        }
        return new(CrankLayout.Boxer, 180, result);
    }

    internal static double Wrap360(double angle) => ((angle % 360) + 360) % 360;
    internal static double Wrap180(double angle) => Wrap360(angle + 180) - 180;

    /// <summary>Ángulo de encendido 2T (PMS propio) de cada cilindro, no decreciente por cilindro físico.</summary>
    public double[] FiringEventsDeg()
    {
        Validate();
        return Cylinders.Select(c => Wrap360(c.AxisFromVerticalDeg - c.CrankPhaseDeg)).ToArray();
    }

    /// <summary>
    /// Fases <see cref="FiringPhases"/> equivalentes, relativas al cilindro 1,
    /// para cualquier número de cilindros (≤16). Desde 1.4 los encendidos
    /// simultáneos (intervalo 0°, p. ej. un pin compartido de V4 2T) son
    /// representables y se conservan como fases duplicadas.
    /// </summary>
    public FiringPhases FiringPhases2T()
    {
        double[] events = FiringEventsDeg();
        double[] offsets = events.Select(e => Wrap360(e - events[0])).ToArray();
        var phases = FiringPhases.FromList(offsets);
        phases.Validate(360);
        return phases;
    }

    internal static double TravelFromTdc(CylinderGeometry g, double psiRad)
    {
        double r = g.StrokeM / 2, sin = Math.Sin(psiRad);
        return r * (1 - Math.Cos(psiRad)) + g.RodLengthM - Math.Sqrt(g.RodLengthM * g.RodLengthM - r * r * sin * sin);
    }

    internal static double TravelDerivativePerRad(CylinderGeometry g, double psiRad)
    {
        double r = g.StrokeM / 2, sin = Math.Sin(psiRad), cos = Math.Cos(psiRad);
        double d = Math.Sqrt(g.RodLengthM * g.RodLengthM - r * r * sin * sin);
        return r * sin + r * r * sin * cos / d;
    }

    internal static double TravelSecondDerivativePerRad2(CylinderGeometry g, double psiRad)
    {
        double r = g.StrokeM / 2, sin = Math.Sin(psiRad), cos = Math.Cos(psiRad);
        double d = Math.Sqrt(g.RodLengthM * g.RodLengthM - r * r * sin * sin);
        // ds/dψ = r·sinψ + r²·sinψ·cosψ/D ; derivación analítica término a término.
        return r * cos + r * r * (Math.Cos(2 * psiRad) / d + Math.Pow(r * sin * cos, 2) / (d * d * d));
    }

    /// <summary>
    /// Estado a un ángulo global θ. `gasForceAlongAxisN`, si se declara por
    /// cilindro, es una fuerza a lo largo del eje (+alejándose de la culata) en
    /// función del ángulo global; su par conjugado es F·ds/dψ.
    /// </summary>
    public IReadOnlyList<ArchitectureCylinderState> At(CylinderGeometry geometry, double crankAngleDeg, int rpm,
        IReadOnlyList<Func<double, double>>? gasForceAlongAxisN = null)
    {
        Validate();
        if (geometry is null || rpm <= 0) throw new ArgumentException("Geometría y régimen positivos requeridos.");
        double omega = rpm * 2 * Math.PI / 60;
        var states = new ArchitectureCylinderState[Count];
        for (int i = 0; i < Count; i++)
        {
            var c = Cylinders[i];
            double psiDeg = Wrap180(crankAngleDeg + c.CrankPhaseDeg - c.AxisFromVerticalDeg);
            double psi = psiDeg * Math.PI / 180;
            double ds = TravelDerivativePerRad(geometry, psi);
            double d2s = TravelSecondDerivativePerRad2(geometry, psi);
            double accel = omega * omega * d2s;
            double axisRad = c.AxisFromVerticalDeg * Math.PI / 180;
            double ex = Math.Sin(axisRad), ey = Math.Cos(axisRad);
            double forceAlong = -c.ReciprocatingMassKg * accel;
            double gas = gasForceAlongAxisN is null ? 0 : gasForceAlongAxisN[i](crankAngleDeg);
            // Momento sobre el origen del cigüeñal: posición del pin × fuerza total en el pin.
            double pinRad = (crankAngleDeg + c.CrankPhaseDeg) * Math.PI / 180;
            double r = geometry.StrokeM / 2;
            double px = r * Math.Sin(pinRad), py = r * Math.Cos(pinRad), pz = c.AxialStationM;
            double fx = (forceAlong + gas) * ex, fy = (forceAlong + gas) * ey;
            double mx = py * 0 - pz * fy, my = pz * fx - px * 0;
            states[i] = new(i + 1, psiDeg, TravelFromTdc(geometry, psi), omega * ds, accel,
                forceAlong, forceAlong * ds, fx, fy, mx, my)
            { GasForceAlongAxisN = gas, GasTorqueNm = gas * ds };
        }
        return states;
    }

    /// <summary>Barrido de un giro: resultantes por armónicos (Fourier exacta), total exacto y momentos.</summary>
    public ArchitectureBalance Sweep(CylinderGeometry geometry, int rpm, int samples = 720)
    {
        Validate();
        if (samples < 36) throw new ArgumentOutOfRangeException(nameof(samples));
        double omega = rpm * 2 * Math.PI / 60;
        double r = geometry.StrokeM / 2;
        // Amplitudes armónicas 1/2/4 de la aceleración exacta por cilindro (misma
        // geometría para todos): a(ψ)=Σ A_k cos(kψ), k impar-par por simetría par.
        double Harmonic(int k)
        {
            double sum = 0;
            for (int j = 0; j < samples; j++)
            {
                double psi = 2 * Math.PI * j / samples;
                sum += TravelSecondDerivativePerRad2(geometry, psi) * Math.Cos(k * psi);
            }
            return 2 * sum / samples;
        }
        double a1 = Harmonic(1), a2 = Harmonic(2), a4 = Harmonic(4);
        double primaryMax = 0, secondaryMax = 0, fourthMax = 0, totalMax = 0, rockingMax = 0;
        double torqueMin = double.PositiveInfinity, torqueMax = double.NegativeInfinity;
        for (int j = 0; j < samples; j++)
        {
            double theta = 360.0 * j / samples;
            var states = At(geometry, theta, rpm);
            double p1x = 0, p1y = 0, p2x = 0, p2y = 0, p4x = 0, p4y = 0, fx = 0, fy = 0, mx = 0, my = 0, tq = 0;
            for (int i = 0; i < Count; i++)
            {
                var c = Cylinders[i];
                double psi = (theta + c.CrankPhaseDeg - c.AxisFromVerticalDeg) * Math.PI / 180;
                double axisRad = c.AxisFromVerticalDeg * Math.PI / 180;
                double ex = Math.Sin(axisRad), ey = Math.Cos(axisRad);
                double m = c.ReciprocatingMassKg * omega * omega;
                p1x += -m * a1 * Math.Cos(psi) * ex; p1y += -m * a1 * Math.Cos(psi) * ey;
                p2x += -m * a2 * Math.Cos(2 * psi) * ex; p2y += -m * a2 * Math.Cos(2 * psi) * ey;
                p4x += -m * a4 * Math.Cos(4 * psi) * ex; p4y += -m * a4 * Math.Cos(4 * psi) * ey;
                fx += states[i].ForceX_N; fy += states[i].ForceY_N;
                mx += states[i].MomentX_Nm; my += states[i].MomentY_Nm;
                tq += states[i].InertiaTorqueNm;
                if (c.RotatingUnbalanceKgM > 0)
                {
                    double pinRad = (theta + c.CrankPhaseDeg) * Math.PI / 180;
                    double rot = c.RotatingUnbalanceKgM * omega * omega;
                    fx += rot * Math.Sin(pinRad); fy += rot * Math.Cos(pinRad);
                }
            }
            primaryMax = Math.Max(primaryMax, Math.Sqrt(p1x * p1x + p1y * p1y));
            secondaryMax = Math.Max(secondaryMax, Math.Sqrt(p2x * p2x + p2y * p2y));
            fourthMax = Math.Max(fourthMax, Math.Sqrt(p4x * p4x + p4y * p4y));
            totalMax = Math.Max(totalMax, Math.Sqrt(fx * fx + fy * fy));
            rockingMax = Math.Max(rockingMax, Math.Sqrt(mx * mx + my * my));
            torqueMin = Math.Min(torqueMin, tq); torqueMax = Math.Max(torqueMax, tq);
        }
        double[] events = FiringEventsDeg();
        double[] sorted = events.Order().ToArray();
        var intervals = new List<double>();
        for (int i = 1; i < sorted.Length; i++) intervals.Add(sorted[i] - sorted[i - 1]);
        intervals.Add(360 - (sorted[^1] - sorted[0]));
        int[] order = events.Select((e, i) => (e, i)).OrderBy(t => t.e).Select(t => t.i + 1).ToArray();
        double single = Cylinders[0].ReciprocatingMassKg * r * omega * omega;
        double[] offsets = events.Select(e => Wrap360(e - events[0])).ToArray();
        return new(rpm, primaryMax, secondaryMax, fourthMax, totalMax,
            single > 0 ? primaryMax / single : 0, single > 0 ? secondaryMax / single : 0,
            single > 0 ? totalMax / single : 0, rockingMax, torqueMin, torqueMax,
            sorted, intervals, order)
        { FiringPhases2T = offsets, SingleCylinderPrimaryAmplitudeN = single };
    }
}
