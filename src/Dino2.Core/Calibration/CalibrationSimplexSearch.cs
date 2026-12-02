namespace Dino2.Core.Calibration;

public enum CalibrationSimplexStep { Initialize, Reflect, Expand, Contract, Shrink }

/// <summary>The evaluated vertices and the transition awaiting the next objective value.</summary>
public sealed class CalibrationSimplexState
{
    public List<CalibrationSearchMode> Vertices { get; init; } = [];
    public CalibrationSimplexStep Step { get; set; }
    public CalibrationSearchMode? Reflection { get; set; }
    public int ShrinkIndex { get; set; }
}

/// <summary>Box-constrained Nelder–Mead with initial edges scaled by parameter ranges.</summary>
internal sealed class CalibrationSimplexSearch(CalibrationSearchState search,
    (CalibrationParameter Parameter, int Index)[] free, int starts, int budget, double tolerance)
{
    private CalibrationSimplexState State => search.Simplex!;
    private List<CalibrationSearchMode> Vertices => State.Vertices;

    public void Prepare()
    {
        while (search.Pending is null && search.Start < starts)
        {
            if (search.Simplex is null)
            {
                search.Reservation = (budget - search.Evaluations) / (starts - search.Start);
                search.StartEvaluations = 0;
                search.Simplex = new();
            }
            if (search.StartEvaluations >= search.Reservation)
            {
                search.Exhausted = search.Evaluations == budget;
                Finish();
                continue;
            }
            if (State.Step == CalibrationSimplexStep.Initialize)
            {
                var initial = (double[])search.Initializations[search.Start].Clone();
                if (Vertices.Count > 0)
                {
                    var (parameter, index) = free[Vertices.Count - 1];
                    double step = .2 * (parameter.Upper - parameter.Lower);
                    initial[index] += initial[index] + step <= parameter.Upper ? step : -step;
                }
                search.Pending = initial;
                return;
            }
            if (State.Step == CalibrationSimplexStep.Reflect)
            {
                Vertices.Sort((left, right) => left.Objective.CompareTo(right.Objective));
                if (free.All(p => Vertices.Max(v => v.Parameters[p.Index]) - Vertices.Min(v => v.Parameters[p.Index])
                    <= tolerance * (p.Parameter.Upper - p.Parameter.Lower)))
                {
                    Finish();
                    continue;
                }
            }
            search.Pending = State.Step switch
            {
                CalibrationSimplexStep.Reflect => Project(-1, Vertices[^1].Parameters),
                CalibrationSimplexStep.Expand => Project(-2, Vertices[^1].Parameters),
                CalibrationSimplexStep.Contract => Project(.5,
                    State.Reflection!.Objective < Vertices[^1].Objective ? State.Reflection.Parameters : Vertices[^1].Parameters),
                CalibrationSimplexStep.Shrink => Midpoint(Vertices[0].Parameters, Vertices[State.ShrinkIndex].Parameters),
                _ => throw new InvalidOperationException("Invalid simplex transition.")
            };
        }
    }

    public void Accept(double[] vector, double value)
    {
        var point = new CalibrationSearchMode(value, vector);
        switch (State.Step)
        {
            case CalibrationSimplexStep.Initialize:
                if (Vertices.Count == 0) search.StartsExecuted++;
                Vertices.Add(point);
                if (Vertices.Count == free.Length + 1) State.Step = CalibrationSimplexStep.Reflect;
                break;
            case CalibrationSimplexStep.Reflect:
                if (value < Vertices[0].Objective)
                {
                    State.Reflection = point;
                    State.Step = CalibrationSimplexStep.Expand;
                }
                else if (value < Vertices[^2].Objective)
                    ReplaceWorst(point);
                else
                {
                    State.Reflection = point;
                    State.Step = CalibrationSimplexStep.Contract;
                }
                break;
            case CalibrationSimplexStep.Expand:
                ReplaceWorst(value < State.Reflection!.Objective ? point : State.Reflection);
                break;
            case CalibrationSimplexStep.Contract:
                if (value < Math.Min(State.Reflection!.Objective, Vertices[^1].Objective)) ReplaceWorst(point);
                else
                {
                    State.ShrinkIndex = 1;
                    State.Step = CalibrationSimplexStep.Shrink;
                }
                break;
            case CalibrationSimplexStep.Shrink:
                Vertices[State.ShrinkIndex++] = point;
                if (State.ShrinkIndex == Vertices.Count) State.Step = CalibrationSimplexStep.Reflect;
                break;
        }
    }

    private double[] Project(double scale, double[] end)
    {
        var candidate = (double[])Vertices[0].Parameters.Clone();
        foreach (var (parameter, index) in free)
        {
            double center = Vertices.Take(free.Length).Average(vertex => vertex.Parameters[index]);
            candidate[index] = Math.Clamp(center + scale * (end[index] - center), parameter.Lower, parameter.Upper);
        }
        return candidate;
    }

    private static double[] Midpoint(double[] left, double[] right) =>
        left.Zip(right, (a, b) => a + .5 * (b - a)).ToArray();

    private void ReplaceWorst(CalibrationSearchMode point)
    {
        Vertices[^1] = point;
        State.Step = CalibrationSimplexStep.Reflect;
        State.Reflection = null;
    }

    private void Finish()
    {
        if (Vertices.Count > 0) search.Modes.Add(Vertices.MinBy(vertex => vertex.Objective)!);
        search.Start++;
        search.Simplex = null;
    }
}
