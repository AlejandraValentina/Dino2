using Dino2.Core.FourStroke;
using Dino2.Core.TwoStroke;

namespace Dino2.Core.Wizard;

/// <summary>Tipos de motor que atiende el asistente (WIZ-01 §1.2: monocilíndrico 4T/2T).</summary>
public enum WizardEngineKind { FourT, TwoT }

/// <summary>Los ocho pasos del asistente (WIZ-01 §2.1).</summary>
public enum WizardStep { Template = 0, Geometry = 1, Valvetrain = 2, Intake = 3, Exhaust = 4, Combustion = 5, Operating = 6, Review = 7 }

/// <summary>Estados del asistente (WIZ-01 §7.1): Draft → pasos 0..7 → Review → Created.</summary>
public enum WizardStatus { Draft, Editing, Review, Created }

/// <summary>Origen de un valor (WIZ-01 §4.3). Nunca se declara «validado».</summary>
public enum ProvenanceOrigin { Measured, Estimated, Undeclared }

/// <summary>Entrada de procedencia persistible por campo (WIZ-01 §4.3): clave estable, valor canónico SI + unidad, origen, referencia e incertidumbre opcional.</summary>
public sealed record ProvenanceEntry(string Key, double ValueCanonical, string Unit, ProvenanceOrigin Origin, string? Reference, string? Uncertainty)
{
    public ProvenanceEntry WithValue(double value) => this with { ValueCanonical = value };
}

/// <summary>Campo editable del borrador: valor canónico SI y unidad. La procedencia vive en <see cref="ProvenanceEntry"/>.</summary>
public sealed record WizardField(string Key, double Value, string Unit);

/// <summary>Error de validación accionable: campo y mensaje con el rango esperado (WIZ-01 §3.2).</summary>
public sealed record WizardValidationError(string Key, string Message);

/// <summary>Resultado de validación de un paso (WIZ-01 §3.2): ok / errores por campo.</summary>
public sealed record WizardStepValidation(WizardStep Step, bool IsValid, IReadOnlyList<WizardValidationError> Errors)
{
    public static WizardStepValidation Ok(WizardStep step) => new(step, true, Array.Empty<WizardValidationError>());
    public static WizardStepValidation Failed(WizardStep step, params WizardValidationError[] errors) => new(step, false, errors);
}

/// <summary>Claves canónicas de los campos del asistente y paso dueño de cada clave (WIZ-01 §4.3).</summary>
public static class WizardFields
{
    public const string ManualEditReference = "edición manual";
    public const string CoreDefaultReference = "default Core (prior estimado)";

    // 4T (Configuration.cs:101-106, 110-153, 63-66)
    public const string Bore = "geometry.boreM";
    public const string Stroke = "geometry.strokeM";
    public const string Rod = "geometry.rodLengthM";
    public const string Compression = "geometry.compressionRatio";
    public const string IntakeValveDiameter = "intakeValve.diameterM";
    public const string IntakeValveLift = "intakeValve.maximumLiftM";
    public const string IntakeValveCount = "intakeValve.count";
    public const string IntakeValveCd = "intakeValve.dischargeCoefficient";
    public const string IntakeValveOpens = "intakeValve.opensDeg";
    public const string IntakeValveCloses = "intakeValve.closesDeg";
    public const string ExhaustValveDiameter = "exhaustValve.diameterM";
    public const string ExhaustValveLift = "exhaustValve.maximumLiftM";
    public const string ExhaustValveCount = "exhaustValve.count";
    public const string ExhaustValveCd = "exhaustValve.dischargeCoefficient";
    public const string ExhaustValveOpens = "exhaustValve.opensDeg";
    public const string ExhaustValveCloses = "exhaustValve.closesDeg";
    public const string IntakePressure = "intake.pressurePa";
    public const string IntakeTemperature = "intake.temperatureK";
    public const string ExhaustPressure = "exhaust.pressurePa";
    public const string ExhaustTemperature = "exhaust.temperatureK";
    public const string SparkAdvance = "combustion.sparkAdvanceDeg";
    public const string IgnitionDelay = "combustion.ignitionDelayS";
    public const string BurnDuration = "combustion.durationS";
    public const string AirFuelRatio = "combustion.airFuelRatio";
    public const string LowerHeatingValue = "combustion.lowerHeatingValueJPerKg";
    public const string HeatReleaseEfficiency = "combustion.heatReleaseEfficiency";
    public const string WiebeExponent = "combustion.wiebeExponent";
    public const string RpmStart = "speeds.start";
    public const string RpmEnd = "speeds.end";
    public const string RpmStep = "speeds.step";

