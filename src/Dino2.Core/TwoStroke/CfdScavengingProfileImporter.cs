using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;

namespace Dino2.Core.TwoStroke;

/// <summary>Reads Muse's CFD interchange profiles without fitting or altering their tabulated data.</summary>
public static class CfdScavengingProfileImporter
{
    public static TwoStrokeBlairProfile Load(string profilePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(profilePath);
        string fullPath = Path.GetFullPath(profilePath);
        using var document = JsonDocument.Parse(File.ReadAllText(fullPath));
        JsonElement root = document.RootElement;
        string id = String(root, "id") ?? throw Invalid("falta 'id'.");
        string sourceText = String(root, "fuente") ?? String(root, "source") ?? throw Invalid("falta la procedencia ('fuente').");
        JsonElement domain = Property(root, "dominio_SR", "scavengeRatioDomain", "domain");
        double minSr = domain.ValueKind == JsonValueKind.Array && domain.GetArrayLength() >= 2
            ? Number(domain[0]) : 0;
        double maxSr = domain.ValueKind == JsonValueKind.Array && domain.GetArrayLength() >= 2
            ? Number(domain[1]) : Number(root, "maximumSr", "maximum_sr");
        if (!double.IsFinite(minSr + maxSr) || minSr != 0 || !(maxSr > 0))
            throw Invalid("el dominio SR debe declarar [0, SR máximo] con origen cero.");

        string? curveReference = String(root, "curva_SEv_SR_origen", "curveFile", "curve_file");
        string? purityReference = String(root, "pureza_salida_SR_origen", "purityFile", "purity_file");
        IReadOnlyList<ScavengingCurvePoint> se;
        IReadOnlyList<ScavengingCurvePoint>? purity = null;
        string? curveHash = null;
        if (curveReference is not null)
        {
            string csv = ResolveReferencedFile(fullPath, curveReference);
            curveHash = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(csv))).ToLowerInvariant();
            se = ReadCsv(csv, ["SEv", "Se", "se"]);
            if (purityReference is not null)
                purity = ReadCsv(ResolveReferencedFile(fullPath, purityReference), ["pureza_salida", "purity", "exhaust_purity"]);
            else
            {
                try { purity = ReadCsv(csv, ["pureza_salida", "purity", "exhaust_purity"]); }
                catch (InvalidDataException) { }
            }
        }
        else
        {
            JsonElement table = Property(root, "curva_SEv_SR", "curve", "seCurve");
            if (table.ValueKind != JsonValueKind.Array) throw Invalid("falta la curva tabulada SEv(SR) o su archivo CSV.");
            se = ReadJsonCurve(table, "SEv");
            JsonElement purityTable = Property(root, "pureza_salida_SR", "exhaustPurity");
            if (purityTable.ValueKind == JsonValueKind.Array) purity = ReadJsonCurve(purityTable, "pureza");
        }
        if (se.Count < 2 || se[0] != new ScavengingCurvePoint(0, 0))
        {
            double firstSr = se.Count == 0 ? double.NaN : se[0].Sr;
            throw Invalid($"SEv(SR) debe contener al menos dos puntos y empezar en (0,0); primer SR recibido={firstSr:G6}.");
        }
        if (se[^1].Sr != maxSr)
            throw Invalid($"el CSV SEv termina en SR={se[^1].Sr:G6}, pero el JSON declara SR máximo={maxSr:G6}; no se extrapola ni completa automáticamente.");

        double uncertainty = ParseUncertainty(Property(root, "incertidumbre_declarada", "uncertainty"));
        string? legacyNote = String(root, "nota", "note");
        var characterization = new CfdScavengingCharacterization(
            ExhaustPurity: purity,
            TrappingEfficiency: OptionalCurve(root, "eficiencia_atrapamiento_SR", "trappingEfficiency"),
            ShortCircuit: OptionalCurve(root, "cortocircuito_SR", "shortCircuit"),
            TracerEvolution: OptionalCurve(root, "evolucion_trazador", "tracerEvolution"),
            Geometry: String(root, "geometria", "geometry"),
            Conditions: String(root, "condiciones", "conditions"),
            ApplicationDomain: JsonText(Property(root, "dominio_aplicacion", "applicationDomain")) ?? $"SR=[{minSr:G6},{maxSr:G6}]",
            Uncertainty: String(root, "incertidumbre_declarada", "uncertainty"),
            Resolution: JsonText(Property(root, "resolucion", "resolution")),
            Verification: String(root, "verificacion", "verification"),
            Validation: String(root, "validacion", "validation") ?? legacyNote,
            Provenance: JsonText(Property(root, "procedencia", "provenance")) ?? sourceText);
        var profile = new TwoStrokeBlairProfile(id,
            new(sourceText, ScavengingEvidence.Cfd, uncertainty,
                "Curva CFD SEv(SR) tabulada; importación directa, sin reducción a parámetros incrementales.", curveHash),
            maxSr, Curve: se, Cfd: characterization);
        try { profile.Validate(); }
        catch (ArgumentException ex) { throw Invalid(ex.Message); }
        return profile;
    }

    private static IReadOnlyList<ScavengingCurvePoint>? OptionalCurve(JsonElement root, params string[] names)
    {
        JsonElement e = Property(root, names);
        return e.ValueKind == JsonValueKind.Array ? ReadJsonCurve(e, names[0]) : null;
    }

    private static IReadOnlyList<ScavengingCurvePoint> ReadJsonCurve(JsonElement table, string label)
    {
        var result = new List<ScavengingCurvePoint>();
        foreach (JsonElement row in table.EnumerateArray())
        {
            if (row.ValueKind == JsonValueKind.Array && row.GetArrayLength() >= 2)
                result.Add(new(Number(row[0]), Number(row[1])));
            else if (row.ValueKind == JsonValueKind.Object)
                result.Add(new(Number(row, "sr", "SR"), Number(row, "se", "SEv", "value", "valor")));
            else throw Invalid($"fila no reconocida en {label}.");
        }
        return result;
    }

    private static IReadOnlyList<ScavengingCurvePoint> ReadCsv(string path, string[] valueColumns)
    {
        string[] lines = File.ReadAllLines(path);
        if (lines.Length < 2) throw Invalid($"CSV sin datos: {path}");
        string[] headers = lines[0].Split(',').Select(x => x.Trim()).ToArray();
        int srIndex = Array.FindIndex(headers, x => x.Equals("SR", StringComparison.OrdinalIgnoreCase) || x.Equals("sr", StringComparison.OrdinalIgnoreCase));
        int valueIndex = Array.FindIndex(headers, x => valueColumns.Contains(x, StringComparer.OrdinalIgnoreCase));
        if (srIndex < 0 || valueIndex < 0) throw Invalid($"CSV {Path.GetFileName(path)} requiere columnas SR y {string.Join('/', valueColumns)}.");
        var points = new List<ScavengingCurvePoint>(lines.Length - 1);
        for (int i = 1; i < lines.Length; i++)
        {
            if (string.IsNullOrWhiteSpace(lines[i])) continue;
            string[] cells = lines[i].Split(',');
            if (cells.Length <= Math.Max(srIndex, valueIndex) ||
                !double.TryParse(cells[srIndex], NumberStyles.Float, CultureInfo.InvariantCulture, out double sr) ||
                !double.TryParse(cells[valueIndex], NumberStyles.Float, CultureInfo.InvariantCulture, out double value))
                throw Invalid($"CSV {Path.GetFileName(path)}, fila {i + 1}: dato numérico faltante o inválido.");
            points.Add(new(sr, value));
        }
        return points;
    }

    private static string ResolveReferencedFile(string profilePath, string reference)
    {
        string normalized = reference.Replace('/', Path.DirectorySeparatorChar).Replace('\\', Path.DirectorySeparatorChar);
        string directory = Path.GetDirectoryName(profilePath)!;
        string[] candidates = [Path.GetFullPath(Path.Combine(directory, normalized)),
            Path.GetFullPath(Path.Combine(directory, "..", normalized)),
            Path.GetFullPath(Path.Combine(directory, "..", "..", normalized))];
        string? found = candidates.FirstOrDefault(File.Exists);
        return found ?? throw Invalid($"no se encuentra el archivo CFD referenciado '{reference}' (buscado junto al perfil y hasta dos niveles superiores).");
    }

    private static double ParseUncertainty(JsonElement value)
    {
        if (value.ValueKind == JsonValueKind.Undefined || value.ValueKind == JsonValueKind.Null) return 0;
        if (value.ValueKind == JsonValueKind.Number)
        {
            double numeric = value.GetDouble();
            if (numeric is >= 0 and <= 1 && double.IsFinite(numeric)) return numeric;
            throw Invalid("la incertidumbre estándar numérica debe estar entre cero y uno.");
        }
        string? text = value.ValueKind == JsonValueKind.String ? value.GetString() : null;
        if (text is null) throw Invalid("la incertidumbre debe ser un valor estándar de SEv o una expresión ±valor.");
        var match = System.Text.RegularExpressions.Regex.Match(text, @"(?:±\s*|\+/-\s*)([0-9]+(?:\.[0-9]+)?)");
        if (match.Success && double.TryParse(match.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double parsed)) return parsed;
        if (double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double direct)) return direct;
        throw Invalid($"incertidumbre no reconocida: '{text}'. Use un valor estándar de SEv o una expresión ±valor.");
    }

    private static JsonElement Property(JsonElement element, params string[] names)
    {
        if (element.ValueKind != JsonValueKind.Object) return default;
        foreach (var property in element.EnumerateObject())
            if (names.Contains(property.Name, StringComparer.OrdinalIgnoreCase)) return property.Value;
        return default;
    }
    private static string? String(JsonElement element, params string[] names)
    { var value = Property(element, names); return value.ValueKind == JsonValueKind.String ? value.GetString() : null; }
    private static bool? Boolean(JsonElement element, params string[] names)
    { var value = Property(element, names); return value.ValueKind is JsonValueKind.True or JsonValueKind.False ? value.GetBoolean() : null; }
    private static double Number(JsonElement element, params string[] names) => Number(Property(element, names));
    private static double Number(JsonElement value) => value.ValueKind == JsonValueKind.Number ? value.GetDouble() : double.NaN;
    private static string? JsonText(JsonElement value) => value.ValueKind is JsonValueKind.Undefined or JsonValueKind.Null ? null : value.ToString();
    private static ArgumentException Invalid(string reason) => new($"Perfil CFD incompatible: {reason}");
}
