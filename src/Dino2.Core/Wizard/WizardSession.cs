using System.Text.Json;

namespace Dino2.Core.Wizard;

/// <summary>
/// Estado inmutable de una sesión del asistente (WIZ-01 §7): pasos, campos por paso, procedencia por campo
/// y validaciones por paso. Las mutaciones devuelven una sesión nueva; nada se modifica en lugar.
/// </summary>
public sealed record WizardSession
{
    public required WizardEngineKind Engine { get; init; }
    public required WizardStatus Status { get; init; }
    public required WizardStep CurrentStep { get; init; }
    public string? TemplateId { get; init; }
    public required IReadOnlyDictionary<WizardStep, IReadOnlyDictionary<string, WizardField>> Fields { get; init; }
    public required IReadOnlyDictionary<string, ProvenanceEntry> Provenance { get; init; }
    public required IReadOnlyDictionary<WizardStep, WizardStepValidation> Validations { get; init; }
    public required DateTimeOffset DraftStamp { get; init; }
    public IReadOnlyDictionary<string, JsonElement> AdvancedOverrides { get; init; } = new Dictionary<string, JsonElement>(StringComparer.Ordinal);

    /// <summary>Inicia un borrador Draft en el paso Template con los defaults del tipo de motor (procedencia Estimated).</summary>
    public static WizardSession Start(WizardEngineKind engine, string? templateId = null, DateTimeOffset? now = null)
    {
        var defaults = WizardDefaults.For(engine);
        var fields = new Dictionary<WizardStep, IReadOnlyDictionary<string, WizardField>>();
        var provenance = new Dictionary<string, ProvenanceEntry>(StringComparer.Ordinal);
        foreach (var (step, values) in defaults)
        {
            fields[step] = values;
            foreach (var field in values.Values)
                provenance[field.Key] = new ProvenanceEntry(field.Key, field.Value, field.Unit,
                    ProvenanceOrigin.Estimated, WizardFields.CoreDefaultReference, null);
        }
        // Validación contra el mapa completo: los rangos de lumbreras/admisión dependen del bore y la
        // carrera de Geometry (WIZ-01 §2.2); validar por paso aislado marcaría inválidos los defaults.
        var all = Flatten(fields);
        var validations = new Dictionary<WizardStep, WizardStepValidation>();
        foreach (WizardStep step in Enum.GetValues<WizardStep>())
            validations[step] = step is WizardStep.Template or WizardStep.Review
                ? WizardStepValidation.Ok(step)
                : WizardStepValidator.Validate(engine, step, all);
        return new WizardSession
        {
            Engine = engine,
            Status = WizardStatus.Draft,
            CurrentStep = WizardStep.Template,
            TemplateId = templateId,
            Fields = fields,
            Provenance = provenance,
            Validations = validations,
            DraftStamp = now ?? DateTimeOffset.UtcNow,
        };
    }

    /// <summary>Campos de un paso; diccionario vacío si el paso no tiene campos (Template/Review).</summary>
    public IReadOnlyDictionary<string, WizardField> FieldsFor(WizardStep step) =>
        Fields.TryGetValue(step, out var values) ? values : new Dictionary<string, WizardField>();

    /// <summary>Validación registrada de un paso.</summary>
    public WizardStepValidation ValidationFor(WizardStep step) => Validations[step];