    // 2T (TwoStrokeConfiguration.cs:539-546, 643-677, 873-885)
    public const string CrankcaseMinimum = "crankcase.minimumM3";
    public const string TailPressure = "tail.pressurePa";
    public const string TailTemperature = "tail.temperatureK";
    public const string TransferRoof = "transfer.roofM";
    public const string TransferHeight = "transfer.heightM";
    public const string TransferWidth = "transfer.widthM";
    public const string TransferThroat = "transfer.throatM2";
    public const string TransferCd = "transfer.cd";
    public const string ExhaustPortRoof = "exhaust.roofM";
    public const string ExhaustPortHeight = "exhaust.heightM";
    public const string ExhaustPortWidth = "exhaust.widthM";
    public const string ExhaustPortThroat = "exhaust.throatM2";
    public const string ExhaustPortCd = "exhaust.cd";
    public const string ReedThroat = "reed.throatM2";
    public const string ReedPerimeter = "reed.perimeterM";
    public const string ReedLimit = "reed.limitM";
    public const string ReedStiffness = "reed.stiffnessNPerM";
    public const string ReedOpeningPressure = "reed.openingPressurePa";
    public const string ReedCd = "reed.cd";
    public const string CombustionAdvance = "combustion.advanceDeg";
    public const string CombustionDelay = "combustion.delayS";
    public const string CombustionDuration = "combustion.durationS";
    public const string CombustionBurnFraction = "combustion.burnFraction";

    private static readonly Dictionary<string, WizardStep> StepByKey = new(StringComparer.Ordinal)
    {
        [Bore] = WizardStep.Geometry, [Stroke] = WizardStep.Geometry, [Rod] = WizardStep.Geometry, [Compression] = WizardStep.Geometry,
        [IntakeValveDiameter] = WizardStep.Valvetrain, [IntakeValveLift] = WizardStep.Valvetrain, [IntakeValveCount] = WizardStep.Valvetrain,
        [IntakeValveCd] = WizardStep.Valvetrain, [IntakeValveOpens] = WizardStep.Valvetrain, [IntakeValveCloses] = WizardStep.Valvetrain,
        [ExhaustValveDiameter] = WizardStep.Valvetrain, [ExhaustValveLift] = WizardStep.Valvetrain, [ExhaustValveCount] = WizardStep.Valvetrain,
        [ExhaustValveCd] = WizardStep.Valvetrain, [ExhaustValveOpens] = WizardStep.Valvetrain, [ExhaustValveCloses] = WizardStep.Valvetrain,
        [TransferRoof] = WizardStep.Valvetrain, [TransferHeight] = WizardStep.Valvetrain, [TransferWidth] = WizardStep.Valvetrain,
        [TransferThroat] = WizardStep.Valvetrain, [TransferCd] = WizardStep.Valvetrain,
        [ExhaustPortRoof] = WizardStep.Valvetrain, [ExhaustPortHeight] = WizardStep.Valvetrain, [ExhaustPortWidth] = WizardStep.Valvetrain,
        [ExhaustPortThroat] = WizardStep.Valvetrain, [ExhaustPortCd] = WizardStep.Valvetrain,
        [ReedThroat] = WizardStep.Valvetrain, [ReedPerimeter] = WizardStep.Valvetrain, [ReedLimit] = WizardStep.Valvetrain,
        [ReedStiffness] = WizardStep.Valvetrain, [ReedOpeningPressure] = WizardStep.Valvetrain, [ReedCd] = WizardStep.Valvetrain,
        [IntakePressure] = WizardStep.Intake, [IntakeTemperature] = WizardStep.Intake, [CrankcaseMinimum] = WizardStep.Intake,
        [ExhaustPressure] = WizardStep.Exhaust, [ExhaustTemperature] = WizardStep.Exhaust,
        [TailPressure] = WizardStep.Exhaust, [TailTemperature] = WizardStep.Exhaust,
        [SparkAdvance] = WizardStep.Combustion, [IgnitionDelay] = WizardStep.Combustion, [BurnDuration] = WizardStep.Combustion,
        [AirFuelRatio] = WizardStep.Combustion, [LowerHeatingValue] = WizardStep.Combustion, [HeatReleaseEfficiency] = WizardStep.Combustion,
        [WiebeExponent] = WizardStep.Combustion, [CombustionAdvance] = WizardStep.Combustion, [CombustionDelay] = WizardStep.Combustion,
        [CombustionDuration] = WizardStep.Combustion, [CombustionBurnFraction] = WizardStep.Combustion,
        [RpmStart] = WizardStep.Operating, [RpmEnd] = WizardStep.Operating, [RpmStep] = WizardStep.Operating,
    };

