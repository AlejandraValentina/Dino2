namespace Dino2.Core.GasDynamics;

/// <summary>
/// Biblioteca trazable de mapas Cd con dominio declarado. Cada preset es una
/// grilla apertura×relación de presiones para el contrato ports-v4
/// (`port_open_area`, capacidad equivalente) o para la tobera 0D, con fuente,
/// clase de dato (medido/derivado/coría/hipótesis declarada) y dominio
/// explícitos. Fuera del dominio el mapa **rechaza** (nunca extrapola en
/// silencio); el valor constante dentro del dominio es una interpolación
/// declarada, no una medición. Los coeficientes escalares históricos sin
/// respaldo se etiquetan como hipótesis declarada, no como dato.
/// </summary>
public static class CdLibrary
{
    /// <summary>Construye un mapa de Cd constante en una grilla declarada (apertura × presión).</summary>
    public static DischargeMap ConstantCd(double cd, string direction, string source, string dataKind,
        double openingMin = 0, double openingMax = 1, double ratioMin = .3,
        string compatibleModel = DischargeMap.EquivalentCapacityModel,
        string referenceArea = "port_open_area", string pressureConvention = DischargeMap.NozzlePressureConvention)
    {
        if (!(cd > 0 && cd <= 1) || openingMax <= openingMin || ratioMin is <= 0 or >= 1)
            throw new ArgumentException("Mapa Cd constante inválido (Cd, dominio de apertura o de presión).");
        var points = new List<DischargeMapPoint>();
        foreach (double opening in new[] { openingMin, (openingMin + openingMax) / 2, openingMax })
            foreach (double ratio in new[] { ratioMin, (ratioMin + 1) / 2, 1.0 })
                points.Add(new(opening, ratio, cd));
        return new(new(referenceArea, pressureConvention, direction, "dimensionless", source, compatibleModel, dataKind), points);
    }

    /// <summary>Escape principal con Cd escalar clásico de lumbrera (hipótesis declarada si no hay rig).</summary>
    public static DischargeMap ExhaustScalarAssumption(double cd = .74) =>
        ConstantCd(cd, "both", "Hipótesis declarada de lumbrera de escape (sin medición del cilindro); sustituir por rig/Cda", "Assumption", ratioMin: .05);

    /// <summary>Transfer con Cd escalar clásico (hipótesis declarada si no hay banco de flujo).</summary>
    public static DischargeMap TransferScalarAssumption(double cd = .73) =>
        ConstantCd(cd, "both", "Hipótesis declarada de transfer (sin medición del cilindro); sustituir por banco de flujo", "Assumption", ratioMin: .3);

    /// <summary>Admisión por pistón (hipótesis declarada).</summary>
    public static DischargeMap PistonIntakeScalarAssumption(double cd = .70) =>
        ConstantCd(cd, "forward", "Hipótesis declarada de admisión por pistón; sin contraste experimental propio", "Assumption", ratioMin: .3);

    /// <summary>Láminas (hipótesis declarada; Cd de lámina 0,72 en campañas de calibración sintética).</summary>
    public static DischargeMap ReedScalarAssumption(double cd = .72) =>
        ConstantCd(cd, "both", "Hipótesis declarada de lámina (0,72 en la calibración sintética de etapa 16; sin lift medido)", "Assumption",
            referenceArea: "reed_open_area", ratioMin: .3);

    /// <summary>Disco rotativo (hipótesis declarada).</summary>
    public static DischargeMap RotaryScalarAssumption(double cd = .70) =>
        ConstantCd(cd, "both", "Hipótesis declarada de disco rotativo; sin validación experimental propia", "Assumption", ratioMin: .3);

    /// <summary>
    /// Mapa a partir de una grilla medida aportada por el usuario (apertura ×
    /// presión), con rechazo fuera del casco medido. `dataKind` debe declarar
    /// si es medición, interpolación o correlación.
    /// </summary>
    public static DischargeMap FromMeasuredGrid(string direction, string source, string dataKind,
        IReadOnlyList<DischargeMapPoint> points,
        string compatibleModel = DischargeMap.EquivalentCapacityModel,
        string referenceArea = "port_open_area", string pressureConvention = DischargeMap.NozzlePressureConvention)
    {
        if (string.IsNullOrWhiteSpace(source) || string.IsNullOrWhiteSpace(dataKind))
            throw new ArgumentException("Todo mapa de la biblioteca requiere fuente y clase de dato trazables.");
        return new(new(referenceArea, pressureConvention, direction, "dimensionless", source, compatibleModel, dataKind), points);
    }
}
