namespace Dino2.Core.Multicylinder;

/// <summary>
/// Template factories on the generalized architecture (1.4 §4–6). Templates
/// only fill the general structure; every field stays editable afterwards
/// (per cylinder geometry, masses, stations, pin phases and firing order).
/// Numbering convention: cylinders are numbered in physical list order —
/// interleaved by station across banks/rows — and firing orders below refer
/// to that numbering. Default template geometry/mass are example values,
/// declared as parameters so no engine is invented silently.
///
/// Firing-order defaults are generic even-firing orders derived from the
/// corresponding inline pattern (not manufacturer claims), except the
/// SSP-248 W12 sequence used by its explicit split-pin example. Other W
/// templates do not infer split-pin geometry from a firing lattice.
/// </summary>
public static class GeneralizedTemplates
{
    /// <summary>Counts with dedicated default firing orders.</summary>
    private static readonly Dictionary<int, int[]> InlineOrders = new()
    {
        [2] = [1, 2],
        [3] = [1, 2, 3],
        [4] = [1, 3, 4, 2],
        [5] = [1, 2, 4, 5, 3],
        [6] = [1, 5, 3, 6, 2, 4],
        [8] = [1, 5, 4, 8, 6, 3, 7, 2],
        [12] = [1, 5, 3, 6, 2, 4, 7, 11, 9, 12, 8, 10],
        [16] = [1, 5, 4, 8, 6, 3, 7, 2, 9, 13, 12, 16, 14, 11, 15, 10]
    };

    /// <summary>Default even firing order for an inline count (table, else a coprime stride).</summary>
    public static int[] DefaultInlineOrder(int cylinders)
    {
        if (InlineOrders.TryGetValue(cylinders, out var order)) return order.ToArray();
        static int Gcd(int a, int b) => b == 0 ? a : Gcd(b, a % b);
        int step = Enumerable.Range(2, cylinders).Where(s => Gcd(s, cylinders) == 1)
            .OrderByDescending(s => Math.Abs(s - cylinders / 2.0)).First();
        return Enumerable.Range(0, cylinders).Select(i => i * step % cylinders + 1).ToArray();
    }

    private static double Wrap360(double angle) => MulticylinderArchitecture.Wrap360(angle);

    private static void ValidateOrder(IReadOnlyList<int>? order, int cylinders)
    {
        if (order is null) return;
        if (order.Count != cylinders || order.Order().SequenceEqual(Enumerable.Range(1, cylinders)) is false)
            throw new ArgumentException($"El orden de encendido debe ser una permutación de 1..{cylinders}.");
    }

    /// <summary>Slots (absolute firing angles) from a firing order, even spacing.</summary>
    private static double[] SlotsFromOrder(IReadOnlyList<int> order, int period)
    {
        var slots = new double[order.Count];
        for (int position = 0; position < order.Count; position++)
            slots[order[position] - 1] = position * (double)period / order.Count;
        return slots;
    }

    /// <summary>
    /// Cycle phases from mechanical TDC residues. 2T: residue itself (simultaneous
    /// events kept). 4T: try to place every cylinder on the even slot lattice
    /// (residue or residue+360); failing that, alternate turns in residue order
    /// and report the resulting irregular intervals through the architecture.
    /// </summary>
    private static double[] AssignCyclePhases(IReadOnlyList<double> residues, int period)
    {
        if (period == 360) return residues.ToArray();
        int n = residues.Count;
        double interval = 720.0 / n;
        foreach (double anchor in residues.Distinct().Order())
        {
            var slots = new double[n];
            var used = new bool[n];
            bool ok = true;
            for (int k = 0; k < n && ok; k++)
            {
                double target = anchor + k * interval;
                if (target >= 720) target -= 720;
                int found = -1;
                for (int i = 0; i < n; i++)
                {
                    if (used[i]) continue;
                    if (Math.Abs(MulticylinderArchitecture.Wrap180(residues[i] - target)) < 1e-9 ||
                        Math.Abs(MulticylinderArchitecture.Wrap180(residues[i] + 360 - target)) < 1e-9 ||
                        Math.Abs(MulticylinderArchitecture.Wrap180(residues[i] - 360 - target)) < 1e-9)
                    { found = i; break; }
                }
                if (found < 0) { ok = false; break; }
                used[found] = true;
                slots[found] = target;
            }
            if (ok) return slots;
        }
        // Fallback: alternate the two turns in residue order (crossplane-like).
        var result = new double[n];
        var occurrence = new Dictionary<double, int>();
        foreach (int i in residues.Select((r, idx) => idx).OrderBy(i => residues[i]).ThenBy(i => i))
        {
            double key = Math.Round(residues[i], 9);
            int count = occurrence.GetValueOrDefault(key);
            occurrence[key] = count + 1;
            result[i] = residues[i] + (count % 2) * 360;
        }
        return result;
    }

