using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Dino2.Core.Wizard;

/// <summary>
/// Serialización del estado del asistente para guardar/reanudar (WIZ-01 §6). JSON determinista
/// (enums como nombres, camelCase) y escritura atómica con archivo temporal + <see cref="File.Move"/>.
/// La integración con el almacén atómico del Desktop (RecoveryStore) es WIZ-03; aquí el Core provee
/// el formato y un escritor atómico mínimo.
/// </summary>
public static class WizardSerialization
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
        WriteIndented = true,
    };

    /// <summary>Serializa la sesión a JSON determinista.</summary>
    public static string ToJson(WizardSession session) => JsonSerializer.Serialize(session, Options);

    /// <summary>
    /// Deserializa una sesión desde JSON (rechaza datos incompletos o corruptos con
    /// <see cref="InvalidDataException"/>, nunca <see cref="KeyNotFoundException"/>). Tras restaurar la
    /// estructura, revalida fresco los pasos para que el registro de validaciones coincida con los valores
    /// (WIZ-02): un guardado con errores se reanuda con sus pasos inválidos y la puerta dura los detecta.
    /// </summary>
    public static WizardSession FromJson(string json)
    {
        WizardSession session;
        try
        {
            session = JsonSerializer.Deserialize<WizardSession>(json, Options)
                ?? throw new InvalidDataException("El JSON del asistente está vacío o corrupto.");
        }
        catch (JsonException e)
        {
            throw new InvalidDataException("El JSON del asistente está corrupto o incompleto.", e);
        }
        ValidateRestored(session);
        try { WizardAdvanced.ValidateOverrides(session); }
        catch (Exception e) when (e is ArgumentException or JsonException or InvalidOperationException)
        { throw new InvalidDataException("Parámetros avanzados del asistente inválidos.", e); }
        return session.RevalidateAll();
    }

    /// <summary>
    /// Verifica la integridad estructural de una sesión restaurada (WIZ-02): enums definidos, secciones no
    /// nulas, campos exactos por motor y paso, valores finitos, procedencia en bijección con los campos y
    /// todo valor medido con referencia no vacía. Lanza <see cref="InvalidDataException"/> ante cualquier
    /// inconsistencia para que una corrupción sea un error accionable y no un fallo diferido.
    /// </summary>
    private static void ValidateRestored(WizardSession session)
    {
        if (!Enum.IsDefined(session.Engine) || !Enum.IsDefined(session.Status) || !Enum.IsDefined(session.CurrentStep))
            throw new InvalidDataException("El asistente restaurado tiene un enum fuera de definición.");
        if (session.Fields is null || session.Provenance is null || session.Validations is null)
            throw new InvalidDataException("El asistente restaurado tiene secciones nulas (Fields/Provenance/Validations).");

        var defaults = WizardDefaults.For(session.Engine);
        if (session.Fields.Count != defaults.Count)
            throw new InvalidDataException($"El asistente restaurado tiene {session.Fields.Count} pasos; el motor {session.Engine} espera {defaults.Count}.");
        foreach (var (step, expected) in defaults)
        {
            if (!session.Fields.TryGetValue(step, out var actual))
                throw new InvalidDataException($"Falta el paso {step} del motor {session.Engine}.");
            if (actual.Count != expected.Count)
                throw new InvalidDataException($"El paso {step} tiene {actual.Count} campos; el motor {session.Engine} espera {expected.Count}.");
            foreach (var key in expected.Keys)
            {
                if (!actual.TryGetValue(key, out var field))
                    throw new InvalidDataException($"Falta la clave {key} en el paso {step}.");
                if (field.Key != key)
                    throw new InvalidDataException($"La clave del campo {field.Key} no coincide con {key}.");
                if (!double.IsFinite(field.Value))
                    throw new InvalidDataException($"El valor de {key} no es finito.");
                if (WizardFields.StepFor(key) is not WizardStep owner || owner != step)
                    throw new InvalidDataException($"La clave {key} no pertenece al paso {step}.");
                if (!WizardFields.IsApplicable(session.Engine, key))
                    throw new InvalidDataException($"La clave {key} no aplica al motor {session.Engine}.");
            }
        }

        if (session.Provenance.Count != CountFields(session.Fields))
            throw new InvalidDataException("La procedencia restaurada no tiene la misma cantidad de claves que los campos.");
        foreach (var values in session.Fields.Values)
            foreach (var (key, field) in values)
            {
                if (!session.Provenance.TryGetValue(key, out var entry))
                    throw new InvalidDataException($"Falta procedencia para {key}.");
                if (entry.Key != key)
                    throw new InvalidDataException($"La clave de procedencia {entry.Key} no coincide con {key}.");
                if (entry.ValueCanonical != field.Value)
                    throw new InvalidDataException($"El valor canónico de procedencia de {key} no coincide con el campo.");
                if (entry.Unit != field.Unit)
                    throw new InvalidDataException($"La unidad de procedencia de {key} no coincide con el campo.");
                if (!Enum.IsDefined(entry.Origin))
                    throw new InvalidDataException($"El origen de procedencia de {key} está fuera de definición.");
                if (entry.Origin == ProvenanceOrigin.Measured && string.IsNullOrWhiteSpace(entry.Reference))
                    throw new InvalidDataException($"Un valor medido ({key}) exige una referencia no vacía (WIZ-01 §4.3).");
            }
    }

    private static int CountFields(IReadOnlyDictionary<WizardStep, IReadOnlyDictionary<string, WizardField>> fields)
    {
        int count = 0;
        foreach (var values in fields.Values) count += values.Count;
        return count;
    }

    /// <summary>
    /// Escribe la sesión de forma atómica: archivo temporal en el mismo directorio y
    /// <see cref="File.Move(string, string, bool)">File.Move</see> con sobrescritura.
    /// </summary>
    public static void WriteAtomic(WizardSession session, string path)
    {
        var directory = Path.GetDirectoryName(Path.GetFullPath(path));
        if (directory is not null) Directory.CreateDirectory(directory);
        var temp = path + ".tmp-" + Guid.NewGuid().ToString("N");
        try
        {
            File.WriteAllText(temp, ToJson(session));
            File.Move(temp, path, overwrite: true);
        }
        catch
        {
            try { File.Delete(temp); } catch (IOException) { /* mejor esfuerzo */ }
            throw;
        }
    }

    /// <summary>Carga una sesión desde un archivo JSON.</summary>
    public static WizardSession Load(string path) => FromJson(File.ReadAllText(path));
}