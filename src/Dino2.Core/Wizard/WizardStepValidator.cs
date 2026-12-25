using Dino2.Core.FourStroke;

namespace Dino2.Core.Wizard;

/// <summary>
/// Validadores de paso puros y deterministas del asistente (WIZ-01 §3). No definen rangos nuevos:
/// reutilizan la API pública de Core (<see cref="FourStrokeConfiguration.ValidateGeometry"/>, <see cref="RpmRange.Validate"/>)
/// o citan los rangos existentes de <c>FourStroke/Configuration.cs</c> (4T) y <c>TwoStrokeConfiguration.cs</c> (2T).
/// Las pruebas de Dino2.Tests cotejan estos rangos contra el comportamiento real de Core.
/// </summary>
public static class WizardStepValidator
{
    /// <summary>Valida un paso contra el mapa completo de campos (los rangos de lumbreras dependen del bore: WIZ-01 §2.2).</summary>
    public static WizardStepValidation Validate(WizardEngineKind engine, WizardStep step, IReadOnlyDictionary<string, WizardField> fields) => step switch
    {
        WizardStep.Template => WizardStepValidation.Ok(step),
        WizardStep.Geometry => engine == WizardEngineKind.FourT ? FourTGeometry(fields) : TwoTGeometry(fields),
        WizardStep.Valvetrain => engine == WizardEngineKind.FourT ? FourTValvetrain(fields) : TwoTValvetrain(fields),
        WizardStep.Intake => engine == WizardEngineKind.FourT ? FourTIntake(fields) : TwoTIntake(fields),
        WizardStep.Exhaust => engine == WizardEngineKind.FourT ? FourTExhaust(fields) : TwoTExhaust(fields),
        WizardStep.Combustion => engine == WizardEngineKind.FourT ? FourTCombustion(fields) : TwoTCombustion(fields),
        WizardStep.Operating => Operating(engine, fields),
        WizardStep.Review => WizardStepValidation.Ok(step),
        _ => throw new ArgumentOutOfRangeException(nameof(step)),
    };

    private static WizardStepValidation FourTGeometry(IReadOnlyDictionary<string, WizardField> fields)
    {
        var reader = new Reader(fields);
        // Comprobaciones específicas por campo con los rangos ya citados de Core (FourStroke/Configuration.cs:108-114):
        // bore/carrera .02–.2 m, biela .75·carrera–.5 m, CR 4–16 (dictamen WIZ-03: el error debe llegar al campo).
        reader.Range(WizardFields.Bore, .02, .2, "m");
        reader.Range(WizardFields.Stroke, .02, .2, "m");
        double stroke = reader.Get(WizardFields.Stroke);
        reader.Range(WizardFields.Rod, stroke * .75, .5, "m");
        reader.Range(WizardFields.Compression, 4, 16, "-");
        // El validador público de Core solo aporta reglas agregadas si las comprobaciones por campo pasaron;
        // «geometry» se conserva para esa regla agregada.
        if (reader.ErrorCount == 0)
        {
            try
            {
                FourStrokeConfiguration.ValidateGeometry(new CylinderGeometry(
                    reader.Get(WizardFields.Bore), reader.Get(WizardFields.Stroke),
                    reader.Get(WizardFields.Rod), reader.Get(WizardFields.Compression)));
            }
            catch (ArgumentException e) { reader.Add(new WizardValidationError("geometry", e.Message)); }
        }
        return reader.Result(WizardStep.Geometry);
    }

    private static WizardStepValidation TwoTGeometry(IReadOnlyDictionary<string, WizardField> fields)
    {
        var reader = new Reader(fields);
        // Rangos citados de TwoStrokeConfiguration.cs:643-648 (Check es privado; cotejados con Core en las pruebas).
        reader.Range(WizardFields.Bore, .02, .12, "m");
        reader.Range(WizardFields.Stroke, .02, .12, "m");
        double stroke = reader.Get(WizardFields.Stroke);
        reader.Range(WizardFields.Rod, stroke * .75, .3, "m");
        reader.Range(WizardFields.Compression, 4, 25, "-");
        return reader.Result(WizardStep.Geometry);
    }