    private static GeneralizedCylinder Cylinder(int number, string bank, string row, string station, string pin,
        double axis, double phase, double z, double bore, double stroke, double rod, double mass, double rot,
        double cyclePhase) =>
        new($"C{number:00}", bank, row, station, pin, axis, phase, z, bore, stroke, rod, mass, rot, cyclePhase);

    /// <summary>Inline template (L2…L16 in the verified catalogue; any count ≤32 structurally).</summary>
    public static GeneralizedArchitecture Inline(int cylinders, int cyclePeriodDeg = 720,
        double boreM = .08, double strokeM = .08, double rodM = .135, double reciprocatingMassKg = .3,
        double stationPitchM = .06, IReadOnlyList<int>? firingOrder = null)
    {
        if (cylinders is < 2 or > 16) throw new ArgumentOutOfRangeException(nameof(cylinders), "Plantillas en línea verificadas: 2–16 cilindros.");
        ValidateOrder(firingOrder, cylinders);
        var order = firingOrder ?? DefaultInlineOrder(cylinders);
        double[] slots = SlotsFromOrder(order, cyclePeriodDeg);
        var result = new List<GeneralizedCylinder>();
        for (int i = 0; i < cylinders; i++)
        {
            double phase = Wrap360(0 - slots[i]);
            result.Add(Cylinder(i + 1, "B1", "R1", $"S{i + 1}", $"pin-{i + 1}", 0, phase,
                i * stationPitchM, boreM, strokeM, rodM, reciprocatingMassKg, 0, slots[i]));
        }
        var architecture = new GeneralizedArchitecture(GeneralizedLayout.Inline, 0, 0, PinMode.Independent,
            cyclePeriodDeg, 0, result);
        architecture.Validate();
        return architecture;
    }

    /// <summary>
    /// V template (V2…V16). Independent pins: even firing from the firing order
    /// (default: inline pattern of one bank, banks interleaved). Shared pins:
    /// pin phases per station (default crossplane-like sequence −k·360/n),
    /// firing phases derived mechanically (2T keeps simultaneity; 4T tries the
    /// even lattice, e.g. a 90° crossplane V8). Split pins: one throw per
    /// station carrying angularly split rod journals (phase per cylinder
    /// derived from its firing slot; splitPinOffsetDeg is the declared nominal
    /// magnitude, e.g. the VW Γ−interval value).
    /// </summary>
    public static GeneralizedArchitecture Vee(int cylinders, double bankAngleDeg, PinMode pinMode = PinMode.Independent,
        int cyclePeriodDeg = 720, double boreM = .08, double strokeM = .08, double rodM = .135,
        double reciprocatingMassKg = .3, double stationPitchM = .06, IReadOnlyList<int>? firingOrder = null,
        IReadOnlyList<double>? pinPhasesDeg = null, double splitPinOffsetDeg = 0)
    {
        if (cylinders is < 2 or > 16 || cylinders % 2 != 0)
            throw new ArgumentOutOfRangeException(nameof(cylinders), "La V requiere un número par de cilindros (2–16).");
        int perBank = cylinders / 2;
        double[] axes = [-bankAngleDeg / 2, bankAngleDeg / 2];
        var draft = new List<(string Bank, string Row, string Station, string Pin, double Axis, double Z)>();
        for (int station = 0; station < perBank; station++)
            for (int side = 0; side < 2; side++)
                draft.Add((side == 0 ? "B1" : "B2", side == 0 ? "R1" : "R2", $"S{station + 1}",
                    $"pin-{station + 1}", axes[side], draft.Count * stationPitchM));
        return FinishBanked(GeneralizedLayout.Vee, cylinders, bankAngleDeg, 0, pinMode, cyclePeriodDeg,
            splitPinOffsetDeg, draft, boreM, strokeM, rodM, reciprocatingMassKg, firingOrder, pinPhasesDeg, perBank);
    }

