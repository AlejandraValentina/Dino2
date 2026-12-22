using System.Globalization;
using System.IO;
using System.Net;
using System.Text;
using System.Text.Json;
using Dino2.Core;
using Dino2.Core.FourStroke;
using Dino2.Storage;

namespace Dino2.Desktop;

internal static class EngineeringReport
{
    internal sealed record ParameterDifference(string Parameter, string Reference, string Variant);

    internal static IEnumerable<ParameterDifference> Differences(FourStrokeConfiguration a, FourStrokeConfiguration b) =>
        Diff("", EngineeringProjectFiles.Inputs(a), EngineeringProjectFiles.Inputs(b));

    private static IEnumerable<ParameterDifference> Diff(string path, JsonElement a, JsonElement b)
    {
        if (a.ValueKind != JsonValueKind.Undefined && b.ValueKind != JsonValueKind.Undefined && JsonElement.DeepEquals(a, b)) yield break;
        if (a.ValueKind == JsonValueKind.Object && b.ValueKind == JsonValueKind.Object)
        {
            foreach (var key in a.EnumerateObject().Select(p => p.Name).Union(b.EnumerateObject().Select(p => p.Name)))
            {
                a.TryGetProperty(key, out var left);
                b.TryGetProperty(key, out var right);
                foreach (var row in Diff(path.Length == 0 ? key : path + "." + key, left, right)) yield return row;
            }
            yield break;
        }
        if (a.ValueKind == JsonValueKind.Array && b.ValueKind == JsonValueKind.Array)
        {
            int common = Math.Min(a.GetArrayLength(), b.GetArrayLength());
            for (int k = 0; k < common; k++)
                foreach (var row in Diff(path + " · " + (k + 1), a[k], b[k])) yield return row;
            if (common == a.GetArrayLength() && common == b.GetArrayLength()) yield break;
        }
        yield return new(path, Format(a), Format(b));

        static string Format(JsonElement value) => value.ValueKind switch
        {
            JsonValueKind.Undefined => "—", JsonValueKind.Null => "Sin definir",
            JsonValueKind.True => "Sí", JsonValueKind.False => "No",
            JsonValueKind.Number => value.GetDouble().ToString("G7", CultureInfo.CurrentCulture),
            JsonValueKind.String => value.GetString() ?? "—", _ => value.GetRawText()
        };
    }

    internal static double Power(double watts, EngineeringDisplay display) =>
        watts / (display.Power == "HP" ? DisplayPreferences.WattsPerHp : 1000);

    internal static double Torque(double nm, EngineeringDisplay display) => display.Torque == "lbf·ft" ? nm / UnitFactors.NmPerLbfFt : nm;