    private static WizardStepValidation FourTValvetrain(IReadOnlyDictionary<string, WizardField> fields)
    {
        var reader = new Reader(fields);
        double bore = reader.Get(WizardFields.Bore); // dependencia entre pasos (WIZ-01 §2.2)
        Valve(reader, "intakeValve", bore, WizardFields.IntakeValveDiameter, WizardFields.IntakeValveLift,
            WizardFields.IntakeValveCount, WizardFields.IntakeValveCd, WizardFields.IntakeValveOpens, WizardFields.IntakeValveCloses, -60, 30, 180, 300);
        Valve(reader, "exhaustValve", bore, WizardFields.ExhaustValveDiameter, WizardFields.ExhaustValveLift,
            WizardFields.ExhaustValveCount, WizardFields.ExhaustValveCd, WizardFields.ExhaustValveOpens, WizardFields.ExhaustValveCloses, 420, 570, 700, 780);
        return reader.Result(WizardStep.Valvetrain);
    }

    // Rangos citados de FourStroke/Configuration.cs:127-138.
    private static void Valve(Reader reader, string name, double bore, string diameter, string lift, string count,
        string cd, string opens, string closes, double opensMin, double opensMax, double closesMin, double closesMax)
    {
        reader.Range(diameter, .005, bore * .7, "m");
        reader.Range(lift, .0001, .025, "m");
        reader.IntegerRange(count, 1, 3);
        reader.Range(cd, .1, 1, "-");
        reader.Range(opens, opensMin, opensMax, "°");
        reader.Range(closes, closesMin, closesMax, "°");
    }

    private static WizardStepValidation TwoTValvetrain(IReadOnlyDictionary<string, WizardField> fields)
    {
        var reader = new Reader(fields);
        double bore = reader.Get(WizardFields.Bore);
        double stroke = reader.Get(WizardFields.Stroke);
        double displacement = Math.PI / 4 * bore * bore * stroke; // Cilindrada (Configuration.cs:10)
        Port(reader, WizardFields.TransferRoof, WizardFields.TransferHeight, WizardFields.TransferWidth,
            WizardFields.TransferThroat, WizardFields.TransferCd, bore, stroke, displacement, "transfer");
        Port(reader, WizardFields.ExhaustPortRoof, WizardFields.ExhaustPortHeight, WizardFields.ExhaustPortWidth,
            WizardFields.ExhaustPortThroat, WizardFields.ExhaustPortCd, bore, stroke, displacement, "exhaust");
        // Regla entre lumbreras citada de TwoStrokeConfiguration.cs:668-669: el escape debe abrir antes
        // (techo menor, GeometricOpeningArea expone cuando pistonTravel > RoofM) y cerrar después que los transfers.
        double transferRoof = reader.Get(WizardFields.TransferRoof);
        double exhaustRoof = reader.Get(WizardFields.ExhaustPortRoof);
        if (exhaustRoof >= transferRoof)
            reader.Add(new WizardValidationError(WizardFields.ExhaustPortRoof,
                $"El escape debe abrir antes y cerrar después que los transfers (techo escape {exhaustRoof:0.####} m ≥ techo de transfer {transferRoof:0.####} m)."));
        // Rangos de láminas citados de TwoStrokeConfiguration.cs:672-677.
        reader.Range(WizardFields.ReedThroat, 1e-5, .01, "m²");
        reader.Range(WizardFields.ReedPerimeter, .01, 1.5, "m");
        reader.Range(WizardFields.ReedLimit, .0002, .03, "m");
        reader.Range(WizardFields.ReedStiffness, 50, 10000, "N/m");
        reader.Range(WizardFields.ReedOpeningPressure, 0, 3000, "Pa");
        reader.Range(WizardFields.ReedCd, .1, 1, "-");
        return reader.Result(WizardStep.Valvetrain);
    }

    // Rangos citados de TwoStrokeConfiguration.cs:659-667.
    private static void Port(Reader reader, string roof, string height, string width, string throat, string cd,
        double bore, double stroke, double displacement, string name)
    {
        double roofValue = reader.Get(roof);
        reader.Range(roof, .15 * stroke, .97 * stroke, "m");
        reader.Range(height, .0005, stroke - roofValue, "m");
        reader.Range(width, .001, Math.PI * bore, "m");
        reader.Range(throat, 1e-6, displacement / stroke, "m²");
        reader.Range(cd, .1, 1, "-");
    }

    private static WizardStepValidation FourTIntake(IReadOnlyDictionary<string, WizardField> fields)
    {
        var reader = new Reader(fields);
        Reservoir(reader, WizardFields.IntakePressure, WizardFields.IntakeTemperature);
        return reader.Result(WizardStep.Intake);
    }

    // Rangos citados de FourStroke/Configuration.cs:122-126.
    private static void Reservoir(Reader reader, string pressure, string temperature)
    {
        reader.Range(pressure, 20000, 300000, "Pa");
        reader.Range(temperature, 250, 1500, "K");
    }

