using System.Globalization;
using Dino2.Core.GasDynamics;

// Isolated exhaust-mouth bench (P2/P3-B):
//   qubsp-radial   QUB-SP outflow transient with RadialMouth at the open end
//                  (same pulse identification as P1 best outflow case).
//   reactive-probe Domain guard of ReactiveRadiationBoundary at fired-cycle
//                  amplitudes vs small-signal amplitudes.
// Only calls existing Dino2.Core components.
var gas = new GasEquation(1);
double[] pure = [1.0];
string mode = args.Length > 0 ? args[0] : "qubsp-radial";
if (mode == "reactive-probe") return ReactiveProbe();
if (mode == "qubsp-radial") return QubRadial();
Console.Error.WriteLine("unknown mode: " + mode);
return 2;

int ReactiveProbe()
{
    double area = Math.PI / 4 * 0.021 * 0.021; // X30 stinger diameter
    double p0 = 100000, t0 = 800;              // hot exhaust base state
    var probe = new ReactiveRadiationBoundary(gas, area, pure, p0, t0, p0 / (287 * t0), Math.Sqrt(1.4 * 287 * t0), false);
    foreach (double dpFrac in new[] { 0.005, 0.01, 0.05, 0.30, 1.0 })
    {
        var edge = new double[gas.Size];
        var interior = gas.Encode(edge, pure, p0 * (1 + dpFrac), t0, 0, 0);
        var flux = new double[gas.Size];
        try
        {
            var face = probe.Flux(edge, interior, flux, 0);
            Console.WriteLine(FormattableString.Invariant(
                $"dp/p={dpFrac:R} OK  p_edge={face.BoundaryPressurePa:F1} incident={face.IncidentPressurePa:F1} reflected={face.BoundaryPressurePa - face.IncidentPressurePa - p0:F1}"));
        }
        catch (Exception ex)
        {
            Console.WriteLine(FormattableString.Invariant($"dp/p={dpFrac:R} REJECTED {ex.GetType().Name}: {ex.Message}"));
        }
    }
    // Hot-gas check inside amplitude domain: temperature +30% frozen-base violation
    {
        var edge = new double[gas.Size];
        var interior = gas.Encode(edge, pure, p0, t0 * 1.3, 0, 0);
        var flux = new double[gas.Size];
        try { var f = probe.Flux(edge, interior, flux, 0); Console.WriteLine($"hotT+30% OK p_edge={f.BoundaryPressurePa:F1}"); }
        catch (Exception ex) { Console.WriteLine($"hotT+30% REJECTED {ex.GetType().Name}: {ex.Message}"); }
    }
    return 0;
}