    internal static void Export(string path, EngineeringProject project, byte[]? curves)
    {
        var reference = project.Find(project.Reference);
        var baseline = project.CurrentResult(reference);
        var body = new StringBuilder("<!doctype html><html lang=\"es\"><meta charset=\"utf-8\"><meta name=\"viewport\" content=\"width=device-width\"><title>Dino2 · Informe de ingeniería</title><style>body{font:16px system-ui;color:#24323c;max-width:1080px;margin:2rem auto;padding:0 1rem}h1,h2{line-height:1.2}table{border-collapse:collapse;width:100%;margin:1rem 0}th,td{border-bottom:1px solid #bac9d2;padding:.4rem;text-align:left}pre{overflow:auto;background:#eff4f7;padding:1rem}img{max-width:100%}</style><h1>Informe de ingeniería Dino2</h1>");
        body.Append("<p>Referencia ").Append(E(reference.Name)).Append(" · Potencia ").Append(E(project.Display.Power))
            .Append(" · Par ").Append(E(project.Display.Torque)).Append("</p><p>La periodicidad y los balances se refieren al cálculo. El informe no acredita validación experimental. Sin contraste de malla vinculado al par de configuraciones, la mejora numérica queda sin comprobar.</p>");
        if (curves is { Length: > 0 })
            body.Append("<img alt=\"Curvas de potencia de las variantes vigentes\" src=\"data:image/png;base64,").Append(Convert.ToBase64String(curves)).Append("\">");
        foreach (var variant in project.Variants.Where(v => !v.Archived))
        {
            var config = project.Effective(variant);
            body.Append("<h2>").Append(E(variant.Name)).Append("</h2><p>").Append(E(config.ModelIdentifier)).Append(" · ")
                .Append(variant.NumericalOverride ? "Numérica propia" : "Numérica compartida").Append(" · SHA-256 ")
                .Append(EngineeringProjectFiles.Fingerprint(config)).Append("</p>");
            var diff = Differences(project.Effective(reference), config).ToArray();
            if (diff.Length > 0)
            {
                body.Append("<table><thead><tr><th>Parámetro (SI)</th><th>Referencia</th><th>Variante</th></tr></thead><tbody>");
                foreach (var row in diff) body.Append("<tr><td>").Append(E(row.Parameter)).Append("</td><td>").Append(E(row.Reference))
                    .Append("</td><td>").Append(E(row.Variant)).Append("</td></tr>");
                body.Append("</tbody></table>");
            }
            if (project.CurrentResult(variant) is { } result)
            {
                body.Append("<p>").Append(E(ResultProvenance.Describe(result.Provenance))).Append("</p><table><thead><tr><th>RPM</th><th>Estado</th><th>Potencia</th><th>Δ</th><th>Δ %</th><th>Par</th><th>Periodicidad</th><th>Balance masa [kg]</th><th>Balance energía [J]</th><th>Observaciones</th></tr></thead><tbody>");
                foreach (var p in result.Points)
                {
                    var a = baseline?.Points.FirstOrDefault(x => x.Rpm == p.Rpm);
                    double? delta = a is null ? null : p.BrakePowerW - a.BrakePowerW;
                    string? percent = a is null || delta is null ? null : ResultPresentation.Percent(a.BrakePowerW, delta.Value);
                    body.Append("<tr><td>").Append(p.Rpm).Append("</td><td>Periódico</td><td>")
                        .Append(N(Power(p.BrakePowerW, project.Display))).Append("</td><td>").Append(delta is null ? "—" : N(Power(delta.Value, project.Display)))
                        .Append("</td><td>").Append(E(percent ?? "—")).Append("</td><td>").Append(N(Torque(p.BrakeTorqueNm, project.Display)))
                        .Append("</td><td>").Append(N(p.PeriodicError)).Append("</td><td>").Append(N(p.MassResidualKg)).Append("</td><td>")
                        .Append(N(p.EnergyResidualJ)).Append("</td><td>").Append(p.BrakePowerW < 0 ? "Potencia negativa. " : "")
                        .Append(p.Chemistry?.FlameCorrelationExtrapolated == true ? "Combustión extrapolada. " : "").Append("</td></tr>");
                }
                foreach (var failure in result.Failures)
                    body.Append("<tr><td>").Append(failure.Rpm).Append("</td><td colspan=\"9\">").Append(E(failure.Message)).Append("</td></tr>");
                body.Append("</tbody></table>");
            }
            else body.Append("<p>Sin resultado compatible con estos parámetros y la revisión actual.</p>");
            body.Append("<details><summary>Configuración completa (SI)</summary><pre>")
                .Append(E(EngineeringProjectFiles.Inputs(config).GetRawText())).Append("</pre></details>");
        }
        if (project.Attachments.Count > 0)
        {
            body.Append("<h2>Archivos vinculados</h2><ul>");
            foreach (var item in project.Attachments)
                body.Append("<li>").Append(E(item.Name)).Append(" · ").Append(E(project.Find(item.Variant).Name))
                    .Append(" · SHA-256 ").Append(item.Sha256).Append("</li>");
            body.Append("</ul>");
        }
        body.Append("</html>");
        File.WriteAllText(path, body.ToString(), Encoding.UTF8);
    }

    private static string N(double x) => x.ToString("G5", CultureInfo.CurrentCulture);
    private static string E(string value) => WebUtility.HtmlEncode(value);
}
