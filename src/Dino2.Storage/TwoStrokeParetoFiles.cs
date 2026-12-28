using System.Text.Json;
using Dino2.Core.TwoStroke;

namespace Dino2.Storage;

public static partial class TwoStrokeFiles
{
    private sealed record ParetoCheckpointDocument(string Format, TwoStrokeDesignCheckpoint Checkpoint);

    public static void SaveParetoCheckpoint(string path, TwoStrokeDesignCheckpoint checkpoint)
    {
        ArgumentNullException.ThrowIfNull(checkpoint);
        if (checkpoint.Fingerprint.Length != 64 || checkpoint.Fingerprint.Any(character => !Uri.IsHexDigit(character)) || checkpoint.Study is null)
            throw new InvalidDataException("Checkpoint Pareto 2T inválido.");
        WriteJson(path, new ParetoCheckpointDocument("dino2-two-stroke-pareto-checkpoint-v1", checkpoint));
    }

    public static TwoStrokeDesignCheckpoint LoadParetoCheckpoint(string path, string expectedFingerprint)
    {
        using var stream = File.OpenRead(path);
        var document = JsonSerializer.Deserialize<ParetoCheckpointDocument>(stream, Json);
        if (document?.Format != "dino2-two-stroke-pareto-checkpoint-v1" || document.Checkpoint is null ||
            !string.Equals(document.Checkpoint.Fingerprint, expectedFingerprint, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("El checkpoint Pareto no coincide con el plan y sus restricciones.");
        _ = TwoStrokeStudy.Create(document.Checkpoint.Study.Definition);
        ValidateStudy(document.Checkpoint.Study);
        return document.Checkpoint;
    }
}