    private static WizardStepValidation TwoTIntake(IReadOnlyDictionary<string, WizardField> fields)
    {
        var reader = new Reader(fields);
        // Rangos citados de TwoStrokeConfiguration.cs:649-656.
        reader.Range(WizardFields.IntakePressure, 50000, 300000, "Pa");
        reader.Range(WizardFields.IntakeTemperature, 260, 550, "K");
        double bore = reader.Get(WizardFields.Bore);
        double stroke = reader.Get(WizardFields.Stroke);
        double displacement = Math.PI / 4 * bore * bore * stroke;
        reader.Range(WizardFields.CrankcaseMinimum, .7 * displacement, 5 * displacement, "m³");
        return reader.Result(WizardStep.Intake);
    }

    private static WizardStepValidation FourTExhaust(IReadOnlyDictionary<string, WizardField> fields)
    {
        var reader = new Reader(fields);
        Reservoir(reader, WizardFields.ExhaustPressure, WizardFields.ExhaustTemperature);
        return reader.Result(WizardStep.Exhaust);
    }

    private static WizardStepValidation TwoTExhaust(IReadOnlyDictionary<string, WizardField> fields)
    {
        var reader = new Reader(fields);
        // Rangos citados de TwoStrokeConfiguration.cs:650-656 (depósito de escape).
        reader.Range(WizardFields.TailPressure, 50000, 300000, "Pa");
        reader.Range(WizardFields.TailTemperature, 260, 550, "K");
        return reader.Result(WizardStep.Exhaust);
    }

    private static WizardStepValidation FourTCombustion(IReadOnlyDictionary<string, WizardField> fields)
    {
        var reader = new Reader(fields);
        // Rangos citados de FourStroke/Configuration.cs:139-153 (AFR mínimo 12 sin oxidación parcial, :148-149).
        reader.Range(WizardFields.SparkAdvance, -10, 60, "°");
        reader.Range(WizardFields.IgnitionDelay, 0, .003, "s");
        reader.Range(WizardFields.BurnDuration, .0003, .006, "s");
        reader.Range(WizardFields.AirFuelRatio, 12, 25, "-");
        reader.Range(WizardFields.LowerHeatingValue, 0, 50e6, "J/kg");
        reader.Range(WizardFields.HeatReleaseEfficiency, 0, 1, "-");
        reader.Range(WizardFields.WiebeExponent, 1, 5, "-");
        return reader.Result(WizardStep.Combustion);
    }

    private static WizardStepValidation TwoTCombustion(IReadOnlyDictionary<string, WizardField> fields)
    {
        var reader = new Reader(fields);
        // Rangos citados de TwoStrokeConfiguration.cs:873-885.
        reader.Range(WizardFields.CombustionAdvance, -10, 50, "°");
        reader.Range(WizardFields.CombustionDelay, 0, .002, "s");
        reader.Range(WizardFields.CombustionDuration, .0003, .004, "s");
        reader.Range(WizardFields.AirFuelRatio, 11, 22, "-");
        reader.Range(WizardFields.CombustionBurnFraction, 0, 1, "-");
        reader.Range(WizardFields.WiebeExponent, 1, 5, "-");
        return reader.Result(WizardStep.Combustion);
    }

    // Reutiliza RpmRange.Validate (FourStroke/Configuration.cs:61-67): 500–10000 RPM, fin ≥ inicio, paso positivo, ≤100 puntos.
    private static WizardStepValidation Operating(WizardEngineKind engine, IReadOnlyDictionary<string, WizardField> fields)
    {
        var reader = new Reader(fields);
        // Errores específicos por campo (dictamen WIZ-03): entero y rango 500–10000 en fin/inicio;
        // paso entero positivo (RpmRange exige Step ≥ 1 y ≤ 10000).
        reader.IntegerRange(WizardFields.RpmStart, 500, 10000);
        reader.IntegerRange(WizardFields.RpmEnd, 500, 10000);
        reader.IntegerRange(WizardFields.RpmStep, 1, 10000);
        // Las reglas relacionales (fin ≥ inicio, ≤100 puntos) son agregadas: se conservan en «speeds».
        if (reader.ErrorCount == 0)
        {
            try { new RpmRange((int)reader.Get(WizardFields.RpmStart), (int)reader.Get(WizardFields.RpmEnd), (int)reader.Get(WizardFields.RpmStep)).Validate(); }
            catch (ArgumentException e) { reader.Add(new WizardValidationError("speeds", e.Message)); }
        }
        // Validación progresiva por flujo (dictamen WIZ-04, hallazgo 3): la regla cruzada del punto de
        // operación (Combustion × lumbreras × régimen) se evalúa solo si el rango 4T ya es válido; el 2T
        // no expone esa regla en Core (TwoStrokeConfiguration no tiene OperatingPointError equivalente).
        if (engine == WizardEngineKind.FourT && reader.ErrorCount == 0)
            FourTOperatingPoints(reader);
        return reader.Result(WizardStep.Operating);
    }