    /// <summary>
    /// True boxer template (B2…B12): opposed cylinders of a pair have
    /// independent pins 180° apart, so the pair is at TDC simultaneously and
    /// mirrors. Firing slots: left bank in inline order, then right bank
    /// shifted one turn (4T even intervals; 2T pairs fire simultaneously).
    /// </summary>
    public static GeneralizedArchitecture Boxer(int cylinders, int cyclePeriodDeg = 720,
        double boreM = .08, double strokeM = .08, double rodM = .135, double reciprocatingMassKg = .3,
        double stationPitchM = .06, IReadOnlyList<int>? firingOrder = null)
    {
        if (cylinders is < 2 or > 12 || cylinders % 2 != 0)
            throw new ArgumentOutOfRangeException(nameof(cylinders), "El bóxer en catálogo requiere un número par de cilindros (2–12).");
        ValidateOrder(firingOrder, cylinders);
        int pairs = cylinders / 2;
        // Mechanical construction first: opposed pins differ 180°, so each pair
        // shares its TDC residue. 4T then assigns the two turns to reach even
        // firing (a provided order must respect the residue lattice); 2T keeps
        // simultaneous pair firing.
        var phases = new double[cylinders];
        var residues = new double[cylinders];
        for (int station = 0; station < pairs; station++)
        {
            double left = Wrap360(-station * 360.0 / pairs);
            phases[station * 2] = left;
            phases[station * 2 + 1] = Wrap360(left + 180);
            residues[station * 2] = Wrap360(-90 - left);
            residues[station * 2 + 1] = Wrap360(90 - phases[station * 2 + 1]);
        }
        double[] slots;
        if (firingOrder is not null && cyclePeriodDeg == 720)
        {
            slots = SlotsFromOrder(firingOrder, cyclePeriodDeg);
            for (int i = 0; i < cylinders; i++)
                if (Math.Abs(MulticylinderArchitecture.Wrap180(slots[i] - residues[i])) > 1e-9)
                    throw new ArgumentException("El orden de encendido no es compatible con los pines de un bóxer verdadero (parejas enfrentadas en espejo).");
        }
        else slots = AssignCyclePhases(residues, cyclePeriodDeg);
        var result = new List<GeneralizedCylinder>();
        for (int station = 0; station < pairs; station++)
            for (int side = 0; side < 2; side++)
            {
                int index = station * 2 + side;
                double axis = side == 0 ? -90 : 90;
                result.Add(Cylinder(index + 1, side == 0 ? "B1" : "B2", $"R{station + 1}", $"S{station + 1}",
                    $"pin-{index + 1}", axis, phases[index], index * stationPitchM,
                    boreM, strokeM, rodM, reciprocatingMassKg, 0, slots[index]));
            }
        var architecture = new GeneralizedArchitecture(GeneralizedLayout.Boxer, 180, 0, PinMode.Independent,
            cyclePeriodDeg, 0, result);
        architecture.Validate();
        return architecture;
    }

