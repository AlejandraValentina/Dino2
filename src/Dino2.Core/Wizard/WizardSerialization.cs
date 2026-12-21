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

    /// <summary>Deserializa una sesión desde JSON (rechaza datos incompletos o corruptos).</summary>
    public static WizardSession FromJson(string json) =>
        JsonSerializer.Deserialize<WizardSession>(json, Options)
        ?? throw new InvalidDataException("El JSON del asistente está vacío o corrupto.");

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