    /// <summary>Paso dueño de una clave canónica; null si la clave no pertenece al asistente.</summary>
    public static WizardStep? StepFor(string key) => StepByKey.TryGetValue(key, out var step) ? step : null;

    /// <summary>Todas las claves canónicas conocidas (4T y 2T).</summary>
    public static IReadOnlyCollection<string> KnownKeys => StepByKey.Keys;

    private static readonly Dictionary<WizardEngineKind, HashSet<string>> KeysByEngine = new()
    {
        [WizardEngineKind.FourT] = new HashSet<string>(KeysOf(WizardDefaults.For(WizardEngineKind.FourT)), StringComparer.Ordinal),
        [WizardEngineKind.TwoT] = new HashSet<string>(KeysOf(WizardDefaults.For(WizardEngineKind.TwoT)), StringComparer.Ordinal),
    };

    private static IEnumerable<string> KeysOf(IReadOnlyDictionary<WizardStep, IReadOnlyDictionary<string, WizardField>> defaults)
    {
        foreach (var values in defaults.Values)
            foreach (var key in values.Keys)
                yield return key;
    }

    /// <summary>Claves aplicables al tipo de motor (las de sus defaults); una clave conocida pero ajena al motor se rechaza (WIZ-02).</summary>
    public static bool IsApplicable(WizardEngineKind engine, string key) => KeysByEngine[engine].Contains(key);
}

/// <summary>
/// Opción del paso de combustible/combustión presentada como fija, disponible o bloqueada con su causa
/// (WIZ-01 §4.2: las opciones bloqueadas se muestran como bloqueadas con causa, no se ocultan). Las causas
/// citan el Core existente; el asistente no inventa dominios ni modelos.
/// </summary>
public sealed record WizardOption(string Key, string Label, string State, string Reason)
{
    /// <summary>Estados posibles de una opción presentada en el paso.</summary>
    public const string FixedState = "fija";
    public const string AvailableState = "disponible";
    public const string BlockedState = "bloqueada";

    public bool IsBlocked => State == BlockedState;
}

/// <summary>
/// Opciones de combustible y modelos de combustión por tipo de motor (dictamen WIZ-04, hallazgo 2):
/// el flujo declara el dominio fijo y enumera las alternativas con su estado y causa citada de Core.
/// </summary>
public static class WizardCombustionOptions
{
    /// <summary>Opciones del paso de combustible/combustión para el tipo de motor.</summary>
    public static IReadOnlyList<WizardOption> For(WizardEngineKind engine) =>
        engine == WizardEngineKind.TwoT ? TwoT() : FourT();

    private static IReadOnlyList<WizardOption> FourT() => new WizardOption[]
    {
        new("fuel.domain", "Combustible: iso-octano (dominio fijo del modelo)", WizardOption.FixedState,
            "El dominio iso-octano lo establecen los ModelId del modelo 4T en Thermochemistry/ModelOptions.cs:28-30 " +
            "(four-stroke-isooctane-frozen-v2 / -equilibrium-v3 / -entrainment-two-zone-v1) y la evidencia Default " +
            "«Iso-octano; phi 0.8–1» (:46); el modelo es pseudo-aire premezclado (Configuration.cs:85-86); " +
            "el poder calorífico sí es editable vía combustion.lowerHeatingValueJPerKg (Configuration.cs:51-52)."),
        new("combustion.model.wiebe", "Wiebe (modelo único del flujo)", WizardOption.AvailableState,
            "Combustion expone avance, retardo, duración, AFR, PCI, eficiencia y exponente de Wiebe " +
            "(Configuration.cs:51-57); DurationDeg es la alternativa angular de la duración (Configuration.cs:54-55)."),
        new("combustion.supercharging", "Sobrealimentación acoplada en media", WizardOption.BlockedState,
            "Supercharging existe en el modelo (Configuration.cs:93-95) pero requiere más parámetros que el flujo no expone; " +
            "se configura en el editor avanzado, no se oculta ni se ofrece como válida aquí."),
    };

