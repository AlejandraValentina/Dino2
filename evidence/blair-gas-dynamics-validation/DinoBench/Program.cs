using System.Globalization;
using Dino2.Core.GasDynamics;

// P0/P1 bench for Blair (1996) gas-dynamics validation.
// Modes:
//   boundary                      P0: Dino PortBoundary vs GPB published tables
//   qubsp --case out|in [opts]    P1: QUB SP single-pulse transient (no engine)
// Options (qubsp): --cells N --scheme muscl|first --cd x --tau-ms x
//   --shape slider|smooth|linear --patm Pa --tend s --out file.csv
// This program only *calls* existing Dino2.Core components; it does not
// modify solver behaviour.
var gas = new GasEquation(1);
double[] pure = [1.0];
const double P0 = 101325.0;
string mode = args.Length > 0 ? args[0] : "boundary";
if (mode == "boundary") return Boundary();
if (mode == "qubsp") return QubSp();
if (mode == "probe")
{
    // Single port evaluation: cylinder 1.5 bar vs pipe 1.0 bar, still, 293 K.
    var cv = new double[gas.Size]; var pv = new double[gas.Size];
    var cs = gas.Encode(cv, pure, 150000, 293, 0, 0);
    var ps = gas.Encode(pv, pure, 100000, 293, 0, 0);
    double total = Math.PI / 4 * 0.025 * 0.025;
    var flux = new double[gas.Size];
    foreach (double frac in new[] { 0.01, 0.105, 0.5, 1.0 })
    {
        PortBoundary.DirectionalFlux(gas, total, frac * total, cv, cs, pv, ps, flux, 0.85, 0.85, out var tr);
        Console.WriteLine(FormattableString.Invariant(
            $"frac={frac:R} flux0={flux[0]:R} kg/s throatMass={tr!.Value.ThroatMassKgPerS:R} regime={tr.Value.Regime} pt={tr.Value.ThroatPressurePa:R} Mt={tr.Value.ThroatMach:R} mixedP={tr.Value.MixedPressurePa:R}"));
    }
    return 0;
}
if (mode == "probe2")
{
    const double L = 5.901, D = 0.025;
    double api = Math.PI / 4 * D * D;
    var mesh = new DuctMesh(new DuctGeometry(L, D, D, 256), gas, DuctScheme.Muscl, boundedPassiveTag: true);
    var ghost = new double[gas.Size];
    var ambient = gas.Encode(ghost, pure, 100000, 293, 0, 0);
    var y = new double[mesh.Size];
    for (int i = 0; i < 256; i++) gas.Encode(y.AsSpan(i * gas.Size, gas.Size), pure, 100000, 293, 0, 0);
    var cyl = new double[gas.Size];
    gas.Encode(cyl, pure, 150000, 293, 0, 0);
    var dy = new double[y.Length]; var dcyl = new double[cyl.Length];
    var edge = new double[gas.Size]; var outer = new double[gas.Size]; var inner = new double[gas.Size];
    mesh.Prepare(y);
    var left = mesh.BoundaryState(y, false, edge);
    ReservoirBoundary.Flux(gas, ExteriorBoundary.PressureReservoir, ghost, ambient, edge, left, outer);
    for (int k = 0; k < gas.Size; k++) outer[k] *= mesh.ReservoirArea;
    var right = mesh.BoundaryState(y, true, edge);
    var cs = gas.Decode(cyl);
    double aperture = Opening(0.0008, 0.008, "slider") * api;
    PortBoundary.DirectionalFlux(gas, mesh.ValveArea, aperture, cyl, cs, edge, right, inner, 0.85, 0.85, out var tr);
    Console.WriteLine(FormattableString.Invariant($"aperture={aperture:R} frac={Opening(0.0008, 0.008, "slider"):R} inner0={inner[0]:R} regime={tr!.Value.Regime} pt={tr.Value.ThroatPressurePa:R} mixed={tr.Value.MixedPressurePa:R} edgeP={gas.Decode(edge).Pressure:R} rightU={right.Velocity:R} ValveArea={mesh.ValveArea:R} ReservoirArea={mesh.ReservoirArea:R}"));
    return 0;
}
Console.Error.WriteLine("unknown mode: " + mode);
return 2;

