using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using Dino2.Core.GasDynamics;
using Dino2.Core.TwoStroke;
using Dino2.Storage;
using Microsoft.Win32;

namespace Dino2.Desktop;

/// <summary>Editor for the independent 1D transfer runners and their two piston-port faces.</summary>
internal sealed class TransferFaceEditorWindow : Window
{
    private readonly TwoStrokeConfiguration configuration;
    private readonly ObservableCollection<TransferFaceRow> rows;
    private readonly DataGrid grid = new();
    private readonly TextBlock status = new();
    public TransferDuctSet? Result { get; private set; }

    public TransferFaceEditorWindow(TwoStrokeConfiguration configuration)
    {
        this.configuration = configuration;
        Title = "Transfers 1D · caras independientes";
        Width = 1180; Height = 660; MinWidth = 850; MinHeight = 440;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        WindowStyle = WindowStyle.SingleBorderWindow;
        ResizeMode = ResizeMode.CanResize;
        Background = System.Windows.Media.Brushes.White;
        var initialPaths = configuration.IndependentTransfers is { } existing
            ? existing.Paths : DefaultPaths(configuration).ToArray();
        rows = new(initialPaths.Select(path => new TransferFaceRow(path, configuration.Transfer)));

        var root = new DockPanel { Margin = new Thickness(12) };
        Content = root;
        var faceMaps = new WrapPanel();
        DockPanel.SetDock(faceMaps, Dock.Top);
        root.Children.Add(faceMaps);
        var caseMap = new Button { Content = "Mapa cara cárter…", Margin = new Thickness(2) };
        var cylinderMap = new Button { Content = "Mapa cara cilindro…", Margin = new Thickness(2) };
        var clearFaceMaps = new Button { Content = "Cd constante · cara", Margin = new Thickness(2) };
        faceMaps.Children.Add(caseMap); faceMaps.Children.Add(cylinderMap); faceMaps.Children.Add(clearFaceMaps);
        caseMap.Click += (_, _) => ImportFaceMap(true);
        cylinderMap.Click += (_, _) => ImportFaceMap(false);
        clearFaceMaps.Click += (_, _) => ClearSelectedFaceMaps();
        var footer = new StackPanel { Orientation = Orientation.Vertical };
        DockPanel.SetDock(footer, Dock.Bottom);
        root.Children.Add(footer);
        status.Margin = new Thickness(2, 8, 2, 8);
        status.TextWrapping = TextWrapping.Wrap;
        status.Text = "Cada fila define un runner 1D, su fracción de área y ventanas separadas de cárter y cilindro. " +
            "En Blair se asignan identificadores estables a las ramas nuevas.";
        footer.Children.Add(status);
        var actions = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Right };
        footer.Children.Add(actions);
        var add = new Button { Content = "Agregar rama", Margin = new Thickness(4) };
        var remove = new Button { Content = "Quitar seleccionada", Margin = new Thickness(4) };
        var cancel = new Button { Content = "Cancelar", Margin = new Thickness(4), IsCancel = true };
        var apply = new Button { Content = "Aplicar transfers 1D", Margin = new Thickness(4), IsDefault = true };
        actions.Children.Add(add); actions.Children.Add(remove); actions.Children.Add(cancel); actions.Children.Add(apply);
        add.Click += (_, _) => AddPath();
        remove.Click += (_, _) => RemovePath();
        cancel.Click += (_, _) => DialogResult = false;
        apply.Click += (_, _) => Apply();