    private static IReadOnlyList<WizardOption> TwoT() => new WizardOption[]
    {
        new("fuel.domain", "Combustible: iso-octano (dominio fijo del modelo)", WizardOption.FixedState,
            "El modelo 2T se declara «two-stroke-reed-expansion-isooctane-v1» (TwoStrokeConfiguration.cs:406); " +
            "TwoStrokeCombustion no tiene campo de poder calorífico (TwoStrokeConfiguration.cs:274) y el simulador usa " +
            "SpeciesThermodynamics.LowerHeatingValue; el AFR sí es editable (combustion.airFuelRatio)."),
        new("combustion.model.wiebe", "Wiebe (modelo por defecto del flujo)", WizardOption.AvailableState,
            "TwoStrokeCombustion expone AdvanceDeg, DelayS, DurationS, BurnFraction y WiebeExponent " +
            "(TwoStrokeConfiguration.cs:274); rangos citados en TwoStrokeConfiguration.cs:873-885."),
        new("combustion.model.galindo2011", "Galindo 2011 global · correlación empírica 2T", WizardOption.AvailableState,
            "Opción seleccionable en combustion.correlation. Usa densidad a la chispa, c_m, avance y residuo; requiere x_r < 1/2,06. " +
            "Eq. (14), Galindo et al., Applied Thermal Engineering 31 (2011), 1190–1199, doi:10.1016/j.applthermaleng.2010.12.020. " +
            "Evidencia experimental publicada no valida otros motores ni la predicción Dino2."),
        new("combustion.model.turbulent", "Duración turbulenta MK", WizardOption.BlockedState,
            "TurbulentCombustion es experimental (TwoStrokeConfiguration.cs:429, revisión «-turbulent-burn-v1-experimental» " +
            ":500) y es excluyente con el entrainment (TwoStrokeConfiguration.cs:704-705); el flujo no expone sus parámetros."),
        new("combustion.model.knock", "Indicador de detonación Livengood–Wu/Douaud–Eyzat", WizardOption.BlockedState,
            "Knock es un indicador experimental (TwoStrokeConfiguration.cs:441, revisión «-knock-livengoodwu-v1-experimental» " +
            ":504); no forma parte del flujo básico."),
        new("combustion.model.entrainment", "Combustión cuasidemensional por entrainment", WizardOption.BlockedState,
            "EntrainmentCombustion es experimental y solo de banco (TwoStrokeConfiguration.cs:444, revisión " +
            "«-entrainment-bench-only-v2» :505); excluyente con la duración turbulenta (:704-705)."),
        new("combustion.model.twoZone", "Two-zone entrainment acoplado", WizardOption.BlockedState,
            "TwoZoneEntrainment exige carga húmeda NASA congelada, transferencia Hohenberg y conductos/auxiliares de cilindro " +
            "desactivados (TwoStrokeConfiguration.cs:698-703), incompatible con los conductos del flujo."),
    };
}

/// <summary>
/// Sección del modelo Core que el asistente no expone y cuyo valor hereda el proyecto creado del template
/// Example (dictamen WIZ-04, hallazgos 5-6: la herencia silenciosa se declara con causa, WIZ-01 §4.2).
/// La causa cita la sección y su línea en Core; el asistente no inventa valores ni dominios. La
/// configuración editable de estas secciones queda pendiente (WIZ-04-F1/F2); se declaran, no se ocultan.
/// </summary>
public sealed record WizardInheritedSection(string Key, string Label, string Value, string Reason);

/// <summary>
/// Manifiesto declarado de las secciones que CreateTwoStroke/CreateFourStroke heredan de Example sin
/// exponer (WizardWindow.cs). Se presenta en la Revisión con su causa citada de Core.
/// </summary>
public static class WizardInheritedDefaults
{
    /// <summary>Secciones heredadas del template Example para el tipo de motor, con causa citada de Core.</summary>
    public static IReadOnlyList<WizardInheritedSection> For(WizardEngineKind engine) =>
        engine == WizardEngineKind.TwoT ? TwoT() : FourT();