    /// <summary>
    /// W template of `cylindersPerRow` stations × 4 rows (W8/W12/W16):
    /// two VR macro-banks (main angle Γ, inner row angle γ). Rows in δ order:
    /// −Γ/2−γ/2, −Γ/2+γ/2, +Γ/2−γ/2, +Γ/2+γ/2. This is not a plain V12: four
    /// distinct rows, tandem axial offsets between rows, and pin groups per
    /// station (independent by default; shared available; explicit split pins
    /// are supported only by the dedicated W12 reference template).
    /// </summary>
    public static GeneralizedArchitecture W(int cylindersPerRow, double mainBankAngleDeg = 72,
        double innerRowAngleDeg = 15, PinMode pinMode = PinMode.Independent, int cyclePeriodDeg = 720,
        double boreM = .08, double strokeM = .08, double rodM = .135, double reciprocatingMassKg = .3,
        double stationPitchM = .06, double rowAxialOffsetM = .0125,
        IReadOnlyList<int>? firingOrder = null, IReadOnlyList<double>? pinPhasesDeg = null,
        double splitPinOffsetDeg = 12)
    {
        if (cylindersPerRow is < 2 or > 4)
            throw new ArgumentOutOfRangeException(nameof(cylindersPerRow), "W en catálogo: W8 (2/fila), W12 (3/fila) o W16 (4/fila).");
        if (pinMode == PinMode.SplitPin)
        {
            if (cylindersPerRow != 3 || cyclePeriodDeg != 720 || Math.Abs(mainBankAngleDeg - 72) > 1e-9 ||
                Math.Abs(innerRowAngleDeg - 15) > 1e-9 || Math.Abs(splitPinOffsetDeg - 12) > 1e-9 ||
                Math.Abs(rowAxialOffsetM - .0125) > 1e-9 ||
                firingOrder is not null || pinPhasesDeg is not null)
                throw new NotSupportedException("Split-pin explícito disponible solo para W12 4T genérico Γ=72°, γ=15°, split 12°, offset axial por fila 12.5 mm y orden SSP 248.");
            return W12SplitPin(boreM, strokeM, rodM, reciprocatingMassKg, stationPitchM, rowAxialOffsetM);
        }
        double[] axes = [-mainBankAngleDeg / 2 - innerRowAngleDeg / 2, -mainBankAngleDeg / 2 + innerRowAngleDeg / 2,
            mainBankAngleDeg / 2 - innerRowAngleDeg / 2, mainBankAngleDeg / 2 + innerRowAngleDeg / 2];
        var draft = new List<(string Bank, string Row, string Station, string Pin, double Axis, double Z)>();
        for (int station = 0; station < cylindersPerRow; station++)
            for (int row = 0; row < 4; row++)
                draft.Add((row < 2 ? "B1" : "B2", $"R{row + 1}", $"S{station + 1}", $"pin-{station + 1}",
                    axes[row], station * stationPitchM + row * rowAxialOffsetM));
        return FinishBanked(GeneralizedLayout.W, 4 * cylindersPerRow, mainBankAngleDeg, innerRowAngleDeg,
            pinMode, cyclePeriodDeg, splitPinOffsetDeg, draft, boreM, strokeM, rodM, reciprocatingMassKg,
            firingOrder, pinPhasesDeg, cylindersPerRow);
    }

    /// <summary>W8 representative template (Γ=72°, γ=15°); split-pin geometry is not inferred here.</summary>
    public static GeneralizedArchitecture W8(PinMode pinMode = PinMode.Independent, int cyclePeriodDeg = 720) =>
        W(2, 72, 15, pinMode, cyclePeriodDeg, splitPinOffsetDeg: -18);

    /// <summary>W12 representative template (Γ=72°, γ=15°, split +12° in split-pin mode).</summary>
    public static GeneralizedArchitecture W12(PinMode pinMode = PinMode.Independent, int cyclePeriodDeg = 720) =>
        cyclePeriodDeg == 720 && pinMode == PinMode.SplitPin
            ? W12SplitPin()
            : W(3, 72, 15, pinMode, cyclePeriodDeg, splitPinOffsetDeg: 12);

