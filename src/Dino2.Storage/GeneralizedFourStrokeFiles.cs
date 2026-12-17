using System.Text.Json;
using System.Text.Json.Serialization;
using Dino2.Core.Multicylinder;

namespace Dino2.Storage;

/// <summary>A persisted generalized mechanical and gas-network configuration.</summary>
public sealed record GeneralizedFourStrokeProject(GeneralizedFourStrokeConfiguration Current)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public GeneralizedMultiResult? LastResult { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public GeneralizedPlotSelection? PlotSelection { get; init; }
}

public sealed record GeneralizedPlotSelection(string Signal, string Target, int? Rpm);

/// <summary>Atomic, integrity-checked persistence for generalized 4T configurations.</summary>
public static class GeneralizedFourStrokeFiles
{
    private sealed record Document(int SchemaVersion, string Model,
        GeneralizedFourStrokeProject Project, string Integrity);

    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        RespectRequiredConstructorParameters = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        IgnoreReadOnlyProperties = true,
        Converters = { new JsonStringEnumConverter(allowIntegerValues: false) }
    };

    public static void Save(string path, GeneralizedFourStrokeProject project)
    {
        Validate(project);
        string destination = Path.GetFullPath(path);
        string temporary = destination + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write))
            {
                var document = new Document(project.Current.HasSupercharging ? 4
                    : project.Current.PhysicalNetwork is null ? 2 : 3,
                    GeneralizedFourStrokeConfiguration.ModelId, project,
                    ProjectIntegrity.Digest(project, Options));
                JsonSerializer.Serialize(stream, document, Options);
                stream.Flush(true);
            }
            File.Move(temporary, destination, true);
        }
        finally
        {
            if (File.Exists(temporary)) File.Delete(temporary);
        }
    }

    public static GeneralizedFourStrokeProject Load(string path)
    {
        using var stream = File.OpenRead(path);
        var document = JsonSerializer.Deserialize<Document>(stream, Options);
        if (document is not { SchemaVersion: 1 or 2 or 3 or 4, Model: GeneralizedFourStrokeConfiguration.ModelId,
                Project: { Current: not null } project })
            throw new InvalidDataException("Archivo de configuración 4T generalizado o versión incompatible.");
        bool topologyMatches = document.SchemaVersion switch
        {
            1 => project.Current.PhysicalNetwork is null && !project.Current.HasSupercharging,
            2 => project.Current.PhysicalNetwork is null && !project.Current.HasSupercharging,
            3 => project.Current.PhysicalNetwork is not null && !project.Current.HasSupercharging,
            4 => project.Current.HasSupercharging,
            _ => false
        };
        if (!topologyMatches)
            throw new InvalidDataException("La versión del proyecto no coincide con su topología gaseosa ni con su sobrealimentación.");
        ProjectIntegrity.Check(project, document.Integrity, true, Options, stream, "project");
        Validate(project);
        return project;
    }

    private static void Validate(GeneralizedFourStrokeProject project)
    {
        if (project?.Current is null) throw new InvalidDataException("Falta la configuración 4T generalizada.");
        project.Current.Validate();
        if (project.LastResult is { } result)
        {
            result.Configuration.Validate();
            if (ProjectIntegrity.Digest(result.Configuration, Options) != ProjectIntegrity.Digest(project.Current, Options))
                throw new InvalidDataException("Los resultados guardados pertenecen a una configuración distinta del proyecto actual.");
        }
    }
}
