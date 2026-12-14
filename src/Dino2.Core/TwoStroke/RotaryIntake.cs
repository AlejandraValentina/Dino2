namespace Dino2.Core.TwoStroke;

/// <summary>An annular-sector inlet window swept by a disk at crankshaft speed.</summary>
public sealed record RotaryIntake(double OpensDeg, double ClosesDeg, double InnerRadiusM, double OuterRadiusM,
    double WindowWidthDeg, double ForwardCd, double ReverseCd)
{
    internal static double Wrap(double angle) => (angle % 360 + 360) % 360;
    /// <summary>Duración angular de apertura (con cruce por 0° incluido).</summary>
    public double DurationDeg => Wrap(ClosesDeg - OpensDeg);

    public double GeometricAreaM2(double angle)
    {
        double elapsed = Wrap(angle - OpensDeg);
        double width = Math.Max(0, Math.Min(WindowWidthDeg, Math.Min(elapsed, DurationDeg - elapsed)));
        return .5 * (OuterRadiusM * OuterRadiusM - InnerRadiusM * InnerRadiusM) * Math.PI / 180 * width;
    }

    public void Validate()
    {
        if (!double.IsFinite(OpensDeg + ClosesDeg + InnerRadiusM + OuterRadiusM + WindowWidthDeg + ForwardCd + ReverseCd) ||
            OpensDeg is < -360 or > 360 || ClosesDeg is < -360 or > 360 ||
            InnerRadiusM < 0 || OuterRadiusM <= InnerRadiusM || OuterRadiusM > .15 ||
            WindowWidthDeg <= 0 || WindowWidthDeg > Math.Min(DurationDeg, 360 - DurationDeg) ||
            ForwardCd is <= 0 or > 1 || ReverseCd is <= 0 or > 1)
            throw new ArgumentException("Disco rotativo: revisar fase, ventana anular y Cd en ambos sentidos.");
    }
}