        grid.AutoGenerateColumns = false;
        grid.CanUserAddRows = false;
        grid.CanUserDeleteRows = false;
        grid.IsReadOnly = false;
        grid.ItemsSource = rows;
        grid.SelectionMode = DataGridSelectionMode.Single;
        grid.SelectionUnit = DataGridSelectionUnit.FullRow;
        grid.HorizontalScrollBarVisibility = ScrollBarVisibility.Auto;
        grid.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
        AddColumn("Longitud [mm]", nameof(TransferFaceRow.LengthMillimetres), 105);
        AddColumn("Ø cárter [mm]", nameof(TransferFaceRow.CaseDiameterMillimetres), 92);
        AddColumn("Ø cilindro [mm]", nameof(TransferFaceRow.CylinderDiameterMillimetres), 96);
        AddColumn("Celdas", nameof(TransferFaceRow.Cells), 66);
        AddColumn("Fracción", nameof(TransferFaceRow.AreaFraction), 72);
        grid.Columns.Add(new DataGridComboBoxColumn
        {
            Header = "Intercambio con la pared",
            ItemsSource = new[] { "Sin pared", "Adiabática", "Temperatura prescrita", "Capacidad térmica" },
            SelectedItemBinding = new Binding(nameof(TransferFaceRow.WallMode)), Width = 155
        });
        AddColumn("Rugosidad [µm]", nameof(TransferFaceRow.WallRoughnessMicrometers), 105);
        AddColumn("Pared [K]", nameof(TransferFaceRow.WallTemperatureK), 85);
        AddColumn("Capacidad [J/(m·K)]", nameof(TransferFaceRow.WallCapacity), 126);
        AddColumn("Conductancia [W/(m·K)]", nameof(TransferFaceRow.WallConductance), 146);
        AddFaceColumns("Cara cárter", nameof(TransferFaceRow.CaseRoofMillimetres), nameof(TransferFaceRow.CaseHeightMillimetres),
            nameof(TransferFaceRow.CaseWidthMillimetres), nameof(TransferFaceRow.CaseThroatMm2), nameof(TransferFaceRow.CaseCd),
            nameof(TransferFaceRow.CasePhaseDeg));
        AddFaceColumns("Cara cilindro", nameof(TransferFaceRow.CylinderRoofMillimetres), nameof(TransferFaceRow.CylinderHeightMillimetres),
            nameof(TransferFaceRow.CylinderWidthMillimetres), nameof(TransferFaceRow.CylinderThroatMm2), nameof(TransferFaceRow.CylinderCd),
            nameof(TransferFaceRow.CylinderPhaseDeg));
        root.Children.Add(grid);
        AutomationProperties.SetName(grid, "Ramas 1D y geometría independiente de cada cara transfer");