    private static IReadOnlyList<WizardInheritedSection> FourT() => new WizardInheritedSection[]
    {
        new("thermal", "Térmica (temperatura de pared y Hohenberg)", "pared 450 K · Hohenberg ×1",
            "FourStrokeConfiguration.Example aporta ThermalBoundary(450, 1) (FourStroke/Configuration.cs:101-106); " +
            "el asistente no expone la térmica; Core valida pared 250–700 K y Hohenberg 0–3 (Configuration.cs:154-155). " +
            "Editable en el editor avanzado; el asistente no la declara validada."),
        new("friction", "Fricción (pérdidas mecánicas)", "constante 50000 Pa · pico ×0.006 · lineal 9000 · cuadrática 45",
            "Example aporta MechanicalLosses(50000, .006, 9000, 45) (FourStroke/Configuration.cs:101-106); " +
            "el asistente no expone la fricción; Core valida cada coeficiente (Configuration.cs:156-159)."),
        new("solver", "Solver (integración)", "SolverSettings.Default: paso 0.5°, tolerancias 2e-7/1e-6, 60 ciclos",
            "Example usa SolverSettings.Default (FourStroke/Configuration.cs:106; default :82); " +
            "el asistente no expone el solver; Core valida paso 0.025–4°, tolerancias y 3–200 ciclos (Configuration.cs:160-163)."),
        new("thermochemistry", "Termoquímica (ley de combustión)", "nula → Wiebe prescrita",
            "Example deja Thermochemistry nula (FourStroke/Configuration.cs:90, 101-106); " +
            "OperatingPointError trata la ley nula como prescrita (Configuration.cs:205). " +
            "El asistente no expone leyes alternativas ni su acoplamiento con la duración angular."),
        new("ducts", "Conductos (dinámica de gases 1D)", "nulos → sin conductos",
            "Example deja Ducts nulos (FourStroke/Configuration.cs:91, 101-106); el acoplamiento de conductos 1D " +
            "exige equilibrio UV (Configuration.cs:167-172) y más parámetros de los que el flujo expone."),
        new("supercharging", "Sobrealimentación", "nula → atmosférico",
            "Example deja Supercharging nula (FourStroke/Configuration.cs:93-95, 101-106); " +
            "ya se presenta bloqueada con causa en el paso de combustión (WizardCombustionOptions); " +
            "editable en el editor avanzado."),
    };