    /// <summary>
    /// Generic, SSP-248-geometry W12 crankshaft example. Each of six throws
    /// connects two rod journals at a 12° phase split and ±12.5 mm axial offset.
    /// The cylinder-to-journal allocation is inferred from the documented SSP
    /// firing sequence; this is a coherent reference model, not a production
    /// crankshaft drawing or a dimensional reconstruction of an Audi engine.
    /// </summary>
    private static GeneralizedArchitecture W12SplitPin(double bore = .08, double stroke = .08,
        double rod = .135, double mass = .3, double stationPitch = .06, double axialOffset = .0125)
    {
        const double gamma = 72, inner = 15, split = 12;
        int[] order = [1, 12, 5, 8, 3, 10, 6, 7, 2, 11, 4, 9];
        var pairRows = new (int LowRow, int HighRow)[] { (0, 2), (1, 3), (0, 2), (1, 3), (0, 2), (1, 3) };
        double[] axes = [-43.5, -28.5, 28.5, 43.5];
        var cylinders = new GeneralizedCylinder[12];
        var pins = new List<CrankPinAssembly>(6);
        for (int p = 0; p < 6; p++)
        {
            int station = p / 2;
            var (lowRow, highRow) = pairRows[p];
            int firstId = order[2 * p], secondId = order[2 * p + 1];
            double firstEvent = 60.0 * (2 * p), secondEvent = firstEvent + 60;
            double firstPhase = Wrap360(axes[lowRow] - firstEvent);
            double secondPhase = Wrap360(axes[highRow] - secondEvent);
            double zLow = station * stationPitch + lowRow * axialOffset;
            double zHigh = station * stationPitch + highRow * axialOffset;
            string pinId = $"throw-{p + 1}";
            cylinders[firstId - 1] = Cylinder(firstId, lowRow < 2 ? "B1" : "B2", $"R{lowRow + 1}",
                $"S{station + 1}", pinId, axes[lowRow], firstPhase, zLow, bore, stroke, rod, mass, 0, firstEvent);
            cylinders[secondId - 1] = Cylinder(secondId, highRow < 2 ? "B1" : "B2", $"R{highRow + 1}",
                $"S{station + 1}", pinId, axes[highRow], secondPhase, zHigh, bore, stroke, rod, mass, 0, secondEvent);
            double centerPhase = Wrap360(firstPhase + split / 2);
            double centerZ = .5 * (zLow + zHigh);
            pins.Add(new(pinId, centerPhase, centerZ,
            [
                new($"C{firstId:00}", -split / 2, -axialOffset),
                new($"C{secondId:00}", split / 2, axialOffset)
            ]));
        }
        var architecture = new GeneralizedArchitecture(GeneralizedLayout.W, gamma, inner, PinMode.SplitPin,
            720, split, cylinders) { CrankPins = pins };
        architecture.Validate();
        return architecture;
    }

    /// <summary>W16 representative template (Γ=90°, γ=15°), not a manufacturer claim; split-pin geometry is not inferred.</summary>
    public static GeneralizedArchitecture W16(PinMode pinMode = PinMode.Independent, int cyclePeriodDeg = 720) =>
        W(4, 90, 15, pinMode, cyclePeriodDeg, splitPinOffsetDeg: 90 - 720.0 / 16);

