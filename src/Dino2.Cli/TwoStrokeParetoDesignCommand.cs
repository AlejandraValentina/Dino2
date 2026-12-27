using System.Text.Json;
using System.Text.Json.Serialization;
using Dino2.Core.Studies;
using Dino2.Core.TwoStroke;
using Dino2.Storage;

public sealed record TwoStrokeParetoAxisRequest(string Parameter, double Minimum, double Maximum, double Step);
public sealed record TwoStrokeParetoObjectiveRequest(string Kind, int? RpmStart = null, int? RpmEnd = null, double UsefulPowerFraction = .8);
public sealed record TwoStrokeParetoRequest(string Project, int Workers,
    IReadOnlyList<TwoStrokeParetoAxisRequest> Axes, IReadOnlyList<TwoStrokeParetoObjectiveRequest> Objectives,
    IReadOnlyList<TwoStrokeDesignConstraint>? Constraints = null, string? Checkpoint = null);
public sealed record TwoStrokeParetoCandidateResult(int Id, double[] ParameterValues, double?[] Scores,
    bool Eligible, string? Exclusion);
public sealed record TwoStrokeParetoResult(string Project, string Algorithm, int[] ParetoFront,
    TwoStrokeParetoCandidateResult[] Candidates, bool Cancelled, double Milliseconds);

public static class TwoStrokeParetoDesignCommand
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public static int Execute(string requestPath, string resultPath)
    {
        using var cancellation = new CancellationTokenSource();
        ConsoleCancelEventHandler handler = (_, e) => { e.Cancel = true; cancellation.Cancel(); };
        Console.CancelKeyPress += handler;
        try
        {
            string requestFull = Path.GetFullPath(requestPath);
            string resultFull = Path.GetFullPath(resultPath);
            if (!File.Exists(requestFull)) throw new FileNotFoundException("Solicitud Pareto 2T no encontrada.", requestFull);
            var request = JsonSerializer.Deserialize<TwoStrokeParetoRequest>(File.ReadAllText(requestFull), JsonOptions)
                ?? throw new InvalidDataException("Solicitud Pareto 2T vacía.");
            string projectFull = Path.GetFullPath(Path.IsPathRooted(request.Project)
                ? request.Project : Path.Combine(Path.GetDirectoryName(requestFull)!, request.Project));
            string? checkpointFull = request.Checkpoint is null ? null : Path.GetFullPath(Path.IsPathRooted(request.Checkpoint)
                ? request.Checkpoint : Path.Combine(Path.GetDirectoryName(requestFull)!, request.Checkpoint));
            OutputPathGuard.EnsureDistinct([requestFull, projectFull], checkpointFull is null ? [resultFull] : [resultFull, checkpointFull]);
            if (request.Workers is < 1 or > 16) throw new ArgumentOutOfRangeException(nameof(request.Workers), "Workers debe estar entre 1 y 16.");
            var project = TwoStrokeFiles.Load(projectFull);
            var axes = request.Axes?.Select(axis => new TwoStrokeAxis(
                Enum.Parse<TwoStrokeParameter>(axis.Parameter, ignoreCase: true), axis.Minimum, axis.Maximum, axis.Step)).ToArray()
                ?? throw new ArgumentException("La solicitud requiere ejes.");
            var objectives = request.Objectives?.Select(objective => new TwoStrokeDesignObjective(
                Enum.Parse<TwoStrokeDesignObjectiveKind>(objective.Kind, ignoreCase: true),
                objective.RpmStart.HasValue || objective.RpmEnd.HasValue
                    ? new RpmBand(objective.RpmStart ?? throw new ArgumentException("Falta RpmStart."),
                        objective.RpmEnd ?? throw new ArgumentException("Falta RpmEnd.")) : null, objective.UsefulPowerFraction)).ToArray()
                ?? throw new ArgumentException("La solicitud requiere objetivos.");
            string fingerprint = TwoStrokeParetoDesign.Fingerprint(project.Current, axes, objectives, request.Constraints);
            var resume = checkpointFull is not null && File.Exists(checkpointFull)
                ? TwoStrokeFiles.LoadParetoCheckpoint(checkpointFull, fingerprint).Study : null;
            var run = TwoStrokeParetoDesign.Run(project.Current, axes, objectives, request.Workers, cancellation.Token,
                new Progress<TwoStrokeStudyProgress>(p => Console.WriteLine($"evaluated={p.Evaluated}/{p.Total} candidate={p.Evaluation.Id} status={p.Evaluation.Status}")),
                request.Constraints, resume, checkpointFull is null ? null : snapshot => TwoStrokeFiles.SaveParetoCheckpoint(checkpointFull, new(snapshot, fingerprint)));
            var result = new TwoStrokeParetoResult(projectFull, "2t-grid-pareto-v1", run.ParetoFront.ToArray(),
                run.Candidates.Select(c => new TwoStrokeParetoCandidateResult(c.Id, c.ParameterValues.ToArray(),
                    c.Scores.ToArray(), c.Eligible, c.Exclusion)).ToArray(), run.Cancelled, run.Milliseconds);
            Directory.CreateDirectory(Path.GetDirectoryName(resultFull)!);
            string temporary = resultFull + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllText(temporary, JsonSerializer.Serialize(result, JsonOptions));
                File.Move(temporary, resultFull);
            }
            finally
            {
                if (File.Exists(temporary)) File.Delete(temporary);
            }
            Console.WriteLine($"2T Pareto: candidates={run.Candidates.Count}; front=[{string.Join(',', run.ParetoFront)}]; elapsed_ms={run.Milliseconds:F1}; result={resultFull}");
            return run.Cancelled ? 130 : run.ParetoFront.Count == 0 ? 3 : 0;
        }
        catch (OperationCanceledException) { return 130; }
        catch (Exception ex) { Console.Error.WriteLine(ex.Message); return 1; }
        finally { Console.CancelKeyPress -= handler; }
    }
}