string Opt(string name, string fallback) =>
    Array.IndexOf(args, "--" + name) is var i and >= 0 && i + 1 < args.Length ? args[i + 1] : fallback;
double OptD(string name, double fallback) => double.Parse(Opt(name, fallback.ToString("R", CultureInfo.InvariantCulture)), CultureInfo.InvariantCulture);
int OptI(string name, int fallback) => int.Parse(Opt(name, fallback.ToString()), CultureInfo.InvariantCulture);

// ---------------- P0: GPB boundary tables through Dino PortBoundary ----------------
int Boundary()
{
    Console.WriteLine("case,dir,regimeDino,mdotDino_g_s,mdotGPB_g_s,ptDino_ratio,ptGPB_ratio,MtDino,MtGPB,ps2Dino_ratio,ps2GPB_ratio,flowFromReservoir");
    // Outflow (Table 2.16): p1ratio, T1C, purity, dtmm, Cd, pi2 | Pr2,Ps2,Ts2C,Pt,TtC,m,Ct,Mt,Cs2
    var outflow = new (int no, double p1, double t1, int pur, double dt, double cd, double ps2r, double ts2, double cs2, double pt, double mt, double m)[]
    {
        (1, 5.0, 1000, 0, 3, 0.90, 1.0351, 999.9, 18.25, 2.676, 1.0, 3.54),
        (2, 5.0, 1000, 1, 3, 0.90, 1.0360, 999.9, 18.01, 2.641, 1.0, 3.66),
        (3, 1.8, 500, 0, 25, 0.75, 1.554, 486.4, 175.4, 1.319, 0.69, 85.7),
        (4, 1.8, 500, 0, 25, 0.75, 1.672, 492.5, 130.5, 1.546, 0.48, 68.1),
        (5, 1.8, 500, 0, 25, 0.75, 1.392, 479.9, 213.5, 1.025, 0.945, 94.3),
    };
    foreach (var c in outflow)
    {
        double at = Math.PI / 4 * Math.Pow(c.dt / 1000, 2);
        double a2 = Math.PI / 4 * Math.Pow(30.0 / 1000, 2);
        var cylVals = new double[gas.Size]; var pipeVals = new double[gas.Size];
        var cyl = gas.Encode(cylVals, pure, c.p1 * P0, c.t1 + 273.15, 0, 0);
        // Dino frame: pipe flow away from reservoir into pipe is negative (CouplingChecks).
        var pipe = gas.Encode(pipeVals, pure, c.ps2r * P0, c.ts2 + 273.15, -c.cs2, 0);
        var flux = new double[gas.Size];
        double pMixed = PortBoundary.DirectionalFlux(gas, a2, at, cylVals, cyl, pipeVals, pipe, flux, c.cd, c.cd, out var tr);
        string thermo = c.pur == 1 ? "air" : "air-vs-GPB-exhaust(gamma1.36,R300)";
        Console.WriteLine(FormattableString.Invariant(
            $"{c.no},outflow({thermo}),{tr?.Regime},{-tr!.Value.ThroatMassKgPerS * 1000:F3},{c.m:F2},{tr.Value.ThroatPressurePa / P0:F4},{c.pt:F3},{tr.Value.ThroatMach:F3},{c.mt:F3},{pMixed / P0:F4},{c.ps2r:F3},{tr.Value.FlowFromReservoir}"));
    }
    // Inflow (Table 2.17): No, T02C, pi2 | Ps2, Ts2C, Pt, TtC, m, Ct, Mt, Cs2 ; p1=0.65, dt=20, Cd=0.75
    var inflow = new (int no, double t02, double ps2r, double ts2, double cs2, double mt, double m)[]
    {
        (1, 70, 0.801, 48.9, 58.0, 0.578, 36.0),
        (3, 70, 0.698, 36.5, 37.4, 0.338, 21.1),
        (2, 70, 1.095, 78.9, 73.8, 0.921, 57.3),
        (4, 40, 1.095, 48.2, 70.5, 0.921, 60.0),
    };
    foreach (var c in inflow)
    {
        double at = Math.PI / 4 * Math.Pow(20.0 / 1000, 2);
        double a2 = Math.PI / 4 * Math.Pow(30.0 / 1000, 2);
        var cylVals = new double[gas.Size]; var pipeVals = new double[gas.Size];
        var cyl = gas.Encode(cylVals, pure, 0.65 * P0, c.t02 + 273.15, 0, 0);
        var pipe = gas.Encode(pipeVals, pure, c.ps2r * P0, c.ts2 + 273.15, c.cs2, 0);
        var flux = new double[gas.Size];
        double pMixed = PortBoundary.DirectionalFlux(gas, a2, at, cylVals, cyl, pipeVals, pipe, flux, c.cdForInflow(), c.cdForInflow(), out var tr);
        Console.WriteLine(FormattableString.Invariant(
            $"{c.no},inflow,{tr?.Regime},{tr!.Value.ThroatMassKgPerS * 1000:F3}(signedDino),{c.m:F2},{tr.Value.ThroatPressurePa / P0:F4},0.650,{tr.Value.ThroatMach:F3},{c.mt:F3},{pMixed / P0:F4},{c.ps2r:F3},{tr.Value.FlowFromReservoir}"));
    }
    // Inversion probes (no GPB table case reverses): strong incident wave vs weak reservoir.
    Probe("inv1_cyl0.9bar_pipeCompression", 0.9 * P0, 500, 1.3 * P0, 400, +150, 25, 0.75);
    Probe("inv2_cyl1.2bar_pipeSuction", 1.2 * P0, 500, 0.7 * P0, 400, -200, 25, 0.75);
    return 0;

    void Probe(string name, double pRes, double tRes, double pPipe, double tPipe, double uPipe, double dtmm, double cd)
    {
        double at = Math.PI / 4 * Math.Pow(dtmm / 1000, 2);
        double a2 = Math.PI / 4 * Math.Pow(30.0 / 1000, 2);
        var rv = new double[gas.Size]; var pv = new double[gas.Size];
        var res = gas.Encode(rv, pure, pRes, tRes, 0, 0);
        var pipe = gas.Encode(pv, pure, pPipe, tPipe, uPipe, 0);
        var flux = new double[gas.Size];
        PortBoundary.DirectionalFlux(gas, a2, at, rv, res, pv, pipe, flux, cd, cd, out var tr);
        Console.WriteLine(FormattableString.Invariant(
            $"{name},probe,{tr?.Regime},{tr!.Value.ThroatMassKgPerS * 1000:F3},-,{tr.Value.ThroatPressurePa / P0:F4},-,{tr.Value.ThroatMach:F3},-,{tr.Value.MixedPressurePa / P0:F4},-,{tr.Value.FlowFromReservoir}"));
    }
}

