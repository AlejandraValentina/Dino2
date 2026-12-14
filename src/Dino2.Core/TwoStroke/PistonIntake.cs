namespace Dino2.Core.TwoStroke;

/// <summary>
/// Admisión al cárter controlada por la falda del pistón (Dino2 1.2).
/// La ventana es un `PistonPort` cuya arista de control es el **borde
/// inferior de la falda**: con `RoofM` = distancia desde el PMS al techo de
/// la ventana y `SkirtLengthM` = longitud de falda (corona→borde inferior a
/// distancia x(θ)+SkirtLengthM del PMS), la ventana queda descubierta hacia
/// el cárter cuando el borde de la falda asciende por encima del borde
/// inferior de la ventana: altura descubierta (desde abajo)
/// `clamp((Roof+Height) − (x+Skirt), 0, Height)`. La ventana queda así
/// centrada en el PMS (abre en la carrera ascendente, p. ej. ~90° antes del
/// PMS en el Greeves, y cierra tras el PMS), que es la admisión por pistón
/// clásica. La garganta limita como en el resto de lumbreras. Flujo
/// bidireccional con Cd directo (`Port.Cd`) e inverso (`ReverseCd`)
/// separados, como en el disco rotativo. Es incompatible con disco y con
/// lámina dinámica/mapas (sin híbridos no soportados).
/// </summary>
public sealed record PistonIntake(PistonPort Port, double SkirtLengthM, double ReverseCd)
{
    internal void Validate()
    {
        if (Port is null) throw new ArgumentException("La admisión por pistón requiere una lumbrera.");
        if (!double.IsFinite(SkirtLengthM) || SkirtLengthM is <= 0 or > 0.25)
            throw new ArgumentException("La longitud de falda del pistón debe estar en (0, 0.25] m.");
        if (!(ReverseCd > 0 && ReverseCd <= 1))
            throw new ArgumentException("El Cd inverso de la admisión por pistón debe estar en (0,1].");
        if (!(Port.Cd > 0 && Port.Cd <= 1) || !(Port.HeightM > 0) || !(Port.WidthM > 0) || Port.RoofM < 0 || !(Port.ThroatM2 > 0))
            throw new ArgumentException("Lumbrera de admisión por pistón inválida.");
    }

    /// <summary>Área geométrica (limitada por garganta) para un recorrido de corona x.
    /// El perfil de anchura se integra desde el borde inferior de la ventana
    /// (el que descubre primero la falda), equivalente a restar del área total
    /// la parte superior aún cubierta.</summary>
    public double GeometricAreaM2(double crownTravelM)
    {
        double exposed = Math.Clamp((Port.RoofM + Port.HeightM) - (crownTravelM + SkirtLengthM), 0, Port.HeightM);
        double opening;
        if (Port.WidthProfile is { Count: > 0 } profile)
        {
            double total = Port.GeometricOpeningArea(Port.RoofM + Port.HeightM);
            double coveredTop = Port.GeometricOpeningArea(Port.RoofM + (Port.HeightM - exposed));
            opening = Math.Max(0, total - coveredTop);
        }
        else opening = Port.WidthM * exposed;
        return Math.Min(Port.ThroatM2, opening);
    }
}

/// <summary>Opciones del modelo reducido de combustión turbulenta (experimental).
/// `TurbulenceCoefficient` es u′/velocidad media del pistón declarado por el
/// usuario (sin valor universal: es el parámetro de calibración del modelo).
/// `FlameLengthFraction` es la longitud característica de propagación como
/// fracción del diámetro (0,5 por defecto).</summary>
public sealed record TwoStrokeTurbulentCombustion(double TurbulenceCoefficient, double FlameLengthFraction = 0.5)
{
    internal void Validate()
    {
        if (!double.IsFinite(TurbulenceCoefficient) || TurbulenceCoefficient < 0 || TurbulenceCoefficient > 5)
            throw new ArgumentException("El coeficiente de turbulencia debe estar en [0,5].");
        if (!double.IsFinite(FlameLengthFraction) || FlameLengthFraction is <= 0 or > 1)
            throw new ArgumentException("La fracción de longitud de llama debe estar en (0,1].");
    }
}