int QubRadial()
{
    double Get(string n, double d) => Array.IndexOf(args, "--" + n) is var i and >= 0 && i + 1 < args.Length
        ? double.Parse(args[i + 1], CultureInfo.InvariantCulture) : d;
    int cells = (int)Get("cells", 256);
    double cd = Get("cd", 0.75), tau = Get("tau-ms", 7.0) / 1000, rough = Get("rough-um", 20) * 1e-6;
    double endCorr = Get("endcorr", 0.6133);
    const double L = 5.901, D = 0.025, Vcyl = 912e-6, patm = 100000;
    double api = Math.PI / 4 * D * D;
    var geometry = new DuctGeometry(L, D, D, cells);
    if (rough > 0) geometry = geometry with { Wall = new DuctWall(rough, null) };
    var mesh = new DuctMesh(geometry, gas, DuctScheme.Muscl, boundedPassiveTag: true);
    var radial = new RadialMouth(gas, api, new RadialMouthOptions(Cells: 12, FarRadiusRatio: 8, EndCorrectionRatio: endCorr));
    var ghost = new double[gas.Size];
    var ambient = gas.Encode(ghost, pure, patm, 293, 0, 0);
    var y = new double[mesh.Size]; var ye = new double[radial.Size];
    for (int i = 0; i < cells; i++) gas.Encode(y.AsSpan(i * gas.Size, gas.Size), pure, patm, 293, 0, 0);
    for (int i = 0; i < radial.Cells; i++) gas.Encode(ye.AsSpan(i * gas.Size, gas.Size), pure, patm, 293, 0, 0);
    var cyl = new double[gas.Size];
    var cs0 = gas.Encode(cyl, pure, 1.5 * patm, 293, 0, 0);
    double rho0 = cs0.Density;
    var y1 = new double[y.Length]; var ye1 = new double[ye.Length]; var cyl1 = new double[cyl.Length];
    var dy = new double[y.Length]; var dye = new double[ye.Length]; var dcyl = new double[cyl.Length];
    var dy1 = new double[y.Length]; var dye1 = new double[ye.Length]; var dcyl1 = new double[cyl.Length];
    var edge = new double[gas.Size]; var far = new double[gas.Size]; var inner = new double[gas.Size]; var mouth = new double[gas.Size];
    int st1 = (int)((L - 0.317) / mesh.Dx), st2 = (int)((L - 3.691) / mesh.Dx);
    double t = 0, peak1 = 0, t1 = 0, peak2 = 0, t2 = 0, ret1 = double.PositiveInfinity, tret = 0;
    int steps = 0;
    while (t < 0.06)
    {
        double dt = .45 * Rate(t, y, ye, cyl, dy, dye, dcyl);
        for (int i = 0; i < y.Length; i++) y1[i] = y[i] + .5 * dt * dy[i];
        for (int i = 0; i < ye.Length; i++) ye1[i] = ye[i] + .5 * dt * dye[i];
        for (int i = 0; i < cyl.Length; i++) cyl1[i] = cyl[i] + .5 * dt * dcyl[i];
        Rate(t + .5 * dt, y1, ye1, cyl1, dy1, dye1, dcyl1);
        for (int i = 0; i < y.Length; i++) y[i] += dt * dy1[i];
        for (int i = 0; i < ye.Length; i++) ye[i] += dt * dye1[i];
        for (int i = 0; i < cyl.Length; i++) cyl[i] += dt * dcyl1[i];
        t += dt; steps++;
        double p1 = gas.Decode(y.AsSpan(st1 * gas.Size, gas.Size)).Pressure / patm;
        double p2 = gas.Decode(y.AsSpan(st2 * gas.Size, gas.Size)).Pressure / patm;
        if (p1 > peak1) { peak1 = p1; t1 = t; }
        if (p2 > peak2) { peak2 = p2; t2 = t; }
        if (t > 0.02 && p1 < ret1) { ret1 = p1; tret = t; }
        if (steps > 500000) throw new Exception("step cap");
    }
    var csEnd = gas.Decode(cyl);
    Console.WriteLine(FormattableString.Invariant(
        $"qubsp-radial cells={cells} cd={cd:R} tau_ms={tau*1000:R} rough_um={rough*1e6:R} endcorr={endCorr:R} cells_radial={radial.Cells} steps={steps}"));
    Console.WriteLine(FormattableString.Invariant($"mass_ratio={csEnd.Density / rho0:F6} (meas 0.866) p_cyl_final_ratio={csEnd.Pressure / patm:F4} (fig ~1.23)"));
    Console.WriteLine(FormattableString.Invariant($"st1_peak={peak1:F4}@{t1:F5} (meas 1.308@0.00384) st2_peak={peak2:F4}@{t2:F5} (meas 1.290)"));
    Console.WriteLine(FormattableString.Invariant($"st1_return_min={ret1:F4}@{tret:F5} (meas ~0.74@0.0382)"));
    return 0;

    double Rate(double tt, double[] yy, double[] yee, double[] cc, double[] dyy, double[] dyee, double[] dcc)
    {
        mesh.Prepare(yy);
        var left = mesh.BoundaryState(yy, false, edge);
        double dtExt = radial.Rates(yee, dyee, edge, left, ghost, ambient, far, mouth, out _);
        var right = mesh.BoundaryState(yy, true, edge);
        var cs = gas.Decode(cc);
        PortBoundary.DirectionalFlux(gas, mesh.ValveArea, Opening(tt) * api, cc, cs, edge, right, inner, cd, cd, out _);
        dcc[0] = inner[0] / Vcyl; dcc[gas.Energy] = inner[gas.Energy] / Vcyl;
        dcc[gas.Tag] = inner[gas.Tag] / Vcyl; dcc[gas.Momentum] = 0;
        double dtPipe = mesh.Rates(yy, dyy, mouth, inner);
        return Math.Min(dtPipe, dtExt);
    }
    double Opening(double tt)
    {
        if (tt <= 0 || tt >= tau) return 0;
        double u = tt / tau, s = u < .5 ? 1 - 2 * u : 2 * u - 1;
        return s >= 1 ? 0 : (2 / Math.PI) * (Math.Acos(s) - s * Math.Sqrt(1 - s * s));
    }
}
