using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using Dino2.Storage;

namespace Dino2.Desktop;

/// <summary>Presentation only. Project data, calibration and exports retain their original units.</summary>
internal sealed class DisplayPreferences
{
    internal const double WattsPerHp = 745.6998715822702;
    internal static DisplayPreferences Current { get; } = new();
    private static string SettingsPath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Dino2", "display-power.txt");
    private static string MagnitudesPath => Path.Combine(Path.GetDirectoryName(SettingsPath)!, "display-magnitudes.json");
    internal EngineeringDisplay Magnitudes { get; private set; } = new();
    internal bool UseHp { get; private set; }
    internal string Unit => UseHp ? "HP" : "kW";
    public event EventHandler<EventArgs>? Changed;

    private DisplayPreferences()
    {
        try { UseHp = File.Exists(SettingsPath) && File.ReadAllText(SettingsPath).Trim() == "HP"; }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        try
        {
            if (File.Exists(MagnitudesPath)) Magnitudes = RecoveryStore.Read<EngineeringDisplay>(MagnitudesPath);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Text.Json.JsonException)
        { System.Diagnostics.Trace.WriteLine(e.Message); }
    }

    internal void SetMagnitudes(string pressure, string temperature, string torque, bool persist = true)
    {
        var next = Magnitudes with { Pressure = pressure, Temperature = temperature, Torque = torque };
        if (persist) RecoveryStore.Write(MagnitudesPath,next);
        if (Magnitudes == next) return;
        Magnitudes = next;
        Changed?.Invoke(this,EventArgs.Empty);
    }

    internal (string Caption, double Scale, double Offset) PlotUnits(string caption, bool shared)
    {
        if (SourceUnit(caption) is { } power) return (DisplayHeader(caption), Factor(power), 0);
        if (shared)
        {
            if (caption.Contains("[bar",StringComparison.Ordinal) && Magnitudes.Pressure is "kPa" or "psi")
                return (caption.Replace("[bar","[" + Magnitudes.Pressure),
                    UnitFactors.PaTo("bar") / UnitFactors.PaTo(Magnitudes.Pressure), 0);
            if (caption.EndsWith("[K]",StringComparison.Ordinal) && Magnitudes.Temperature == "°C")
                return (caption.Replace("[K]","[°C]"),1,UnitFactors.KelvinCelsiusOffset);
            if (caption.EndsWith("[N·m]",StringComparison.Ordinal) && Magnitudes.Torque == "lbf·ft")
                return (caption.Replace("[N·m]","[lbf·ft]"),UnitFactors.NmTo("lbf·ft"),0);
        }
        return (caption,1,0);
    }

    internal void SetPowerUnit(bool hp, bool persist = true)
    {
        if (persist)
        {
            var path = SettingsPath;
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            var temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllText(temporary, hp ? "HP" : "kW");
                File.Move(temporary, path, true);
            }
            finally { if (File.Exists(temporary)) File.Delete(temporary); }
        }
        if (hp == UseHp) return;
        UseHp = hp;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    internal double ConvertWatts(double watts) => watts / (UseHp ? WattsPerHp : 1000);
    internal double Factor(string source) => (source == "kW" ? 1000 : 1) / (UseHp ? WattsPerHp : 1000);
    internal static string? SourceUnit(string header) => header.EndsWith(" [kW]", StringComparison.Ordinal) ? "kW"
        : header.EndsWith(" [W]", StringComparison.Ordinal) ? "W" : null;
    internal string DisplayHeader(string header) => SourceUnit(header) is { } unit
        ? header[..^(unit.Length + 2)] + "[" + Unit + "]" : header;

    // Retain the original binding path, not previously converted values.
    private sealed record ColumnSource(string Header, string Path, string Unit, string Format);
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<DataGridTextColumn, ColumnSource> Sources = new();

    internal static void AttachPowerGrid(DataGrid grid)
    {
        void Update()
        {
            foreach (var column in grid.Columns.OfType<DataGridTextColumn>())
            {
                if (!Sources.TryGetValue(column, out var source))
                {
                    if (column.Header is not string header || SourceUnit(header) is not { } unit ||
                        column.Binding is not Binding binding || binding.Path is null) continue;
                    source = new(header, binding.Path.Path, unit, binding.StringFormat ?? "G6");
                    Sources.Add(column, source);
                }
                column.Header = Current.DisplayHeader(source.Header);
                column.Binding = new Binding(source.Path)
                {
                    Mode = BindingMode.OneWay,
                    Converter = new PowerConverter(source.Unit),
                    StringFormat = source.Format,
                    TargetNullValue = "—"
                };
            }
        }
        // Weak listener holds the grid only as long as the document exists.
        var observer = new GridObserver(Update);

        grid.AutoGeneratedColumns += (_, _) => Update();
        grid.Loaded += (_, _) => observer.Update();
        Update();
    }

    private sealed class GridObserver
    {
        private readonly Action update;
        internal GridObserver(Action update)
        {
            this.update = update;
            WeakEventManager<DisplayPreferences, EventArgs>.AddHandler(Current, nameof(Changed), OnChanged);
        }
        internal void Update() => update();
        private void OnChanged(object? sender, EventArgs e) => Update();
    }

    private sealed class PowerConverter(string source) : IValueConverter
    {
        public object? Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
            value is double number ? number * Current.Factor(source) : value;
        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
            Binding.DoNothing;
    }
}