    private static IReadOnlyList<WizardInheritedSection> TwoT() => new WizardInheritedSection[]
    {
        new("intakeDuct", "Conducto de admisión", "largo 0.14 m · depósito/válvula 0.031 m · 12 celdas",
            "Example aporta DuctGeometry(.14, .031, .031, 12) (TwoStroke/TwoStrokeConfiguration.cs:542; " +
            "record en GasDynamics/DuctMesh.cs:11); el asistente no expone el conducto; editable en el editor avanzado."),
        new("expansion", "Cámara de expansión", "entrada 0.035 m · cabecera 0.17 m · difusor 0.27 m · panza 0.085 m · cono 0.20 m · stinger 0.018 m · 32 celdas",
            "Example aporta ExpansionChamber(.035, .17, .27, .085, .13, .20, .018, .13, 32) " +
            "(TwoStroke/TwoStrokeConfiguration.cs:543; record :171-172); el asistente no expone la expansión; " +
            "sus segmentos y restricción local quedan en el editor avanzado."),
        new("freshExtraction", "Relación de extracción fresca", "1",
            "Example deja FreshExtractionRatio 1 (TwoStroke/TwoStrokeConfiguration.cs:543); " +
            "el asistente no la expone; editable en el editor avanzado."),
        new("thermal", "Térmica (temperatura de pared y Hohenberg)", "pared 440 K · Hohenberg ×1",
            "Example aporta ThermalBoundary(440, 1) (TwoStroke/TwoStrokeConfiguration.cs:545; record compartido " +
            "FourStroke/Configuration.cs:58); el asistente no expone la térmica."),
        new("friction", "Fricción (pérdidas mecánicas)", "constante 42000 Pa · pico ×0.004 · lineal 4500 · cuadrática 45",
            "Example aporta MechanicalLosses(42000, .004, 4500, 45) (TwoStroke/TwoStrokeConfiguration.cs:545; " +
            "record compartido FourStroke/Configuration.cs:59); el asistente no expone la fricción."),
        new("numerics", "Numérica (integración)", "Muscl · paso 0.65° · Courant 0.44 · tolerancia 5e-5 · 160 ciclos · exterior Riemann histórico",
            "Example aporta TwoStrokeNumerics(.65, .44, 5e-5, 160, DuctScheme.Muscl) con Exterior HistoricalRiemann " +
            "(TwoStroke/TwoStrokeConfiguration.cs:546; record :296); el asistente no expone la numérica."),
        new("chamberWalls", "Paredes de cámara medidas", "nulas → desactivadas",
            "Example deja ChamberWalls nula (TwoStroke/TwoStrokeConfiguration.cs:449, 539-546); " +
            "la revisión «-measured-chamber-walls-v1» (:496) solo se activa al declararla."),
        new("cylinderHeatTransfer", "Transferencia de calor de cilindro", "nula → desactivada",
            "Example deja CylinderHeatTransfer nula (TwoStroke/TwoStrokeConfiguration.cs:451, 539-546); " +
            "la revisión «-cylinder-heat-transfer-v1» (:497) solo se activa al declararla."),
        new("advancedOptions", "Opciones avanzadas (admisión, escape, combustión, sobrealimentación)", "nulas/por defecto → modelo histórico",
            "Example deja nulas: admisión rotaria/pistón (:425-427), powervalve (:432), escape auxiliar (:435), " +
            "boost ports (:438), combustión turbulenta (:429), knock (:441), entrainment (:444), two-zone (:447), " +
            "sobrealimentación/turbo (:457-459) (TwoStroke/TwoStrokeConfiguration.cs:539-546). " +
            "Sus exclusividades las valida Core; la configuración editable queda pendiente (WIZ-04-F1)."),
    };
}

/// <summary>Defaults del asistente tomados de los templates existentes de Core, etiquetados «prior estimado» (WIZ-01 §2.1, §4.2).</summary>
public static class WizardDefaults
{
    /// <summary>Campos por paso para el tipo de motor, con procedencia Estimated y referencia de default Core.</summary>
    public static IReadOnlyDictionary<WizardStep, IReadOnlyDictionary<string, WizardField>> For(WizardEngineKind engine) =>
        engine == WizardEngineKind.FourT ? FourT() : TwoT();

    private static WizardField Field(string key, double value, string unit) => new(key, value, unit);

