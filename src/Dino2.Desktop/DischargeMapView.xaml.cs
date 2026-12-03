using System.Text.Json;
using System.Windows.Controls;
using Dino2.Core.GasDynamics;
using Dino2.Core.TwoStroke;

namespace Dino2.Desktop;

public sealed partial class DischargeMapView : UserControl
{
    private sealed record CovarianceCell(string Componente, int NodoFila, int NodoColumna, double Covarianza);

    public DischargeMapView()
    {
        InitializeComponent();
        DesktopLayout.FormatGrid(MapPoints);
        DesktopLayout.FormatGrid(MapCovariance);
    }

    internal static IEnumerable<(string Component, DischargeMap Map)> TwoStrokeMaps(TwoStrokeConfiguration config)
    {
        var maps = new List<(string Component, DischargeMap Map)>();
        if (config.Transfer.DischargeMap is { } transfer) maps.Add(("2T · transfer agregado", transfer));
        if (config.Transfer.ReverseDischargeMap is { } transferReverse) maps.Add(("2T · transfer inverso", transferReverse));
        if (config.Exhaust.DischargeMap is { } exhaust) maps.Add(("2T · escape 1D", exhaust));
        if (config.Exhaust.ReverseDischargeMap is { } exhaustReverse) maps.Add(("2T · escape inverso", exhaustReverse));
        if (config.Reed.DischargeMap is { } reed) maps.Add(("2T · láminas", reed));
        if (config.Reed.ReverseDischargeMap is { } reedReverse) maps.Add(("2T · láminas inverso", reedReverse));
        if (config.IndependentTransfers is { } topology)
            for (int i = 0; i < topology.Paths.Count; i++)
            {
                var path = topology.Paths[i];
                if (path.CrankcaseFace?.PortsV4DischargeMap is { } caseForward) maps.Add(($"2T · transfer {i + 1} cara cárter", caseForward));
                if (path.CrankcaseFace?.PortsV4ReverseDischargeMap is { } caseReverse) maps.Add(($"2T · transfer {i + 1} cárter inverso", caseReverse));
                if (path.CylinderFace?.PortsV4DischargeMap is { } cylinderForward) maps.Add(($"2T · transfer {i + 1} cara cilindro", cylinderForward));
                if (path.CylinderFace?.PortsV4ReverseDischargeMap is { } cylinderReverse) maps.Add(($"2T · transfer {i + 1} cilindro inverso", cylinderReverse));
            }
        return maps;
    }

    internal void ShowMaps(IEnumerable<(string Component, DischargeMap Map)> maps)
    {
        var entries = maps.ToArray();
        MapPoints.ItemsSource = entries.SelectMany(entry => entry.Map.Points.Select(point => new
        {
            Componente = entry.Component, Sentido = entry.Map.Metadata.Direction,
            Apertura = point.Opening, RelaciónP = point.PressureRatio, point.Cd
        })).ToArray();

        var descriptions = new List<string>();
        var covariance = new List<CovarianceCell>();
        foreach (var (component, map) in entries)
        {
            var metadata = map.Metadata;
            string coverage = metadata.ObservedCoverageFraction is double value ? $" · cobertura observada {value:P0}" : "";
            descriptions.Add($"{component} · {metadata.CompatibleModel} · {metadata.ReferenceArea} · {metadata.PressureConvention}{coverage} · " +
                $"apertura {map.Points.Min(p => p.Opening):G5}–{map.Points.Max(p => p.Opening):G5} · relación {map.Points.Min(p => p.PressureRatio):G5}–{map.Points.Max(p => p.PressureRatio):G5} · " +
                $"{metadata.DataKind}: {metadata.Source} · SHA-256 {metadata.DataSha256}");
            if (metadata.NodeDiagnosticsJson is not { } diagnostic) continue;
            try
            {
                using var parsed = JsonDocument.Parse(diagnostic);
                if (!parsed.RootElement.TryGetProperty("Covariance", out var matrix) &&
                    !parsed.RootElement.TryGetProperty("covariance", out matrix)) continue;
                foreach (var (row, i) in matrix.EnumerateArray().Select((item, index) => (item, index)))
                    foreach (var (cell, j) in row.EnumerateArray().Select((item, index) => (item, index)))
                        covariance.Add(new(component, i + 1, j + 1, cell.GetDouble()));
            }
            catch (Exception ex) when (ex is JsonException or InvalidOperationException or FormatException)
            {
                covariance.RemoveAll(cell => cell.Componente == component);
                descriptions.Add($"{component} · covarianza nodal no disponible para inspección.");
            }
        }
        MapMetadata.Text = descriptions.Count == 0 ? "No hay mapas Cd cargados en este motor." :
            string.Join(Environment.NewLine, descriptions) + Environment.NewLine + "Fuera del dominio tabulado se aplican las guardias del modelo.";
        MapCovariance.ItemsSource = covariance;
    }
}