// ---------------- P1: QUB SP single pulse ----------------
int QubSp()
{
    bool outflow = Opt("case", "out") != "in";
    int cells = OptI("cells", 256);
    var scheme = Opt("scheme", "muscl") == "first" ? DuctScheme.FirstOrder : DuctScheme.Muscl;
    double cd = OptD("cd", 0.85);
    double tau = OptD("tau-ms", 8.0) / 1000;
    string shape = Opt("shape", "slider");
    double patm = OptD("patm", 100000.0);
    double tend = OptD("tend", 0.06);
    string outFile = Opt("out", "");
    double rough = OptD("rough-um", 0.0) * 1e-6;
    const double L = 5.901, D = 0.025, Vcyl = 912e-6;
    double api = Math.PI / 4 * D * D;
    var geometry = new DuctGeometry(L, D, D, cells);
    if (rough > 0) geometry = geometry with { Wall = new DuctWall(rough, null) };
    var mesh = new DuctMesh(geometry, gas, scheme, boundedPassiveTag: true);
    var ghost = new double[gas.Size];
    var ambient = gas.Encode(ghost, pure, patm, 293, 0, 0);
    var y = new double[mesh.Size];
    for (int i = 0; i < cells; i++)
        gas.Encode(y.AsSpan(i * gas.Size, gas.Size), pure, patm, 293, 0, 0);
    var cyl = new double[gas.Size];
    double pCyl0 = outflow ? 1.5 * patm : 0.8 * patm;
    var cylState0 = gas.Encode(cyl, pure, pCyl0, 293, 0, 0);
    double rhoCyl0 = cylState0.Density;
    var y1 = new double[y.Length]; var cyl1 = new double[cyl.Length];
    var dy = new double[y.Length]; var dcyl = new double[cyl.Length];
    var dy1 = new double[y.Length]; var dcyl1 = new double[cyl.Length];
    var edge = new double[gas.Size]; var outer = new double[gas.Size]; var inner = new double[gas.Size];
    int st1 = (int)((L - 0.317) / mesh.Dx), st2 = (int)((L - 3.691) / mesh.Dx);
    double mouthIntegral = 0;
    var rows = new System.Text.StringBuilder();
    rows.AppendLine("t_s,p_cyl_Pa,p_station1_Pa,p_station2_Pa,rho_cyl,aperture_frac");
    double t = 0; int steps = 0;
    double peak1 = outflow ? double.NegativeInfinity : double.PositiveInfinity, tPeak1 = 0;
    double peak2 = outflow ? double.NegativeInfinity : double.PositiveInfinity, tPeak2 = 0;
    double ret1 = outflow ? double.PositiveInfinity : double.NegativeInfinity, tRet1 = 0;
    while (t < tend)
    {
        double dt = .45 * Rate(t, y, cyl, dy, dcyl);
        if (!(dt > 0) || double.IsInfinity(dt)) throw new Exception("nonpositive dt");
        double mouth0 = outer[0];
        for (int i = 0; i < y.Length; i++) y1[i] = y[i] + .5 * dt * dy[i];
        for (int i = 0; i < cyl.Length; i++) cyl1[i] = cyl[i] + .5 * dt * dcyl[i];
        double dt2 = .45 * Rate(t + .5 * dt, y1, cyl1, dy1, dcyl1);
        dt = Math.Min(dt, 2 * dt2);
        for (int i = 0; i < y.Length; i++) y[i] += dt * dy1[i];
        for (int i = 0; i < cyl.Length; i++) cyl[i] += dt * dcyl1[i];
        mouthIntegral += dt * outer[0]; // outer at midpoint stage approximates integral of inflow at mouth
        t += dt; steps++;
        var cs = gas.Decode(cyl);
        double p1 = gas.Decode(y.AsSpan(st1 * gas.Size, gas.Size)).Pressure;
        double p2 = gas.Decode(y.AsSpan(st2 * gas.Size, gas.Size)).Pressure;
        rows.Append(FormattableString.Invariant($"{t:R},{cs.Pressure:R},{p1:R},{p2:R},{cs.Density:R},{Opening(t, tau, shape):F6}\n"));
        if (outflow ? p1 > peak1 : p1 < peak1) { peak1 = p1; tPeak1 = t; }
        if (outflow ? p2 > peak2 : p2 < peak2) { peak2 = p2; tPeak2 = t; }
        if (t > 0.02 && (outflow ? p1 < ret1 : p1 > ret1)) { ret1 = p1; tRet1 = t; }
        if (steps > 2_000_000) throw new Exception("step cap");
    }
    var csEnd = gas.Decode(cyl);
    double pipeMass = 0;
    for (int i = 0; i < cells; i++) pipeMass += y.AsSpan(i * gas.Size, gas.Size).ToArray().Sum(v => 0) + gas.Decode(y.AsSpan(i * gas.Size, gas.Size)).Density * mesh.Volume(i);
    double cylMass0 = rhoCyl0 * Vcyl, pipeMass0 = patm / (287 * 293) * (Math.PI / 4 * D * D * L);
    double balance = (csEnd.Density * Vcyl + pipeMass) - (cylMass0 + pipeMass0 + mouthIntegral);
    Console.WriteLine(FormattableString.Invariant(
        $"case={(outflow ? "out" : "in")} cells={cells} scheme={scheme} cd={cd:R} tau_ms={tau * 1000:R} shape={shape} patm={patm:R} rough_um={rough * 1e6:R} steps={steps}"));
    Console.WriteLine(FormattableString.Invariant($"mass_ratio_final_initial={csEnd.Density / rhoCyl0:F6} (Blair meas {(outflow ? 0.866 : 1.311):F3})"));
    Console.WriteLine(FormattableString.Invariant($"p_cyl_final_ratio={csEnd.Pressure / patm:F4} T_cyl_final_K={csEnd.Temperature:F2}"));
    Console.WriteLine(FormattableString.Invariant($"station1_peak_ratio={peak1 / patm:F4} at t={tPeak1:F5} (Blair outflow 1.308@0.00384 / inflow 0.864@0.004)"));
    Console.WriteLine(FormattableString.Invariant($"station2_peak_ratio={peak2 / patm:F4} at t={tPeak2:F5} (Blair outflow 1.290 / inflow 0.871)"));
    Console.WriteLine(FormattableString.Invariant($"station1_return_extremum_ratio={ret1 / patm:F4} at t={tRet1:F5} (Blair outflow t=0.0382 / inflow t=0.0383)"));
    Console.WriteLine(FormattableString.Invariant($"mass_balance_residual_kg={balance:E3} mouth_integral_kg={mouthIntegral:F6}"));
    if (outFile.Length > 0) File.WriteAllText(outFile, rows.ToString());
    return 0;

    double Rate(double tt, double[] yy, double[] cc, double[] dyy, double[] dcc)
    {
        mesh.Prepare(yy);
        var left = mesh.BoundaryState(yy, false, edge);
        ReservoirBoundary.Flux(gas, ExteriorBoundary.PressureReservoir, ghost, ambient, edge, left, outer);
        for (int k = 0; k < gas.Size; k++) outer[k] *= mesh.ReservoirArea;
        var right = mesh.BoundaryState(yy, true, edge);
        var cs = gas.Decode(cc);
        double aperture = Opening(tt, tau, shape) * api;
        PortBoundary.DirectionalFlux(gas, mesh.ValveArea, aperture, cc, cs, edge, right, inner, cd, cd, out _);
        dcc[0] = inner[0] / Vcyl;
        dcc[gas.Energy] = inner[gas.Energy] / Vcyl;
        dcc[gas.Tag] = inner[gas.Tag] / Vcyl;
        dcc[gas.Momentum] = 0;
        return mesh.Rates(yy, dyy, outer, inner);
    }
}

static double Opening(double t, double tau, string shape)
{
    if (t <= 0 || t >= tau || tau <= 0) return 0;
    double u = t / tau; // 0..1 over whole event; peak at u=0.5 for tent/slider
    double s = u < .5 ? 1 - 2 * u : 2 * u - 1; // offset/D: 1->0->1
    return shape switch
    {
        "linear" => u < .5 ? 2 * u : 2 - 2 * u,
        "smooth" => u < .5 ? Smooth(2 * u) : Smooth(2 - 2 * u),
        _ => Slider(s),
    };
    static double Smooth(double x) => x * x * (3 - 2 * x);
    static double Slider(double d) => d >= 1 ? 0 : (2 / Math.PI) * (Math.Acos(d) - d * Math.Sqrt(1 - d * d));
}

static class InflowExt
{
    public static double cdForInflow(this (int no, double t02, double ps2r, double ts2, double cs2, double mt, double m) c) => 0.75;
}