    private static IReadOnlyDictionary<WizardStep, IReadOnlyDictionary<string, WizardField>> FourT()
    {
        var example = FourStrokeConfiguration.Example; // Configuration.cs:101-106
        return new Dictionary<WizardStep, IReadOnlyDictionary<string, WizardField>>
        {
            [WizardStep.Geometry] = new Dictionary<string, WizardField>
            {
                [WizardFields.Bore] = Field(WizardFields.Bore, example.Geometry.BoreM, "m"),
                [WizardFields.Stroke] = Field(WizardFields.Stroke, example.Geometry.StrokeM, "m"),
                [WizardFields.Rod] = Field(WizardFields.Rod, example.Geometry.RodLengthM, "m"),
                [WizardFields.Compression] = Field(WizardFields.Compression, example.Geometry.CompressionRatio, "-"),
            },
            [WizardStep.Valvetrain] = new Dictionary<string, WizardField>
            {
                [WizardFields.IntakeValveDiameter] = Field(WizardFields.IntakeValveDiameter, example.IntakeValve.DiameterM, "m"),
                [WizardFields.IntakeValveLift] = Field(WizardFields.IntakeValveLift, example.IntakeValve.MaximumLiftM, "m"),
                [WizardFields.IntakeValveCount] = Field(WizardFields.IntakeValveCount, example.IntakeValve.Count, "1"),
                [WizardFields.IntakeValveCd] = Field(WizardFields.IntakeValveCd, example.IntakeValve.DischargeCoefficient, "-"),
                [WizardFields.IntakeValveOpens] = Field(WizardFields.IntakeValveOpens, example.IntakeValve.OpensDeg, "°"),
                [WizardFields.IntakeValveCloses] = Field(WizardFields.IntakeValveCloses, example.IntakeValve.ClosesDeg, "°"),
                [WizardFields.ExhaustValveDiameter] = Field(WizardFields.ExhaustValveDiameter, example.ExhaustValve.DiameterM, "m"),
                [WizardFields.ExhaustValveLift] = Field(WizardFields.ExhaustValveLift, example.ExhaustValve.MaximumLiftM, "m"),
                [WizardFields.ExhaustValveCount] = Field(WizardFields.ExhaustValveCount, example.ExhaustValve.Count, "1"),
                [WizardFields.ExhaustValveCd] = Field(WizardFields.ExhaustValveCd, example.ExhaustValve.DischargeCoefficient, "-"),
                [WizardFields.ExhaustValveOpens] = Field(WizardFields.ExhaustValveOpens, example.ExhaustValve.OpensDeg, "°"),
                [WizardFields.ExhaustValveCloses] = Field(WizardFields.ExhaustValveCloses, example.ExhaustValve.ClosesDeg, "°"),
            },
            [WizardStep.Intake] = new Dictionary<string, WizardField>
            {
                [WizardFields.IntakePressure] = Field(WizardFields.IntakePressure, example.Intake.PressurePa, "Pa"),
                [WizardFields.IntakeTemperature] = Field(WizardFields.IntakeTemperature, example.Intake.TemperatureK, "K"),
            },
            [WizardStep.Exhaust] = new Dictionary<string, WizardField>
            {
                [WizardFields.ExhaustPressure] = Field(WizardFields.ExhaustPressure, example.Exhaust.PressurePa, "Pa"),
                [WizardFields.ExhaustTemperature] = Field(WizardFields.ExhaustTemperature, example.Exhaust.TemperatureK, "K"),
            },
            [WizardStep.Combustion] = new Dictionary<string, WizardField>
            {
                [WizardFields.SparkAdvance] = Field(WizardFields.SparkAdvance, example.Combustion.SparkAdvanceDeg, "°"),
                [WizardFields.IgnitionDelay] = Field(WizardFields.IgnitionDelay, example.Combustion.IgnitionDelayS, "s"),
                [WizardFields.BurnDuration] = Field(WizardFields.BurnDuration, example.Combustion.DurationS, "s"),
                [WizardFields.AirFuelRatio] = Field(WizardFields.AirFuelRatio, example.Combustion.AirFuelRatio, "-"),
                [WizardFields.LowerHeatingValue] = Field(WizardFields.LowerHeatingValue, example.Combustion.LowerHeatingValueJPerKg, "J/kg"),
                [WizardFields.HeatReleaseEfficiency] = Field(WizardFields.HeatReleaseEfficiency, example.Combustion.HeatReleaseEfficiency, "-"),
                [WizardFields.WiebeExponent] = Field(WizardFields.WiebeExponent, example.Combustion.WiebeExponent, "-"),
            },
            [WizardStep.Operating] = new Dictionary<string, WizardField>
            {
                [WizardFields.RpmStart] = Field(WizardFields.RpmStart, example.Speeds.Start, "RPM"),
                [WizardFields.RpmEnd] = Field(WizardFields.RpmEnd, example.Speeds.End, "RPM"),
                [WizardFields.RpmStep] = Field(WizardFields.RpmStep, example.Speeds.Step, "RPM"),
            },
        };
    }

