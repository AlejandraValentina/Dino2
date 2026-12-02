using System.Text.Json.Serialization;

namespace Dino2.Core.Calibration;

[JsonNumberHandling(JsonNumberHandling.AllowNamedFloatingPointLiterals)]
public sealed record CalibrationSearchMode(double Objective, double[] Parameters);

/// <summary>State at an objective evaluation boundary, with the next proposal already reserved.</summary>
[JsonNumberHandling(JsonNumberHandling.AllowNamedFloatingPointLiterals)]
public sealed class CalibrationSearchState
{
    public string Method { get; init; } = "coordinate";
    public CalibrationSimplexState? Simplex { get; set; }
    public IReadOnlyList<CalibrationCovarianceBlock>? CovarianceReference { get; set; }
    public List<double[]> Initializations { get; init; } = [];
    public int Start { get; set; }
    public int StartsExecuted { get; set; }
    public int Evaluations { get; set; }
    public int StartEvaluations { get; set; }
    public int Reservation { get; set; }
    public int Cursor { get; set; }
    public bool Improved { get; set; }
    public bool Exhausted { get; set; }
    public double[]? Trial { get; set; }
    public double TrialValue { get; set; } = double.PositiveInfinity;
    public double[] Steps { get; set; } = [];
    public double[]? Pending { get; set; }
    public double BestObjective { get; set; } = double.PositiveInfinity;
    public double[] BestVector { get; set; } = [];
    public List<CalibrationSearchMode> Modes { get; init; } = [];
    public Dictionary<string, int> InvalidStates { get; set; } = new(StringComparer.Ordinal);
    public List<CalibrationFailureRecord> Failures { get; init; } = [];
}
