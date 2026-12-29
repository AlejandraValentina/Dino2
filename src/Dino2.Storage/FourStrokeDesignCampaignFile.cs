using System.Text.Json;
using Dino2.Core.FourStroke;
using Dino2.Core.FourStrokeDesign;
using Dino2.Core.Optimization;
using Dino2.Core.Studies;

namespace Dino2.Storage;

public sealed record FourStrokeDesignParameterRange(string Id, double Minimum, double Maximum, double Step);

public sealed record LoadedFourStrokeDesignCampaign(DesignCampaign Campaign, DesignSearchState State,
    CamLobeDesign IntakeTemplate, CamLobeDesign ExhaustTemplate);

/// <summary>Versioned, atomic checkpoint containing the solver input and complete design campaign definition.</summary>
public static class FourStrokeDesignCampaignFile
{
    private const int SchemaVersion = 1;
    private const string Model = "dino2-four-stroke-design-v1";
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        UnmappedMemberHandling = System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow,
        RespectRequiredConstructorParameters = true
    };

    private sealed record Document(int SchemaVersion, string Model, string CampaignHash, string Name,
        FourStrokeConfiguration Base, CamLobeDesign IntakeTemplate, CamLobeDesign ExhaustTemplate,
        FourStrokeDesignParameterRange[] Parameters, StudyObjective[] Objectives, DesignConstraint[] Constraints,
        long Seed, int SampleSize, int MaximumEvaluations, bool AdaptiveProbe, DesignSearchState State);

    public static void Save(string path, DesignCampaign campaign, DesignSearchState state,
        CamLobeDesign intakeTemplate, CamLobeDesign exhaustTemplate)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentNullException.ThrowIfNull(campaign);
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(intakeTemplate);
        ArgumentNullException.ThrowIfNull(exhaustTemplate);
        if (state.CampaignHash != campaign.CampaignHash)
            throw new ArgumentException("El checkpoint no pertenece a la campaña guardada.", nameof(state));
        var document = new Document(SchemaVersion, Model, campaign.CampaignHash, campaign.Name, campaign.Base,
            intakeTemplate, exhaustTemplate,
            campaign.Parameters.Select(p => new FourStrokeDesignParameterRange(p.Id, p.Minimum, p.Maximum, p.Step)).ToArray(),
            campaign.Objectives.ToArray(), campaign.Constraints.ToArray(), campaign.Seed, campaign.SampleSize,
            campaign.MaximumEvaluations, campaign.AdaptiveProbe, state);
        AtomicWrite(path, stream => JsonSerializer.Serialize(stream, document, Json));
    }

    public static LoadedFourStrokeDesignCampaign Load(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        using var stream = File.OpenRead(path);
        var document = JsonSerializer.Deserialize<Document>(stream, Json)
            ?? throw new InvalidDataException("Checkpoint 4T vacío.");
        if (document.SchemaVersion != SchemaVersion || document.Model != Model)
            throw new InvalidDataException("Versión de checkpoint o modelo 4T incompatible.");
        if (document.Base is null || document.IntakeTemplate is null || document.ExhaustTemplate is null ||
            document.Parameters is null || document.Objectives is null || document.Constraints is null || document.State is null)
            throw new InvalidDataException("Checkpoint 4T incompleto.");
        document.Base.Validate(false);
        if (document.Parameters.Length is < 1 or > DesignParameterSpec.MaximumFreeParameters)
            throw new InvalidDataException("Recuento de parámetros libres inválido en checkpoint.");
        var parameters = document.Parameters.Select(range => FourStrokeDesignParameters.Create(range.Id,
            document.Base, document.IntakeTemplate, document.ExhaustTemplate, range.Minimum, range.Maximum, range.Step)).ToArray();
        DesignCampaign campaign;
        try
        {
            campaign = FourStrokeCamCampaign.Create(document.Name, document.Base, parameters, document.Objectives,
                document.Constraints, document.Seed, document.SampleSize, document.MaximumEvaluations, document.AdaptiveProbe);
        }
        catch (ArgumentException exception) { throw new InvalidDataException("Definición de campaña inválida en checkpoint.", exception); }
        if (campaign.CampaignHash != document.CampaignHash || document.State.CampaignHash != document.CampaignHash)
            throw new InvalidDataException("La definición guardada no coincide con la huella del checkpoint.");
        if (document.State.AlgorithmVersion != DesignEngine.Version)
            throw new InvalidDataException("Versión del motor de optimización incompatible.");
        return new LoadedFourStrokeDesignCampaign(campaign, document.State, document.IntakeTemplate, document.ExhaustTemplate);
    }

    private static void AtomicWrite(string path, Action<Stream> write)
    {
        var destination = Path.GetFullPath(path);
        var directory = Path.GetDirectoryName(destination) ?? throw new ArgumentException("Ruta destino sin directorio.", nameof(path));
        Directory.CreateDirectory(directory);
        var temporary = destination + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                write(stream);
                stream.Flush(flushToDisk: true);
            }
            File.Move(temporary, destination, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporary)) File.Delete(temporary);
        }
    }
}
