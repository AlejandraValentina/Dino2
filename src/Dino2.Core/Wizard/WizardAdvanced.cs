using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using Dino2.Core.FourStroke;
using Dino2.Core.TwoStroke;

namespace Dino2.Core.Wizard;

public sealed record WizardAdvancedField(string Key, WizardStep Step, string Label, Type ValueType);

/// <summary>Editable advanced configuration, backed by the same records and validators as the solver.</summary>
public static class WizardAdvanced
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        IgnoreReadOnlyProperties = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        Converters = { new JsonStringEnumConverter() },
        WriteIndented = true
    };

    private static Type EngineType(WizardEngineKind engine) => engine == WizardEngineKind.TwoT
        ? typeof(TwoStrokeConfiguration) : typeof(FourStrokeConfiguration);

    private static PropertyInfo Find(Type type, string key) =>
        type.GetProperties().Single(p => JsonNamingPolicy.CamelCase.ConvertName(p.Name) == key);

    private static Type PathType(WizardEngineKind engine, string key)
    {
        Type type = EngineType(engine);
        foreach (var part in key.Split('.')) type = Find(type, part).PropertyType;
        return type;
    }

    public static IReadOnlyList<WizardAdvancedField> Fields(WizardEngineKind engine)
    {
        var fields = new List<WizardAdvancedField>();
        void Add(WizardStep step, string paths)
        {
            foreach (string key in paths.Split(' '))
                fields.Add(new(key, step, key, PathType(engine, key)));
        }
        if (engine == WizardEngineKind.TwoT)
        {
            Add(WizardStep.Geometry, "chamberWalls");
            Add(WizardStep.Valvetrain, "transfer.widthProfile transfer.widthProfileSource transfer.widthProfileSha256 transfer.dischargeMap transfer.reverseDischargeMap transfer.portsV4DischargeMap transfer.portsV4ReverseDischargeMap transfer.blairCdaMap transfer.blairCdaReverseMap independentTransfers boostPorts");
            Add(WizardStep.Intake, "rotaryIntake pistonIntake intakeDuct reedWorkLengthM reed.dynamicLeaf reed.dischargeMap reed.reverseDischargeMap supercharging turbocharging");
            Add(WizardStep.Exhaust, "exhaust.widthProfile exhaust.widthProfileSource exhaust.widthProfileSha256 exhaust.dischargeMap exhaust.reverseDischargeMap exhaust.portsV4DischargeMap exhaust.portsV4ReverseDischargeMap exhaust.blairCdaMap exhaust.blairCdaReverseMap expansion powervalve advancedExhaust freshExtractionRatio scavenging blair1990Scavenging blairExtraction customBlairProfile");
            Add(WizardStep.Combustion, "combustion.productEquilibrium combustion.partialOxidation combustion.wiebe combustion.durationDeg combustion.correlation turbulentCombustion knock entrainmentCombustion twoZoneEntrainment dryMotoring");
            Add(WizardStep.Operating, "thermal friction frictionModel numerics cylinderHeatTransfer");
        }
        else
        {
            Add(WizardStep.Valvetrain, "intakeValve.liftProfile intakeValve.liftProfileSource intakeValve.liftProfileSha256 intakeValve.dischargeMap intakeValve.reverseDischargeMap exhaustValve.liftProfile exhaustValve.liftProfileSource exhaustValve.liftProfileSha256 exhaustValve.dischargeMap exhaustValve.reverseDischargeMap");
            Add(WizardStep.Intake, "ducts supercharging");
            Add(WizardStep.Combustion, "combustion.durationDeg thermochemistry");
            Add(WizardStep.Operating, "thermal friction solver");
        }
        return fields;
    }

    private static WizardAdvancedField Field(WizardEngineKind engine, string key) =>
        Fields(engine).SingleOrDefault(f => f.Key == key) ?? throw new ArgumentException("Parámetro avanzado no aplicable: " + key);

    public static JsonElement Value(WizardSession session, string key)
    {
        var field = Field(session.Engine, key);
        if (session.AdvancedOverrides.TryGetValue(key, out var value)) return value.Clone();
        object basis = session.Engine == WizardEngineKind.TwoT ? TwoStrokeConfiguration.Example : FourStrokeConfiguration.Example;
        return Extract(basis, field);
    }

    private static JsonElement Extract(object configuration, WizardAdvancedField field)
    {
        object? current = configuration;
        foreach (string part in field.Key.Split('.')) current = current is null ? null : Find(current.GetType(), part).GetValue(current);
        return JsonSerializer.SerializeToElement(current, field.ValueType, Options);
    }

    public static WizardSession ImportStep(WizardSession session, WizardStep step, object configuration)
    {
        if (configuration.GetType() != EngineType(session.Engine)) throw new ArgumentException("Tipo de motor incompatible.");
        var overrides = new Dictionary<string, JsonElement>(session.AdvancedOverrides, StringComparer.Ordinal);
        foreach (var field in Fields(session.Engine).Where(f => f.Step == step))
            overrides[field.Key] = Extract(configuration, field);
        return (session with { AdvancedOverrides = overrides }).RevalidateAll();
    }

    public static string Display(WizardSession session, string key) => JsonSerializer.Serialize(Value(session, key), Options);
    public static string TypeHint(WizardAdvancedField field)
    {
        Type type = Nullable.GetUnderlyingType(field.ValueType) ?? field.ValueType;
        if (type.IsEnum) return string.Join(" | ", Enum.GetNames(type));
        if (type == typeof(bool)) return "true | false";
        if (type == typeof(string)) return "Texto entre comillas JSON o null";
        if (type.IsPrimitive) return "Número en unidades SI";
        if (type.IsGenericType && type.GetGenericArguments().Length == 1) return "Lista JSON de " + type.GetGenericArguments()[0].Name + " (o null)";
        return type.Name + ": " + string.Join(", ", type.GetProperties().Where(p => p.SetMethod is not null).Select(p => JsonNamingPolicy.CamelCase.ConvertName(p.Name)));
    }

    public static WizardSession Set(WizardSession session, string key, string json)
    {
        var field = Field(session.Engine, key);
        using var doc = JsonDocument.Parse(json);
        var value = doc.RootElement.Clone();
        CheckValue(field, value);
        var overrides = new Dictionary<string, JsonElement>(session.AdvancedOverrides, StringComparer.Ordinal) { [key] = value };
        return (session with { AdvancedOverrides = overrides }).RevalidateAll();
    }

    private static void CheckValue(WizardAdvancedField field, JsonElement value)
    {
        if (value.ValueKind == JsonValueKind.Null && field.ValueType.IsValueType && Nullable.GetUnderlyingType(field.ValueType) is null)
            throw new ArgumentException("El parámetro " + field.Key + " no admite null.");
        JsonSerializer.Deserialize(value, field.ValueType, Options);
    }

    public static void ValidateOverrides(WizardSession session)
    {
        if (session.AdvancedOverrides is null) throw new ArgumentException("Parámetros avanzados nulos.");
        foreach (var (key, value) in session.AdvancedOverrides) CheckValue(Field(session.Engine, key), value);
    }

    private static T Apply<T>(T basis, WizardSession session)
    {
        if (session.AdvancedOverrides.Count == 0) return basis;
        ValidateOverrides(session);
        var root = JsonSerializer.SerializeToNode(basis, Options)!.AsObject();
        foreach (var (key, value) in session.AdvancedOverrides)
        {
            var parts = key.Split('.');
            JsonObject target = root;
            foreach (var part in parts[..^1])
                target = target[part]?.AsObject() ?? throw new ArgumentException("Sección no disponible: " + key);
            target[parts[^1]] = JsonNode.Parse(value.GetRawText());
        }
        return root.Deserialize<T>(Options) ?? throw new ArgumentException("Configuración vacía.");
    }

    public static FourStrokeConfiguration BuildFour(WizardSession session)
    {
        var config = FourStrokeConfiguration.Example with
        {
            Geometry = new CylinderGeometry(Val(session, WizardFields.Bore), Val(session, WizardFields.Stroke), Val(session, WizardFields.Rod), Val(session, WizardFields.Compression)),
            Intake = new Reservoir(Val(session, WizardFields.IntakePressure), Val(session, WizardFields.IntakeTemperature)),
            Exhaust = new Reservoir(Val(session, WizardFields.ExhaustPressure), Val(session, WizardFields.ExhaustTemperature)),
            IntakeValve = new PoppetValve(Val(session, WizardFields.IntakeValveDiameter), Val(session, WizardFields.IntakeValveLift), (int)Val(session, WizardFields.IntakeValveCount),
                Val(session, WizardFields.IntakeValveCd), Val(session, WizardFields.IntakeValveOpens), Val(session, WizardFields.IntakeValveCloses)),
            ExhaustValve = new PoppetValve(Val(session, WizardFields.ExhaustValveDiameter), Val(session, WizardFields.ExhaustValveLift), (int)Val(session, WizardFields.ExhaustValveCount),
                Val(session, WizardFields.ExhaustValveCd), Val(session, WizardFields.ExhaustValveOpens), Val(session, WizardFields.ExhaustValveCloses)),
            Combustion = new Dino2.Core.FourStroke.Combustion(Val(session, WizardFields.SparkAdvance), Val(session, WizardFields.IgnitionDelay), Val(session, WizardFields.BurnDuration),
                Val(session, WizardFields.AirFuelRatio), Val(session, WizardFields.LowerHeatingValue), Val(session, WizardFields.HeatReleaseEfficiency), Val(session, WizardFields.WiebeExponent)),
            Speeds = new RpmRange((int)Val(session, WizardFields.RpmStart), (int)Val(session, WizardFields.RpmEnd), (int)Val(session, WizardFields.RpmStep)),
        };
        return Apply(config, session);
    }

    public static TwoStrokeConfiguration BuildTwo(WizardSession session)
    {
        var example = TwoStrokeConfiguration.Example;
        var config = example with
        {
            Geometry = new CylinderGeometry(Val(session, WizardFields.Bore), Val(session, WizardFields.Stroke), Val(session, WizardFields.Rod), Val(session, WizardFields.Compression)),
            CrankcaseMinimumM3 = Val(session, WizardFields.CrankcaseMinimum),
            Intake = new Reservoir(Val(session, WizardFields.IntakePressure), Val(session, WizardFields.IntakeTemperature)),
            Tail = new Reservoir(Val(session, WizardFields.TailPressure), Val(session, WizardFields.TailTemperature)),
            Reed = new Reed(Val(session, WizardFields.ReedThroat), Val(session, WizardFields.ReedPerimeter), Val(session, WizardFields.ReedLimit),
                Val(session, WizardFields.ReedStiffness), Val(session, WizardFields.ReedOpeningPressure), Val(session, WizardFields.ReedCd)),
            Transfer = new PistonPort(Val(session, WizardFields.TransferRoof), Val(session, WizardFields.TransferHeight), Val(session, WizardFields.TransferWidth),
                Val(session, WizardFields.TransferThroat), Val(session, WizardFields.TransferCd)),
            Exhaust = new PistonPort(Val(session, WizardFields.ExhaustPortRoof), Val(session, WizardFields.ExhaustPortHeight), Val(session, WizardFields.ExhaustPortWidth),
                Val(session, WizardFields.ExhaustPortThroat), Val(session, WizardFields.ExhaustPortCd)),
            Combustion = example.Combustion with
            {
                AdvanceDeg = Val(session, WizardFields.CombustionAdvance),
                DelayS = Val(session, WizardFields.CombustionDelay),
                DurationS = Val(session, WizardFields.CombustionDuration),
                AirFuelRatio = Val(session, WizardFields.AirFuelRatio),
                BurnFraction = Val(session, WizardFields.CombustionBurnFraction),
                WiebeExponent = Val(session, WizardFields.WiebeExponent),
            },
            Speeds = new RpmRange((int)Val(session, WizardFields.RpmStart), (int)Val(session, WizardFields.RpmEnd), (int)Val(session, WizardFields.RpmStep)),
        };
        return Apply(config, session);
    }

    private static double Val(WizardSession session, string key) =>
        session.FieldsFor(WizardFields.StepFor(key) ?? throw new ArgumentException(key))[key].Value;

    public static void Validate(WizardSession session)
    {
        if (session.Engine == WizardEngineKind.TwoT) BuildTwo(session).Validate();
        else BuildFour(session).Validate();
    }

    // If the final typed configuration fails, associate the first failing cumulative group
    // with its owning step. A valid combined configuration may legitimately couple two steps.
    public static WizardValidationError? Error(WizardSession session, out WizardStep step)
    {
        step = WizardStep.Operating;
        if (session.AdvancedOverrides.Count == 0) return null;
        try { Validate(session); return null; }
        catch (Exception ex) when (ex is ArgumentException or JsonException or InvalidOperationException or NullReferenceException)
        {
            string message = ex.Message;
            var all = Fields(session.Engine).Where(f => session.AdvancedOverrides.ContainsKey(f.Key)).ToArray();
            foreach (var group in all.GroupBy(f => f.Step).OrderBy(g => g.Key))
            {
                var subset = all.Where(f => f.Step <= group.Key).ToDictionary(f => f.Key, f => session.AdvancedOverrides[f.Key]);
                try { Validate(session with { AdvancedOverrides = subset }); }
                catch (Exception e) when (e is ArgumentException or JsonException or InvalidOperationException or NullReferenceException)
                { step = group.Key; return new(group.First().Key, message); }
            }
            return new("advanced", message);
        }
    }
}
