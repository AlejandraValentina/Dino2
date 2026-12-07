using Dino2.Storage;

namespace Dino2.Desktop;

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
            if (display.Pressure == "bar") return new(label.Replace("[kPa", "[bar"), .01);
            if (display.Pressure == "psi") return new(label.Replace("[kPa", "[psi"), 1 / 6.894757293168);
        }
        if (label.Contains("[K]") && display.Temperature == "°C" && !parameter.Key.EndsWith("WallT", StringComparison.Ordinal))
            return new(label.Replace("[K]", "[°C]"), 1, -273.15);
        return new(label, 1);
    }
}
