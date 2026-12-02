using System.Text.Json;

namespace Dino2.Core.Calibration;

public sealed record CalibrationProgress(int Evaluations, double Objective, double BestObjective,
    IReadOnlyDictionary<string, double> BestParameters);

public sealed record PhysicalCheckpoint(string CampaignPath, string ConfigurationSha256,
    int Version, string CampaignContractSha256, string ObservationsSha256, string BindingsSha256,
    string ControlsSha256, string ResumeSemantics, string SolverKind, string ModelId, string Revision, int Seed, int CompletedEvaluations,
    double BestObjective, IReadOnlyDictionary<string, double> BestParameters,
    IReadOnlyDictionary<string, int> InvalidStates, DateTimeOffset UpdatedUtc,
    int MaximumEvaluationsAtCheckpoint = 0, string RuntimeFingerprint = "")
{
    public JsonElement? ContinuationState { get; init; }
    public string? ContinuationSha256 { get; init; }
}