        void AddColumn(string header, string path, double width) => grid.Columns.Add(new DataGridTextColumn
        {
            Header = header, Width = new DataGridLength(width),
            Binding = new Binding(path) { UpdateSourceTrigger = UpdateSourceTrigger.LostFocus }
        });
        void AddFaceColumns(string prefix, string roof, string height, string width, string throat, string cd, string phase)
        {
            AddColumn($"{prefix} techo [mm]", roof, 92); AddColumn($"{prefix} altura [mm]", height, 94);
            AddColumn($"{prefix} ancho [mm]", width, 94); AddColumn($"{prefix} garganta [mm²]", throat, 100);
            AddColumn($"{prefix} Cd", cd, 70); AddColumn($"{prefix} fase [°]", phase, 76);
        }
    }

    private static IEnumerable<TransferDuctPath> DefaultPaths(TwoStrokeConfiguration configuration)
    {
        var transfer = configuration.Transfer with { DischargeMap = null, ReverseDischargeMap = null,
            PortsV4DischargeMap = null, PortsV4ReverseDischargeMap = null };
        int? cells = configuration.Blair1990Scavenging is not null || configuration.CustomBlairProfile is not null
            ? configuration.IntakeDuct.Cells : null;
        yield return new(new DuctGeometry(.12, .030, .026, cells ?? 12), .5)
        { CrankcaseFace = transfer, CylinderFace = transfer };
        yield return new(new DuctGeometry(.22, .026, .033, cells ?? 20), .5)
        { CrankcaseFace = transfer, CylinderFace = transfer };
    }

    private void AddPath()
    {
        grid.CommitEdit(DataGridEditingUnit.Cell, true);
        grid.CommitEdit(DataGridEditingUnit.Row, true);
        if (rows.Count >= 16) { status.Text = "El motor admite hasta 16 ramas transfer."; return; }
        double share = 1d / (rows.Count + 1);
        foreach (var row in rows) row.AreaFraction = share;
        var source = rows.LastOrDefault();
        rows.Add(source is null ? new TransferFaceRow(DefaultPaths(configuration).First(), configuration.Transfer)
            { AreaFraction = share } : source.Clone(share));
        grid.Items.Refresh();
    }

    private void RemovePath()
    {
        if (rows.Count <= 1) { status.Text = "Se requiere al menos una rama transfer."; return; }
        if (grid.SelectedItem is not TransferFaceRow selected) return;
        rows.Remove(selected);
        double share = 1d / rows.Count;
        foreach (var row in rows) row.AreaFraction = share;
        grid.Items.Refresh();
    }

    private void ImportFaceMap(bool crankcase)
    {
        if (grid.SelectedItem is not TransferFaceRow row)
        { status.Text = "Seleccioná una rama para importar su mapa de cara."; return; }
        try
        {
            var dialog = new OpenFileDialog { Filter = "Mapa Cd CSV (*.csv)|*.csv", Title = "Importar mapa ports-v4 por cara transfer" };
            if (dialog.ShowDialog(this) != true) return;
            var imported = DischargeMapFile.Load(dialog.FileName);
            var map = imported.Map;
            SetFaceMap(rows.IndexOf(row), crankcase, map);
            status.Text = $"Mapa {map.Metadata.Direction} importado en cara {(crankcase ? "cárter" : "cilindro")}: " +
                $"{map.Points.Count} puntos · SHA-256 {imported.Sha256[..12]}…";
        }
        catch (Exception ex) when (ex is IOException or ArgumentException)
        { status.Text = ex.Message; }
    }

    private void ClearSelectedFaceMaps()
    {
        if (grid.SelectedItem is not TransferFaceRow row)
        { status.Text = "Seleccioná una rama para quitar sus mapas."; return; }
        row.ClearFaceMaps(true); row.ClearFaceMaps(false);
        status.Text = "Se usará Cd constante en las dos caras de la rama seleccionada.";
    }

    private void Apply()
    {
        try
        {
            Result = BuildCandidate();
            DialogResult = true;
        }
        catch (Exception ex) when (ex is ArgumentException or FormatException or OverflowException)
        {
            status.Text = ex.Message;
        }
    }

    internal TransferDuctSet BuildCandidate()
    {
        grid.CommitEdit(DataGridEditingUnit.Cell, true);
        grid.CommitEdit(DataGridEditingUnit.Row, true);
        var paths = rows.Select(row => row.ToPath()).ToArray();
        if (configuration.Blair1990Scavenging is not null || configuration.CustomBlairProfile is not null)
        {
            var used = new HashSet<string>(paths.Where(path => path.Jet is not null).Select(path => path.Jet!.Id),
                StringComparer.Ordinal);
            int suffix = 1;
            for (int i = 0; i < paths.Length; i++)
            {
                if (paths[i].Jet is not null) continue;
                string id;
                do { id = $"transfer-{suffix++}"; } while (!used.Add(id));
                paths[i] = paths[i] with { Jet = new TransferJetGeometry(id, 0, 0, 0) };
            }
        }
        var candidate = configuration with { IndependentTransfers = new TransferDuctSet(paths) };
        candidate.Validate();
        return candidate.IndependentTransfers!;
    }

    internal void SetFaceMap(int branchIndex, bool crankcase, DischargeMap map)
    {
        if (branchIndex < 0 || branchIndex >= rows.Count) throw new ArgumentOutOfRangeException(nameof(branchIndex));
        if (!map.SupportsPortContract("port_open_area"))
            throw new InvalidDataException("El mapa requiere un contrato de puerto compatible con port_open_area.");
        rows[branchIndex].SetFaceMap(crankcase, map);
    }

    private sealed class TransferFaceRow
    {
        private readonly TransferDuctPath template;
        private PistonPort caseTemplate, cylinderTemplate;
        public double LengthM { get; set; }
        public double LengthMillimetres { get => LengthM * 1000; set => LengthM = value / 1000; }
        public double CaseDiameterMillimetres { get => CaseDiameterM * 1000; set => CaseDiameterM = value / 1000; }
        public double CylinderDiameterMillimetres { get => CylinderDiameterM * 1000; set => CylinderDiameterM = value / 1000; }
        public double CaseRoofMillimetres { get => CaseRoofM * 1000; set => CaseRoofM = value / 1000; }
        public double CaseHeightMillimetres { get => CaseHeightM * 1000; set => CaseHeightM = value / 1000; }
        public double CaseWidthMillimetres { get => CaseWidthM * 1000; set => CaseWidthM = value / 1000; }
        public double CaseThroatMm2 { get => CaseThroatM2 * 1e6; set => CaseThroatM2 = value / 1e6; }
        public double CylinderRoofMillimetres { get => CylinderRoofM * 1000; set => CylinderRoofM = value / 1000; }
        public double CylinderHeightMillimetres { get => CylinderHeightM * 1000; set => CylinderHeightM = value / 1000; }
        public double CylinderWidthMillimetres { get => CylinderWidthM * 1000; set => CylinderWidthM = value / 1000; }
        public double CylinderThroatMm2 { get => CylinderThroatM2 * 1e6; set => CylinderThroatM2 = value / 1e6; }
        public double CaseDiameterM { get; set; }
        public double CylinderDiameterM { get; set; }
        public int Cells { get; set; }
        public double AreaFraction { get; set; }
        public string WallMode { get; set; }
        public double WallRoughnessMicrometers { get; set; }
        public double WallTemperatureK { get; set; }
        public double WallCapacity { get; set; }
        public double WallConductance { get; set; }
        public double CaseRoofM { get; set; }
        public double CaseHeightM { get; set; }
        public double CaseWidthM { get; set; }
        public double CaseThroatM2 { get; set; }
        public double CaseCd { get; set; }
        public double CasePhaseDeg { get; set; }
        public double CylinderRoofM { get; set; }
        public double CylinderHeightM { get; set; }
        public double CylinderWidthM { get; set; }
        public double CylinderThroatM2 { get; set; }
        public double CylinderCd { get; set; }
        public double CylinderPhaseDeg { get; set; }

        public TransferFaceRow(TransferDuctPath path, PistonPort fallback)
        {
            template = path;
            caseTemplate = path.CrankcaseFace ?? WithoutLegacyMaps(fallback);
            cylinderTemplate = path.CylinderFace ?? WithoutLegacyMaps(fallback);
            LengthM = path.Geometry.LengthM; CaseDiameterM = path.Geometry.ReservoirDiameterM;
            CylinderDiameterM = path.Geometry.ValveDiameterM; Cells = path.Geometry.Cells; AreaFraction = path.AreaFraction;
            var wall = path.Geometry.Wall;
            WallMode = wall is null ? "Sin pared" : wall.ThermalCapacity is not null ? "Capacidad térmica" :
                wall.TemperatureK is not null ? "Temperatura prescrita" : "Adiabática";
            WallRoughnessMicrometers = (wall?.RoughnessM ?? 0) * 1e6;
            WallTemperatureK = wall?.TemperatureK ?? 450;
            WallCapacity = wall?.ThermalCapacity?.HeatCapacityJPerMK ?? 100;
            WallConductance = wall?.ThermalCapacity?.AmbientConductanceWPerMK ?? 0;
            CaseRoofM = caseTemplate.RoofM; CaseHeightM = caseTemplate.HeightM; CaseWidthM = caseTemplate.WidthM;
            CaseThroatM2 = caseTemplate.ThroatM2; CaseCd = caseTemplate.Cd; CasePhaseDeg = path.CrankcasePhaseDeg;
            CylinderRoofM = cylinderTemplate.RoofM; CylinderHeightM = cylinderTemplate.HeightM;
            CylinderWidthM = cylinderTemplate.WidthM; CylinderThroatM2 = cylinderTemplate.ThroatM2;
            CylinderCd = cylinderTemplate.Cd; CylinderPhaseDeg = path.CylinderPhaseDeg;
        }

        public TransferFaceRow Clone(double fraction)
        {
            var clone = new TransferFaceRow(template with { CrankcaseFace = caseTemplate, CylinderFace = cylinderTemplate, Jet = null },
                caseTemplate) { AreaFraction = fraction };
            clone.LengthM = LengthM; clone.CaseDiameterM = CaseDiameterM; clone.CylinderDiameterM = CylinderDiameterM;
            clone.Cells = Cells;
            clone.WallMode = WallMode;
            clone.WallRoughnessMicrometers = WallRoughnessMicrometers;
            clone.WallTemperatureK = WallTemperatureK;
            clone.WallCapacity = WallCapacity;
            clone.WallConductance = WallConductance;
            clone.CaseRoofM = CaseRoofM; clone.CaseHeightM = CaseHeightM; clone.CaseWidthM = CaseWidthM;
            clone.CaseThroatM2 = CaseThroatM2; clone.CaseCd = CaseCd; clone.CasePhaseDeg = CasePhaseDeg;
            clone.CylinderRoofM = CylinderRoofM; clone.CylinderHeightM = CylinderHeightM; clone.CylinderWidthM = CylinderWidthM;
            clone.CylinderThroatM2 = CylinderThroatM2; clone.CylinderCd = CylinderCd;
            clone.CylinderPhaseDeg = CylinderPhaseDeg;
            return clone;
        }

        public void SetFaceMap(bool crankcase, DischargeMap map)
        {
            if (crankcase) caseTemplate = WithMap(caseTemplate, map);
            else cylinderTemplate = WithMap(cylinderTemplate, map);
            static PistonPort WithMap(PistonPort port, DischargeMap value) => value.Metadata.Direction.ToLowerInvariant() switch
            {
                "reverse" => port with { PortsV4ReverseDischargeMap = value },
                "both" => port with { PortsV4DischargeMap = value, PortsV4ReverseDischargeMap = value },
                _ => port with { PortsV4DischargeMap = value }
            };
        }

        public void ClearFaceMaps(bool crankcase)
        {
            if (crankcase) caseTemplate = caseTemplate with { PortsV4DischargeMap = null, PortsV4ReverseDischargeMap = null };
            else cylinderTemplate = cylinderTemplate with { PortsV4DischargeMap = null, PortsV4ReverseDischargeMap = null };
        }

        public TransferDuctPath ToPath()
        {
            var caseFace = caseTemplate with { RoofM = CaseRoofM, HeightM = CaseHeightM, WidthM = CaseWidthM,
                ThroatM2 = CaseThroatM2, Cd = CaseCd };
            var cylinderFace = cylinderTemplate with { RoofM = CylinderRoofM, HeightM = CylinderHeightM,
                WidthM = CylinderWidthM, ThroatM2 = CylinderThroatM2, Cd = CylinderCd };
            var wall = WallMode switch
            {
                "Sin pared" => null,
                "Adiabática" => new DuctWall(WallRoughnessMicrometers / 1e6, null),
                "Temperatura prescrita" => new DuctWall(WallRoughnessMicrometers / 1e6, WallTemperatureK),
                "Capacidad térmica" => new DuctWall(WallRoughnessMicrometers / 1e6, WallTemperatureK)
                    { ThermalCapacity = new(WallCapacity, WallConductance) },
                _ => throw new ArgumentException("Elegí un modo de pared válido.")
            };
            var geometry = template.Geometry with { LengthM = LengthM, ReservoirDiameterM = CaseDiameterM,
                ValveDiameterM = CylinderDiameterM, Cells = Cells, Wall = wall };
            return template with { Geometry = geometry, AreaFraction = AreaFraction, CrankcaseFace = caseFace,
                CylinderFace = cylinderFace, CrankcasePhaseDeg = CasePhaseDeg, CylinderPhaseDeg = CylinderPhaseDeg };
        }

        private static PistonPort WithoutLegacyMaps(PistonPort port) => port with { DischargeMap = null, ReverseDischargeMap = null,
            PortsV4DischargeMap = null, PortsV4ReverseDischargeMap = null };
    }
}