    private static IReadOnlyDictionary<WizardStep, IReadOnlyDictionary<string, WizardField>> TwoT()
    {
        var example = TwoStrokeConfiguration.Example; // TwoStrokeConfiguration.cs:539-546
        return new Dictionary<WizardStep, IReadOnlyDictionary<string, WizardField>>
        {
            [WizardStep.Geometry] = new Dictionary<string, WizardField>
            {
                [WizardFields.Bore] = Field(WizardFields.Bore, example.Geometry.BoreM, "m"),
                [WizardFields.Stroke] = Field(WizardFields.Stroke, example.Geometry.StrokeM, "m"),
                [WizardFields.Rod] = Field(WizardFields.Rod, example.Geometry.RodLengthM, "m"),
                [WizardFields.Compression] = Field(WizardFields.Compression, example.Geometry.CompressionRatio, "-"),
            },
            [WizardStep.Valvetrain] = new Dictionary<string, WizardField>
            {
                [WizardFields.TransferRoof] = Field(WizardFields.TransferRoof, example.Transfer.RoofM, "m"),
                [WizardFields.TransferHeight] = Field(WizardFields.TransferHeight, example.Transfer.HeightM, "m"),
                [WizardFields.TransferWidth] = Field(WizardFields.TransferWidth, example.Transfer.WidthM, "m"),
                [WizardFields.TransferThroat] = Field(WizardFields.TransferThroat, example.Transfer.ThroatM2, "m²"),
                [WizardFields.TransferCd] = Field(WizardFields.TransferCd, example.Transfer.Cd, "-"),
                [WizardFields.ExhaustPortRoof] = Field(WizardFields.ExhaustPortRoof, example.Exhaust.RoofM, "m"),
                [WizardFields.ExhaustPortHeight] = Field(WizardFields.ExhaustPortHeight, example.Exhaust.HeightM, "m"),
                [WizardFields.ExhaustPortWidth] = Field(WizardFields.ExhaustPortWidth, example.Exhaust.WidthM, "m"),
                [WizardFields.ExhaustPortThroat] = Field(WizardFields.ExhaustPortThroat, example.Exhaust.ThroatM2, "m²"),
                [WizardFields.ExhaustPortCd] = Field(WizardFields.ExhaustPortCd, example.Exhaust.Cd, "-"),
                [WizardFields.ReedThroat] = Field(WizardFields.ReedThroat, example.Reed.ThroatM2, "m²"),
                [WizardFields.ReedPerimeter] = Field(WizardFields.ReedPerimeter, example.Reed.PerimeterM, "m"),
                [WizardFields.ReedLimit] = Field(WizardFields.ReedLimit, example.Reed.LimitM, "m"),
                [WizardFields.ReedStiffness] = Field(WizardFields.ReedStiffness, example.Reed.StiffnessNPerM, "N/m"),
                [WizardFields.ReedOpeningPressure] = Field(WizardFields.ReedOpeningPressure, example.Reed.OpeningPressurePa, "Pa"),
                [WizardFields.ReedCd] = Field(WizardFields.ReedCd, example.Reed.Cd, "-"),
            },
            [WizardStep.Intake] = new Dictionary<string, WizardField>
            {
                [WizardFields.IntakePressure] = Field(WizardFields.IntakePressure, example.Intake.PressurePa, "Pa"),
                [WizardFields.IntakeTemperature] = Field(WizardFields.IntakeTemperature, example.Intake.TemperatureK, "K"),
                [WizardFields.CrankcaseMinimum] = Field(WizardFields.CrankcaseMinimum, example.CrankcaseMinimumM3, "m³"),
            },
            [WizardStep.Exhaust] = new Dictionary<string, WizardField>
            {
                [WizardFields.TailPressure] = Field(WizardFields.TailPressure, example.Tail.PressurePa, "Pa"),
                [WizardFields.TailTemperature] = Field(WizardFields.TailTemperature, example.Tail.TemperatureK, "K"),
            },
            [WizardStep.Combustion] = new Dictionary<string, WizardField>
            {
                [WizardFields.CombustionAdvance] = Field(WizardFields.CombustionAdvance, example.Combustion.AdvanceDeg, "°"),
                [WizardFields.CombustionDelay] = Field(WizardFields.CombustionDelay, example.Combustion.DelayS, "s"),
                [WizardFields.CombustionDuration] = Field(WizardFields.CombustionDuration, example.Combustion.DurationS, "s"),
                [WizardFields.AirFuelRatio] = Field(WizardFields.AirFuelRatio, example.Combustion.AirFuelRatio, "-"),
                [WizardFields.CombustionBurnFraction] = Field(WizardFields.CombustionBurnFraction, example.Combustion.BurnFraction, "-"),
                [WizardFields.WiebeExponent] = Field(WizardFields.WiebeExponent, example.Combustion.WiebeExponent, "-"),
            },
            [WizardStep.Operating] = new Dictionary<string, WizardField>
            {
                [WizardFields.RpmStart] = Field(WizardFields.RpmStart, example.Speeds.Start, "RPM"),
                [WizardFields.RpmEnd] = Field(WizardFields.RpmEnd, example.Speeds.End, "RPM"),
                [WizardFields.RpmStep] = Field(WizardFields.RpmStep, example.Speeds.Step, "RPM"),
            },
        };
    }
}