    /// <summary>Three-bank W (e.g. 3 banks × 4 = W12): rows at −Γ/2, 0, +Γ/2.</summary>
    public static GeneralizedArchitecture ThreeBankW(int cylindersPerBank, double totalBankAngleDeg = 120,
        PinMode pinMode = PinMode.Independent, int cyclePeriodDeg = 720,
        double boreM = .08, double strokeM = .08, double rodM = .135, double reciprocatingMassKg = .3,
        double stationPitchM = .06, IReadOnlyList<int>? firingOrder = null,
        IReadOnlyList<double>? pinPhasesDeg = null, double splitPinOffsetDeg = 0)
    {
        if (cylindersPerBank is < 2 or > 5)
            throw new ArgumentOutOfRangeException(nameof(cylindersPerBank), "Tres bancadas: 2–5 cilindros por bancada (catálogo: W12 ×4).");
        double[] axes = [-totalBankAngleDeg / 2, 0, totalBankAngleDeg / 2];
        var draft = new List<(string Bank, string Row, string Station, string Pin, double Axis, double Z)>();
        for (int station = 0; station < cylindersPerBank; station++)
            for (int row = 0; row < 3; row++)
                draft.Add((row == 0 ? "B1" : row == 1 ? "B2" : "B3", $"R{row + 1}", $"S{station + 1}",
                    $"pin-{station + 1}", axes[row], draft.Count * stationPitchM));
        return FinishBanked(GeneralizedLayout.W, 3 * cylindersPerBank, totalBankAngleDeg, 0,
            pinMode, cyclePeriodDeg, splitPinOffsetDeg, draft, boreM, strokeM, rodM, reciprocatingMassKg,
            firingOrder, pinPhasesDeg, cylindersPerBank);
    }

    private static GeneralizedArchitecture FinishBanked(GeneralizedLayout layout, int cylinders, double bankAngle,
        double innerAngle, PinMode pinMode, int cyclePeriod, double splitOffset,
        List<(string Bank, string Row, string Station, string Pin, double Axis, double Z)> draft,
        double bore, double stroke, double rod, double mass, IReadOnlyList<int>? firingOrder,
        IReadOnlyList<double>? pinPhasesDeg, int stations)
    {
        ValidateOrder(firingOrder, cylinders);
        int rowsPerStation = cylinders / stations;
        double PhaseFor(int index, double axis, double slot)
        {
            // NOTE: SplitPinOffsetDeg is not used here. This derives crank
            // phases from the firing lattice, then groups rods by station;
            // it does not construct a split-pin crankshaft. Keeping this
            // distinction explicit avoids treating a firing order as a pin
            // drawing. A physical split-pin template needs a row-to-journal
            // map and a validated signed pin offset before it can replace this.
            if (pinMode != PinMode.Shared) return Wrap360(axis - slot);
            int station = index / rowsPerStation;
            double pinPhase = pinPhasesDeg is not null ? pinPhasesDeg[station] : Wrap360(-station * 360.0 / stations);
            return Wrap360(pinPhase);
        }
        double[] slots;
        if (pinMode != PinMode.Shared)
        {
            var order = firingOrder ?? InterleavedOrder(cylinders, stations, rowsPerStation);
            slots = SlotsFromOrder(order, cyclePeriod);
        }
        else
        {
            double[] residues = draft.Select((d, i) => Wrap360(d.Axis - PhaseFor(i, d.Axis, 0))).ToArray();
            slots = AssignCyclePhases(residues, cyclePeriod);
        }
        var result = new List<GeneralizedCylinder>();
        for (int i = 0; i < cylinders; i++)
        {
            var d = draft[i];
            string pin = pinMode == PinMode.Independent ? $"pin-{i + 1}" : d.Pin;
            result.Add(Cylinder(i + 1, d.Bank, d.Row, d.Station, pin, d.Axis, PhaseFor(i, d.Axis, slots[i]),
                d.Z, bore, stroke, rod, mass, 0, slots[i]));
        }
        var architecture = new GeneralizedArchitecture(layout, bankAngle, innerAngle, pinMode, cyclePeriod,
            pinMode == PinMode.SplitPin ? splitOffset : 0, result);
        architecture.Validate();
        return architecture;
    }

    /// <summary>Generic even order: inline station pattern, rows interleaved per station.</summary>
    private static int[] InterleavedOrder(int cylinders, int stations, int rowsPerStation)
    {
        int[] stationOrder = DefaultInlineOrder(stations);
        var order = new List<int>(cylinders);
        foreach (int station in stationOrder)
            for (int row = 0; row < rowsPerStation; row++)
                order.Add((station - 1) * rowsPerStation + row + 1);
        return order.ToArray();
    }
}
