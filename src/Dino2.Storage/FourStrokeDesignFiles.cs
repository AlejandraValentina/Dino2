using System.Globalization;
using System.Text;
using System.Security.Cryptography;
using Dino2.Core.FourStroke;
using Dino2.Core.FourStrokeDesign;

namespace Dino2.Storage;

/// <summary>CSV valve-lift and 2D cam-envelope exchange. DXF is a closed millimetre polyline, not STEP/solid CAD.</summary>
public static class FourStrokeDesignFiles
{
    public static PoppetValve ImportValveLiftCsv(string path, PoppetValve valve)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentNullException.ThrowIfNull(valve);
        var lines = File.ReadAllLines(path);
        if (lines.Length < 4 || !lines[0].Trim().Equals("crank_angle_deg,lift_mm", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("CSV debe iniciar con crank_angle_deg,lift_mm y tener al menos dos puntos interiores.");
        var points = new List<ValveLiftPoint>(lines.Length - 1);
        double prior = -1;
        for (int i = 1; i < lines.Length; i++)
        {
            var cells = lines[i].Split(',');
            if (cells.Length != 2 || !double.TryParse(cells[0], NumberStyles.Float, CultureInfo.InvariantCulture, out double angle) ||
                !double.TryParse(cells[1], NumberStyles.Float, CultureInfo.InvariantCulture, out double liftMm) ||
                !double.IsFinite(angle) || !double.IsFinite(liftMm) || angle <= prior || angle < 0 || angle > 720 || liftMm < 0)
                throw new InvalidDataException($"CSV: fila {i + 1} requiere ángulos crecientes y alzada no negativa finita.");
            points.Add(new(angle, liftMm / 1000)); prior = angle;
        }
        if (points[0].CrankAngleDeg != 0 || points[^1].CrankAngleDeg != 720 || points[0].LiftM != points[^1].LiftM)
            throw new InvalidDataException("Perfil importado debe cubrir exactamente 0–720° y cerrar periódicamente.");
        double peak = points.Max(p => p.LiftM);
        if (peak <= 0 || peak > .025) throw new InvalidDataException("Alzada importada debe ser positiva y ≤25 mm.");
        string canonical = string.Join("\n", points.Select(p => FormattableString.Invariant($"{p.CrankAngleDeg:R},{p.LiftM:R}")));
        string hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(canonical))).ToLowerInvariant();
        return valve with { MaximumLiftM = peak, LiftProfile = Array.AsReadOnly(points.ToArray()),
            LiftProfileSource = "imported-csv:" + Path.GetFileName(path), LiftProfileSha256 = hash, CamDesign = null };
    }

    public static void ExportValveLiftCsv(string path, CamLobeDesign lobe, double stepCrankDeg = .25)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentNullException.ThrowIfNull(lobe);
        var points = lobe.CreateValveLiftProfile(stepCrankDeg);
        using var writer = new StreamWriter(path, false, new UTF8Encoding(false));
        writer.WriteLine("crank_angle_deg,lift_mm");
        foreach (var point in points)
            writer.WriteLine(FormattableString.Invariant($"{point.CrankAngleDeg:R},{point.LiftM * 1000:R}"));
    }

    public static void ExportCamProfileDxf(string path, CamLobeDesign lobe, int samples = 1440)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentNullException.ThrowIfNull(lobe);
        var geometry = CamContactGeometry.Analyze(lobe, samples);
        var points = geometry.Samples.Take(samples).ToArray();
        if (points.Length < 360 || points.Any(p => !double.IsFinite(p.XMetres) || !double.IsFinite(p.YMetres)))
            throw new InvalidDataException("El contorno DXF requiere al menos 360 coordenadas finitas y cerradas.");
        var text = new StringBuilder(128 + points.Length * 48);
        void Pair(int code, string value) { text.Append(code.ToString(CultureInfo.InvariantCulture)).Append("\r\n").Append(value).Append("\r\n"); }
        Pair(0, "SECTION"); Pair(2, "HEADER"); Pair(9, "$ACADVER"); Pair(1, "AC1015");
        Pair(9, "$INSUNITS"); Pair(70, "4"); Pair(0, "ENDSEC");
        Pair(0, "SECTION"); Pair(2, "TABLES"); Pair(0, "TABLE"); Pair(2, "LAYER"); Pair(70, "1");
        Pair(0, "LAYER"); Pair(2, "CAM_PROFILE"); Pair(70, "0"); Pair(62, "7"); Pair(6, "CONTINUOUS");
        Pair(0, "ENDTAB"); Pair(0, "ENDSEC");
        Pair(0, "SECTION"); Pair(2, "ENTITIES"); Pair(0, "LWPOLYLINE"); Pair(100, "AcDbEntity");
        Pair(8, "CAM_PROFILE"); Pair(100, "AcDbPolyline"); Pair(90, points.Length.ToString(CultureInfo.InvariantCulture));
        Pair(70, "1"); Pair(43, "0");
        foreach (var point in points)
        {
            Pair(10, (point.XMetres * 1000).ToString("R", CultureInfo.InvariantCulture));
            Pair(20, (point.YMetres * 1000).ToString("R", CultureInfo.InvariantCulture));
        }
        Pair(0, "ENDSEC"); Pair(0, "EOF");
        File.WriteAllText(path, text.ToString(), new UTF8Encoding(false));
    }
}
