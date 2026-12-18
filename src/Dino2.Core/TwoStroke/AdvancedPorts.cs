using Dino2.Core.GasDynamics;
using Dino2.Core.Combustion;
using System.Text.Json.Serialization;

namespace Dino2.Core.TwoStroke;

/// <summary>How a powervalve restricts the exhaust port when partially closed.</summary>
public enum PowervalveMode { RoofShift, HeightScale }

/// <summary>
/// Ley de apertura de una válvula variable de escape (powervalve) en función del
/// régimen. `OpenFraction` es 0 por debajo de `OpensAtRpm`, 1 por encima de
/// `FullyOpenAtRpm` y lineal entre ambos (posición intermedia incluida);
/// `FixedOpenFraction`, si se declara, sustituye la ley (válvula bloqueada en
/// banco). `ClosedFraction` es la fracción de la altura de lumbrera cubierta a
/// válvula cerrada. En modo `RoofShift` (válvula rotativa tipo YPVS que desciende
/// sobre el techo del puerto) el techo efectivo se desplaza en recorrido
/// `(1-u)·ClosedFraction·H` y la ventana efectiva es `[techo+desplazamiento,
/// techo+H]`: cambian apertura, cierre y la compresión atrapada. En modo
/// `HeightScale` la altura útil se escala por
/// `ClosedFraction + (1-ClosedFraction)·u` sin desplazar el techo (cierre y
/// compresión atrapada invariables; el perfil de ancho se reescala en altura).
/// Referencias: Hata & Iio, SAE 810922 (YPVS); Nomura et al., SAE 850183.
/// La ley es geométrica: no se afirma validación experimental del mecanismo.
/// </summary>
public sealed record Powervalve(double OpensAtRpm, double FullyOpenAtRpm, double ClosedFraction,
    PowervalveMode Mode = PowervalveMode.RoofShift)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? FixedOpenFraction { get; init; }
    /// <summary>La misma ley actúa también sobre los escapes auxiliares declarados.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool AppliesToAuxiliary { get; init; }

    public double OpenFraction(int rpm)
    {
        if (FixedOpenFraction is double fixedFraction) return fixedFraction;
        if (rpm <= OpensAtRpm) return 0;
        if (rpm >= FullyOpenAtRpm) return 1;
        return (rpm - OpensAtRpm) / (FullyOpenAtRpm - OpensAtRpm);
    }

    /// <summary>Techo efectivo (recorrido desde PMS) y altura efectiva a un régimen.</summary>
    public (double RoofM, double HeightM) EffectiveWindow(PistonPort port, int rpm)
    {
        double closed = 1 - OpenFraction(rpm);
        return Mode switch
        {
            PowervalveMode.RoofShift => (port.RoofM + closed * ClosedFraction * port.HeightM,
                port.HeightM * (1 - closed * ClosedFraction)),
            PowervalveMode.HeightScale => (port.RoofM,
                port.HeightM * (ClosedFraction + (1 - ClosedFraction) * OpenFraction(rpm))),
            _ => throw new ArgumentOutOfRangeException(nameof(Mode))
        };
    }

    /// <summary>Lumbrera efectiva equivalente a la geometría anterior a un régimen.</summary>
    public PistonPort ApplyTo(PistonPort port, int rpm)
    {
        var (roof, height) = EffectiveWindow(port, rpm);
        if (Mode == PowervalveMode.HeightScale && port.WidthProfile is { } profile)
        {
            double scale = height / port.HeightM;
            var scaled = profile.Select(p => new PortWidthPoint(p.HeightM * scale, p.WidthM)).ToArray();
            return port with { RoofM = roof, HeightM = height, WidthProfile = scaled };
        }
        // RoofShift: el perfil se integra desde el nuevo techo con su altura útil
        // reducida (los puntos de ancho por encima de la altura útil quedan fuera
        // de la ventana activa); la validación de la configuración original no
        // se altera porque el puerto efectivo es un derivado por régimen.
        return port with { RoofM = roof, HeightM = height };
    }

    public void Validate()
    {
        if (!(OpensAtRpm >= 0) || !(FullyOpenAtRpm > OpensAtRpm) || FullyOpenAtRpm > 20000 ||
            !(ClosedFraction >= 0 && ClosedFraction < 1) || !double.IsFinite(ClosedFraction + OpensAtRpm + FullyOpenAtRpm) ||
            !Enum.IsDefined(Mode) || FixedOpenFraction is double f && !(f >= 0 && f <= 1))
            throw new ArgumentException("Ley de powervalve inválida: umbrales, fracción cerrada o posición fija fuera de rango.");
    }
}

/// <summary>
/// Lumbrera de escape auxiliar independiente del escape principal, con su propia
/// geometría, área efectiva, Cd/mapas (vía <see cref="PistonPort"/>) y nombre.
/// `BranchDuct`, si se declara, es el conducto 1D propio entre la lumbrera y el
/// colector común; si es nulo, la lumbrera descarga directamente en el colector
/// (rama de longitud cero, límite del mismo modelo de unión).
/// </summary>
public sealed record AuxiliaryExhaustPort(string Id, PistonPort Port, DuctGeometry? BranchDuct = null)
{
    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(Id) || Port is null)
            throw new ArgumentException("Cada escape auxiliar requiere identificador y lumbrera.");
        BranchDuct?.Validate();
    }
}

