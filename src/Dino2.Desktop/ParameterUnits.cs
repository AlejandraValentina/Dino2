using Dino2.Storage;

namespace Dino2.Desktop;

/// <summary>
/// Fuente única de factores de conversión de presentación. Los datos del proyecto se guardan en SI
/// (Pa, m, K, N·m, W); estos factores solo convierten lo que se muestra. Valores históricos
/// conservados exactamente para no alterar resultados visibles.
/// </summary>
internal static class UnitFactors
{
    internal const double PaPerBar = 1e5;
    internal const double PaPerKpa = 1e3;
    internal const double PaPerPsi = 6894.757293168;
    internal const double NmPerLbfFt = 1.3558179483314;
    internal const double KelvinCelsiusOffset = -273.15;

    /// <summary>Pascales por unidad de presión de presentación (desconocida o bar → bar).</summary>
    internal static double PaTo(string? display) => display switch
    {
        "kPa" => PaPerKpa,
        "psi" => PaPerPsi,
        _ => PaPerBar
    };

    /// <summary>Factor de N·m a par de presentación.</summary>
    internal static double NmTo(string? display) => display == "lbf·ft" ? 1 / NmPerLbfFt : 1;
}

internal readonly record struct ParameterUnits(string Label, double Factor, double Offset = 0)
{
    internal double ToDisplay(double nativeValue) => nativeValue * Factor + Offset;
    internal double FromDisplay(double displayValue) => (displayValue - Offset) / Factor;

    internal static ParameterUnits For(EngineParameter parameter, EngineeringDisplay? display)
    {
        string label = ParameterControl.Label(parameter.Label);
        if (display is null) return new(label, 1);
        if (label.Contains("[mm]") && display.Length == "in")
            return new(label.Replace("[mm]", "[in]"), 1 / 25.4);
        if (label.Contains("[kPa"))
        {
            if (display.Pressure == "bar") return new(label.Replace("[kPa", "[bar"), UnitFactors.PaTo("kPa") / UnitFactors.PaTo("bar"));
            if (display.Pressure == "psi") return new(label.Replace("[kPa", "[psi"), UnitFactors.PaTo("kPa") / UnitFactors.PaTo("psi"));
        }
        if (label.Contains("[K]") && display.Temperature == "°C" && !parameter.Key.EndsWith("WallT", StringComparison.Ordinal))
            return new(label.Replace("[K]", "[°C]"), 1, UnitFactors.KelvinCelsiusOffset);
        return new(label, 1);
    }
}
