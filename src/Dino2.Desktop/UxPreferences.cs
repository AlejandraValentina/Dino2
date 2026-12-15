using System.Globalization;
using System.IO;

namespace Dino2.Desktop;

/// <summary>Preferencias de interfaz persistentes (solo Desktop): modo básico/avanzado,
/// apertura directa en el último motor y proyectos recientes. No forma parte de ningún proyecto.</summary>
internal sealed record UxPreferenceState
{
    public bool AdvancedMode { get; init; }
    public bool SkipWelcome { get; init; }
    public int LastEngine { get; init; }
    public List<string> RecentProjects { get; init; } = [];
}

internal sealed class UxPreferences
{
    internal static UxPreferences Current { get; } = new();

    private string FilePath => RecoveryStore.PathFor("ux-preferences");
    private UxPreferenceState state = new();

    internal event EventHandler? Changed;

    private UxPreferences()
    {
        try
        {
            if (File.Exists(FilePath)) state = RecoveryStore.Read<UxPreferenceState>(FilePath);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Text.Json.JsonException)
        {
            System.Diagnostics.Trace.WriteLine(e.Message);
        }
    }

    internal bool AdvancedMode => state.AdvancedMode;
    internal bool SkipWelcome => state.SkipWelcome;
    internal int LastEngine => Math.Clamp(state.LastEngine, 0, 6);
    internal IReadOnlyList<string> RecentProjects => state.RecentProjects;

    internal void SetAdvancedMode(bool advanced) => Update(state with { AdvancedMode = advanced });
    internal void SetSkipWelcome(bool skip) => Update(state with { SkipWelcome = skip });
    internal void SetLastEngine(int index) => Update(state with { LastEngine = index });

    internal void AddRecent(string path)
    {
        string full = Path.GetFullPath(path);
        var recent = state.RecentProjects.Where(p => !string.Equals(p, full, StringComparison.OrdinalIgnoreCase))
            .Prepend(full).Take(6).ToList();
        Update(state with { RecentProjects = recent });
    }

    private void Update(UxPreferenceState next)
    {
        if (next == state) return;
        state = next;
        try { RecoveryStore.Write(FilePath, state); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { System.Diagnostics.Trace.WriteLine(e.Message); }
        Changed?.Invoke(this, EventArgs.Empty);
    }
}

/// <summary>Texto visible para enums cuyos nombres internos no son lenguaje de usuario.</summary>
internal sealed class EnumHumanLabelConverter : System.Windows.Data.IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) => value switch
    {
        Dino2.Core.Thermochemistry.BurnLaw.PrescribedWiebe => "Wiebe prescrita",
        Dino2.Core.Thermochemistry.BurnLaw.ConditionScaledWiebe => "Wiebe escalada (estimada)",
        Dino2.Core.GasDynamics.DuctScheme.FirstOrder => "Primer orden",
        Dino2.Core.GasDynamics.DuctScheme.Muscl => "MUSCL",
        Dino2.Core.GasDynamics.ExteriorBoundary.PressureReservoir => "Depósito a presión prescrita",
        Dino2.Core.GasDynamics.ExteriorBoundary.HistoricalRiemann => "Acoplamiento histórico de Riemann",
        _ => value?.ToString() ?? ""
    };

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        System.Windows.Data.Binding.DoNothing;
}

/// <summary>Formato de presentación de cantidades de ingeniería. Solo afecta a cómo se muestra el
/// número en campos y tablas (máximo 6 cifras significativas); nunca a la precisión guardada en
/// disco: al leer un campo editado se parsea el texto visible, igual que antes.</summary>
internal static class EngineeringFormat
{
    internal static string Format(double value)
    {
        if (!double.IsFinite(value)) return value.ToString(CultureInfo.InvariantCulture);
        if (value == 0) return "0";
        // Diez cifras significativas: elimina colas de coma flotante (p. ej. 0,00040000000000000002
        // pasa a 0,0004, que al releerse es el mismo double) manteniendo la precisión de trabajo.
        return value.ToString("G10", CultureInfo.InvariantCulture);
    }

    internal static string FormatForField(double value, string label)
    {
        // Los enteros (RPM, celdas, conteos) se muestran sin decimales cuando el valor lo es.
        if (value == Math.Truncate(value) && Math.Abs(value) < 1e15)
            return ((long)value).ToString(CultureInfo.InvariantCulture);
        return Format(value);
    }
}