    /// <summary>
    /// Establece un campo y revalida su paso dueño. Las ediciones manuales se etiquetan con la referencia
    /// «edición manual»; un valor Measured exige referencia no vacía (WIZ-01 §4.3).
    /// </summary>
    public WizardSession SetField(string key, double value, ProvenanceOrigin origin = ProvenanceOrigin.Estimated,
        string? reference = null, string? uncertainty = null)
    {
        var step = WizardFields.StepFor(key) ?? throw new ArgumentException($"Clave desconocida del asistente: {key}", nameof(key));
        if (!WizardFields.IsApplicable(Engine, key))
            throw new ArgumentException($"La clave {key} no aplica al motor {Engine} (WIZ-02).", nameof(key));
        if (!double.IsFinite(value))
            throw new ArgumentException($"El valor de {key} debe ser finito (WIZ-02).", nameof(value));
        if (origin == ProvenanceOrigin.Measured && string.IsNullOrWhiteSpace(reference))
            throw new ArgumentException("Un valor medido exige una referencia no vacía (WIZ-01 §4.3).", nameof(reference));
        var unit = Provenance.TryGetValue(key, out var existing) ? existing.Unit : "-";
        var effectiveReference = origin == ProvenanceOrigin.Estimated && reference is null
            ? WizardFields.ManualEditReference : reference;
        var fields = CopyFields(Fields);
        var stepFields = new Dictionary<string, WizardField>(fields[step], StringComparer.Ordinal) { [key] = new WizardField(key, value, unit) };
        fields[step] = stepFields;
        var provenance = new Dictionary<string, ProvenanceEntry>(Provenance, StringComparer.Ordinal)
        {
            [key] = new ProvenanceEntry(key, value, unit, origin, effectiveReference, uncertainty),
        };
        var validations = CopyValidations(Validations);
        validations[step] = WizardStepValidator.Validate(Engine, step, Flatten(fields));
        return this with { Fields = fields, Provenance = provenance, Validations = validations };
    }

    /// <summary>
    /// Avanza al paso siguiente (puerta blanda, WIZ-01 §7.2): los errores del paso actual no bloquean el avance,
    /// solo quedan registrados. Al llegar a Review el estado pasa a Review.
    /// </summary>
    public WizardSession Advance()
    {
        if (CurrentStep == WizardStep.Review) return this;
        var next = CurrentStep + 1;
        return this with { CurrentStep = next, Status = next == WizardStep.Review ? WizardStatus.Review : WizardStatus.Editing };
    }

    /// <summary>Retrocede un paso conservando valores y errores registrados.</summary>
    public WizardSession Back() =>
        CurrentStep == WizardStep.Template ? this :
        this with { CurrentStep = CurrentStep - 1, Status = WizardStatus.Editing };

    /// <summary>Salta a un paso arbitrario (la UI puede mostrar cualquier paso; las puertas se evalúan en Review).</summary>
    public WizardSession JumpTo(WizardStep step) =>
        this with { CurrentStep = step, Status = step == WizardStep.Review ? WizardStatus.Review : WizardStatus.Editing };

    /// <summary>
    /// Revalida los pasos 0..6 y salta a Review (WIZ-01 §7.2). No corrige valores: solo refresca el registro.
    /// </summary>
    public WizardSession GoToReview()
    {
        return this with { CurrentStep = WizardStep.Review, Status = WizardStatus.Review, Validations = FreshValidations() };
    }

    /// <summary>
    /// Puerta dura de creación (WIZ-01 §7.2): estado Review y pasos 0..Operating válidos. Se revalida fresco contra el
    /// mapa completo: las validaciones almacenadas pueden estar desactualizadas (p. ej. un bore editado en Review
    /// invalida lumbreras sin revalidar su paso), así que la puerta nunca confía en el registro viejo (WIZ-02).
    /// Se consume el mapa fresco completo (incluye Operating) en lugar de re-enumerar el rango: una enumeración
    /// propia omitió Operating (=6) y permitió confirmar con régimen inválido (dictamen WIZ-02 revisión 2).
    /// </summary>
    public bool CanCreate
    {
        get
        {
            if (Status != WizardStatus.Review) return false;
            var fresh = FreshValidations();
            return fresh.Values.All(validation => validation.IsValid);
        }
    }

    /// <summary>Crea la sesión (estado Created). Falla si la puerta dura no se cumple.</summary>
    public WizardSession Confirm()
    {
        if (!CanCreate)
            throw new InvalidOperationException("No se puede crear: faltan pasos válidos o el estado no es Review.");
        return this with { Status = WizardStatus.Created };
    }

