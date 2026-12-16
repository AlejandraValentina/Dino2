using System.Text.Json;
using System.Text.Json.Serialization;
using Dino2.Core.Multicylinder;

namespace Dino2.Storage;

/// <summary>A persisted generalized mechanical and gas-network configuration.</summary>
public sealed record GeneralizedFourStrokeProject(GeneralizedFourStrokeConfiguration Current);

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
                var document = new Document(1, GeneralizedFourStrokeConfiguration.ModelId, project,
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
        if (document is not { SchemaVersion: 1, Model: GeneralizedFourStrokeConfiguration.ModelId,
                Project: { Current: not null } project })
            throw new InvalidDataException("Archivo de configuración 4T generalizado o versión incompatible.");
        ProjectIntegrity.Check(project, document.Integrity, true, Options, stream, "project");
        Validate(project);
        return project;
    }

    private static void Validate(GeneralizedFourStrokeProject project)
    {
        if (project?.Current is null) throw new InvalidDataException("Falta la configuración 4T generalizada.");
        project.Current.Validate();
    }
}
