using System.Reflection;
using System.Text.Json.Serialization;

namespace Dino2.Core;

public sealed record ResultProvenance(string Build, string SourceTree, string PhysicsModel, string NumericalRevision,
    DateTimeOffset CalculatedUtc, int ResultSchema,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? PhysicsRevision = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? PersistenceFormat = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] int StateLayoutVersion = 0)
{
    private static readonly Assembly Source = typeof(ResultProvenance).Assembly;
    private static readonly string Version = Source.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "unknown";
    private static readonly string Tree = Source.GetCustomAttributes<AssemblyMetadataAttribute>()
        .SingleOrDefault(a => a.Key == "Dino2TreeStatus")?.Value ?? "unknown";

    public static ResultProvenance Capture(string model, string revision, string? physicsRevision = null,
        string persistenceFormat = "result-v1", int stateLayoutVersion = 0) =>
        new(Version, Tree, model, revision, DateTimeOffset.UtcNow, 1,
            physicsRevision ?? revision, persistenceFormat, stateLayoutVersion);
    public static string Describe(ResultProvenance? stamp)
    {
        if (stamp is null) return "Procedencia incompleta. Resultado histórico sin identificación de build.";
        string note = stamp.SourceTree != "clean" || !stamp.Build.Contains('+')
            ? " La revisión de fuentes del resultado no se puede reproducir a partir de este sello."
            : stamp.Build != Version ? " Calculado con otra compilación." : "";
        return $"Compilación {stamp.Build} · árbol {stamp.SourceTree} · {stamp.NumericalRevision} · {stamp.CalculatedUtc:u}." + note;
    }
}

/// <summary>One conservative policy for deciding whether persisted science may enter a live calculation.</summary>
public static class ScientificCompatibility
{
    public static ScientificCompatibilityResult Evaluate(ResultProvenance? provenance, string physicsModel,
        string physicsRevision, string numericalRevision, int resultFormat, int requiredResultFormat = 1,
        bool stateCompatible = true, string persistenceFormat = "result-v1", int stateLayoutVersion = 0)
    {
        if (provenance is null)
            return new(false, "missing-provenance", "No hay procedencia científica suficiente; el resultado se conserva como histórico.");
        if (!stateCompatible)
            return new(false, "incompatible-state", "El estado persistido no es compatible con el operador actual.");
        if (resultFormat != requiredResultFormat || provenance.ResultSchema != requiredResultFormat)
            return new(false, "incompatible-format", "El formato del resultado no es compatible con el lector actual.");
        if (provenance.PersistenceFormat != persistenceFormat || provenance.StateLayoutVersion != stateLayoutVersion)
            return new(false, "incompatible-persistence-or-state", "El formato persistido o layout de estado no es compatible.");
        if (!StringComparer.Ordinal.Equals(provenance.PhysicsModel, physicsModel) ||
            !StringComparer.Ordinal.Equals(provenance.PhysicsRevision, physicsRevision) ||
            !StringComparer.Ordinal.Equals(provenance.NumericalRevision, numericalRevision) ||
            string.IsNullOrWhiteSpace(physicsRevision) || string.IsNullOrWhiteSpace(numericalRevision))
            return new(false, "obsolete-operator", "El operador físico o numérico del resultado es antiguo; recalculá antes de usarlo.");
        // Build is retained as provenance and displayed to users. A build change alone does not
        // invalidate results: operator revisions are the explicit compatibility boundary.
        return new(true, "compatible", "Resultado compatible con el operador vigente.");
    }
}

public sealed record ScientificCompatibilityResult(bool IsCompatible, string Code, string Explanation);