    /// <summary>
    /// Aplica un template (valores por clave). Los campos marcados con la referencia «edición manual» se conservan
    /// (sin sobrescritura silenciosa); el resto adopta los valores del template con procedencia Estimated y
    /// referencia del template. Los valores de template nunca se promueven a Measured (WIZ-01 §4.3).
    /// </summary>
    public WizardSession ApplyTemplate(string templateId, IReadOnlyDictionary<string, WizardField> values)
    {
        var fields = CopyFields(Fields);
        var provenance = new Dictionary<string, ProvenanceEntry>(Provenance, StringComparer.Ordinal);
        var touched = new HashSet<WizardStep>();
        foreach (var (key, field) in values)
        {
            // Claves desconocidas o ajenas al tipo de motor se ignoran (WIZ-02): un template 4T no aplica a un 2T.
            if (WizardFields.StepFor(key) is not WizardStep owner) continue;
            if (!WizardFields.IsApplicable(Engine, key)) continue;
            if (Provenance.TryGetValue(key, out var existing) && existing.Reference == WizardFields.ManualEditReference)
                continue; // edición manual preservada
            var unit = Provenance.TryGetValue(key, out var known) ? known.Unit : field.Unit;
            var stepFields = new Dictionary<string, WizardField>(fields[owner], StringComparer.Ordinal)
            { [key] = new WizardField(key, field.Value, unit) };
            fields[owner] = stepFields;
            provenance[key] = new ProvenanceEntry(key, field.Value, unit, ProvenanceOrigin.Estimated, templateId, null);
            touched.Add(owner);
        }
        var validations = CopyValidations(Validations);
        var all = Flatten(fields);
        foreach (var step in touched)
            validations[step] = WizardStepValidator.Validate(Engine, step, all);
        return this with { TemplateId = templateId, Fields = fields, Provenance = provenance, Validations = validations };
    }

    /// <summary>Revalida un paso contra el mapa completo de campos (por ejemplo tras corregir valores).</summary>
    public WizardSession RevalidateStep(WizardStep step)
    {
        if (step is WizardStep.Template or WizardStep.Review) return this;
        var validations = CopyValidations(Validations);
        validations[step] = WizardStepValidator.Validate(Engine, step, Flatten(Fields));
        return this with { Validations = validations };
    }

    /// <summary>
    /// Revalida fresco los pasos 0..7 contra el mapa completo y refresca el registro de validaciones
    /// (WIZ-02). No corrige valores ni mueve el paso actual: sólo actualiza <see cref="Validations"/>.
    /// </summary>
    public WizardSession RevalidateAll() => this with { Validations = FreshValidations() };

    /// <summary>Validación fresca de los pasos 0..Operating contra el mapa completo; Template/Review son ok.</summary>
    private Dictionary<WizardStep, WizardStepValidation> FreshValidations()
    {
        var all = Flatten(Fields);
        var validations = new Dictionary<WizardStep, WizardStepValidation>();
        foreach (WizardStep step in Enum.GetValues<WizardStep>())
            validations[step] = step is WizardStep.Template or WizardStep.Review
                ? WizardStepValidation.Ok(step)
                : WizardStepValidator.Validate(Engine, step, all);
        if (validations.Values.All(v => v.IsValid) && WizardAdvanced.Error(this, out var failedStep) is { } error)
            validations[failedStep] = WizardStepValidation.Failed(failedStep, error);
        return validations;
    }

    /// <summary>Mapa plano clave→campo de todos los pasos (los validadores leen campos de otros pasos).</summary>
    private static Dictionary<string, WizardField> Flatten(IReadOnlyDictionary<WizardStep, IReadOnlyDictionary<string, WizardField>> fields)
    {
        var all = new Dictionary<string, WizardField>(StringComparer.Ordinal);
        foreach (var values in fields.Values)
            foreach (var field in values.Values)
                all[field.Key] = field;
        return all;
    }

    private static Dictionary<WizardStep, IReadOnlyDictionary<string, WizardField>> CopyFields(
        IReadOnlyDictionary<WizardStep, IReadOnlyDictionary<string, WizardField>> fields) => new(fields);

    private static Dictionary<WizardStep, WizardStepValidation> CopyValidations(
        IReadOnlyDictionary<WizardStep, WizardStepValidation> validations) => new(validations);
}