/// <summary>
/// Unión común (colector/caja, volumen bien mezclado) de los conductos de escape
/// antes de la cámara de expansión. El escape principal puede llevar también un
/// conducto propio (`MainBranchDuct`); por defecto descarga directo en el colector.
/// </summary>
public sealed record AdvancedExhaust(double JunctionVolumeM3, IReadOnlyList<AuxiliaryExhaustPort> Auxiliary,
    DuctGeometry? MainBranchDuct = null)
{
    public void Validate()
    {
        if (!double.IsFinite(JunctionVolumeM3) || JunctionVolumeM3 is < .00005 or > .05 || Auxiliary is null ||
            Auxiliary.Count is < 1 or > 8)
            throw new ArgumentException("Escape avanzado: volumen de unión de 0,05–50 L y de 1 a 8 auxiliares.");
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var aux in Auxiliary)
        {
            aux.Validate();
            if (!ids.Add(aux.Id)) throw new ArgumentException("Los escapes auxiliares requieren identificadores únicos.");
        }
        MainBranchDuct?.Validate();
    }
}

/// <summary>
/// Boost port: lumbrera independiente cárter→cilindro (habitualmente junto al
/// escape, con techo más cercano al PMS y descarga en la parte alta), con
/// geometría y Cd/mapas propios. En Dino2 1.3 se modela como cara 0D
/// isentrópica en paralelo a los transfers (misma frontera que el transfer
/// agregado histórico), con paquetes de especies/energía/trazador conservados.
/// </summary>
public sealed record BoostPortDefinition(string Id, PistonPort Port)
{
    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(Id) || Port is null)
            throw new ArgumentException("Cada boost port requiere identificador y lumbrera.");
    }
}

/// <summary>
/// Opciones del indicador experimental de riesgo de detonación (integral de
/// Livengood–Wu con correlación de Douaud–Eyzat). `OctaneNumber` es el número
/// de octano **declarado por el usuario** para el combustible; no identifica
/// composición química (p. ej. la gasolina comercial de 95 RON no se convierte
/// en un combustible conocido). El integral no declara seguridad alguna.
/// </summary>
public sealed record TwoStrokeKnockOptions(double OctaneNumber = 95)
{
    public void Validate()
    {
        if (!double.IsFinite(OctaneNumber) || OctaneNumber is < 70 or > 110)
            throw new ArgumentException("ON fuera del intervalo de entrada [70,110]. Los valores fuera de PRF 80–100 son extrapolación.");
    }
}

/// <summary>
/// Combustión turbulenta cuasidemensional por entrainment (experimental, no
/// predeterminada). `TurbulenceCoefficient` escala la velocidad media del
/// pistón a intensidad turbulenta; `IntegralScaleFractionOfBore` fija la escala
/// de los remolinos incorporados `λ = fracción·B` del tiempo de quemado
/// `λ/S_L` (orden de 1–3 mm en motores pequeños en la literatura 0D de
/// entrainment; parámetro declarado, no medido del motor objetivo).
/// </summary>
public sealed record TwoStrokeEntrainmentCombustion(double TurbulenceCoefficient,
    double IntegralScaleFractionOfBore = 0.03)
{
    public void Validate()
    {
        if (!double.IsFinite(TurbulenceCoefficient + IntegralScaleFractionOfBore) ||
            TurbulenceCoefficient is < 0 or > 5 || IntegralScaleFractionOfBore is < .005 or > 1)
            throw new ArgumentException("Opciones de entrainment fuera de rango (C_turb 0–5, λ/B 0,005–1).");
    }
}

/// <summary>Research-only coupled two-zone combustion in the closed trapped-charge window.</summary>
public sealed record TwoStrokeTwoZoneEntrainment(double TurbulenceToMeanPistonSpeed,
    double IntegralScaleToBore, double KernelRadiusToBore, int GeometryIntervals = 32,
    double RelativeTolerance = 2e-6)
{
    public EntrainmentBurningFormulation BurningFormulation { get; init; } = EntrainmentBurningFormulation.PendingFirstOrder;
    public LaminarFlameSpeedCorrelation LaminarCorrelation { get; init; } = LaminarFlameSpeedCorrelation.MetghalchiKeck1982Isooctane;

    public void Validate()
    {
        if (!double.IsFinite(TurbulenceToMeanPistonSpeed + IntegralScaleToBore + KernelRadiusToBore + RelativeTolerance) ||
            TurbulenceToMeanPistonSpeed is < 0 or > 2 || IntegralScaleToBore is <= 0 or > 1 ||
            KernelRadiusToBore is <= 0 or > .2 || GeometryIntervals is < 8 or > 4096 ||
            RelativeTolerance is < 1e-10 or > 1e-3 || !Enum.IsDefined(BurningFormulation) || !Enum.IsDefined(LaminarCorrelation))
            throw new ArgumentException("Parámetros 2T entrainment fuera de rango.");
    }
}