    // Regla cruzada del Core citada de FourStroke/Configuration.cs:202-210 (OperatingPointError): en cada punto de
    // régimen la combustión debe permanecer dentro del intervalo con válvulas cerradas. Se evalúa con la
    // API pública OperatingPointError sobre la configuración que el asistente representa: las secciones
    // expuestas por el flujo se toman de los campos; térmica, fricción, solver y depósitos quedan en los
    // defaults Example (FourStroke/Configuration.cs:101-106) porque OperatingPointError no los lee y el flujo no los
    // expone. El error se agrupa en «speeds» (la UI lo pinta en el banner, WizardWindow.RefreshErrors).
    private static void FourTOperatingPoints(Reader reader)
    {
        var config = FourStrokeConfiguration.Example with
        {
            Geometry = new CylinderGeometry(reader.Get(WizardFields.Bore), reader.Get(WizardFields.Stroke),
                reader.Get(WizardFields.Rod), reader.Get(WizardFields.Compression)),
            IntakeValve = new PoppetValve(reader.Get(WizardFields.IntakeValveDiameter), reader.Get(WizardFields.IntakeValveLift),
                (int)reader.Get(WizardFields.IntakeValveCount), reader.Get(WizardFields.IntakeValveCd),
                reader.Get(WizardFields.IntakeValveOpens), reader.Get(WizardFields.IntakeValveCloses)),
            ExhaustValve = new PoppetValve(reader.Get(WizardFields.ExhaustValveDiameter), reader.Get(WizardFields.ExhaustValveLift),
                (int)reader.Get(WizardFields.ExhaustValveCount), reader.Get(WizardFields.ExhaustValveCd),
                reader.Get(WizardFields.ExhaustValveOpens), reader.Get(WizardFields.ExhaustValveCloses)),
            Combustion = new FourStroke.Combustion(reader.Get(WizardFields.SparkAdvance), reader.Get(WizardFields.IgnitionDelay),
                reader.Get(WizardFields.BurnDuration), reader.Get(WizardFields.AirFuelRatio),
                reader.Get(WizardFields.LowerHeatingValue), reader.Get(WizardFields.HeatReleaseEfficiency),
                reader.Get(WizardFields.WiebeExponent)),
            Speeds = new RpmRange((int)reader.Get(WizardFields.RpmStart), (int)reader.Get(WizardFields.RpmEnd),
                (int)reader.Get(WizardFields.RpmStep)),
        };
        foreach (int rpm in config.Speeds.Values())
            if (config.OperatingPointError(rpm) is { } error)
                reader.Add(new WizardValidationError("speeds", error));
    }

    private static bool IsWhole(double value) => double.IsFinite(value) && value == Math.Floor(value) &&
        value >= int.MinValue && value <= int.MaxValue;

    private sealed class Reader
    {
        private readonly IReadOnlyDictionary<string, WizardField> _fields;
        private readonly List<WizardValidationError> _errors = new();

        public Reader(IReadOnlyDictionary<string, WizardField> fields) => _fields = fields;

        public double Get(string key)
        {
            if (!_fields.TryGetValue(key, out var field) || !double.IsFinite(field.Value))
            {
                Add(new WizardValidationError(key, "Falta el campo o su valor no es finito."));
                return 0;
            }
            return field.Value;
        }

        public void Range(string key, double min, double max, string unit)
        {
            double value = Get(key);
            if (value < min || value > max)
                Add(new WizardValidationError(key, $"Fuera de rango {min:0.####}–{max:0.####} {unit} (valor {value:0.####})."));
        }

        public void IntegerRange(string key, int min, int max)
        {
            double value = Get(key);
            if (!IsWhole(value) || value < min || value > max)
                Add(new WizardValidationError(key, $"Debe ser un entero entre {min} y {max} (valor {value:0.####})."));
        }

        public void Add(WizardValidationError error) => _errors.Add(error);

        /// <summary>Errores acumulados hasta el momento; los validadores usan este contador para decidir
        /// si invocar el validador agregado de Core (dictamen WIZ-03).</summary>
        public int ErrorCount => _errors.Count;

        public WizardStepValidation Result(WizardStep step) =>
            _errors.Count == 0 ? WizardStepValidation.Ok(step) : WizardStepValidation.Failed(step, _errors.ToArray());
    }
}