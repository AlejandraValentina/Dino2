namespace Dino2.Core.Calibration;

public static class CalibrationExamples
{
    public static CalibrationProblem Identifiable()
    {
        var p = new[] { new CalibrationParameter("gain", .4, 0, 2), new CalibrationParameter("offset", -.4, -2, 2) };
        var obs = new List<CalibrationObservation>();
        foreach (var (x, z) in new[] { (0d, 1d), (1d, 0d), (1d, 1d), (2d, -1d), (-1d, 2d), (.5, -.5) })
            obs.Add(new($"bench-{obs.Count + 1}", "response", 1.25 * x - .35 * z, .02,
                new Dictionary<string, double> { ["gain"] = x, ["offset"] = z }));
        return new("synthetic-well-conditioned", "linear-feature", p, obs, "synthetic", "generated:calibration-example-v1");
    }

    public static IReadOnlyList<CalibrationResult> VerifySyntheticBanks()
    {
        var good = Run(Identifiable(), 31, 8, 12000);
        var correlatedProblem = Identifiable() with
        {
            Name = "synthetic-correlated",
            Observations = Enumerable.Range(0, 6).Select(i => new CalibrationObservation($"c{i}", "response", 1.25 * (i + 1), .02,
                new Dictionary<string, double> { ["gain"] = i + 1, ["offset"] = i + 1 + (i % 2) * 1e-5 })).ToArray()
        };
        var correlated = Run(correlatedProblem, 32, 8, 12000);
        var missing = Identifiable() with
        {
            Name = "synthetic-unidentifiable",
            Observations = [new("same-direction", "response", 2.5, .02, new Dictionary<string, double> { ["gain"] = 1, ["offset"] = 1 })]
        };
        var weak = Run(missing, 33, 8, 12000);
        var incomplete = Identifiable() with { Name = "synthetic-incomplete", Observations = Identifiable().Observations.Take(2).ToArray() };
        var partial = Run(incomplete, 34, 8, 12000);
        var noisy = Identifiable() with { Name = "synthetic-noise", Observations = Identifiable().Observations.Select((o, i) => o with { Measured = o.Measured + (i % 2 == 0 ? .01 : -.01) }).ToArray() };
        var noise = Run(noisy, 35, 8, 12000);
        var multi = Run(Identifiable(), 36, 12, 16000);
        var constrainedProblem = Identifiable() with { Name = "synthetic-bounds", Parameters = [new("gain", .8, 0, 1), new("offset", -.4, -2, 2)] };
        var constrained = Run(constrainedProblem, 37, 8, 12000);
        var budget = Run(Identifiable(), 38, 1, 2);
        var fixedProblem = Identifiable() with { Name = "synthetic-fixed", Parameters = [new("gain", 1.25, 1.25, 1.25, true), new("offset", 0, -2, 2)] };
        var fixedResult = Run(fixedProblem, 39, 8, 12000);
        var multimodalProblem = new CalibrationProblem("synthetic-multiple-solutions", "quadratic-feature",
            [new("signed_root", .6, -2, 2)],
            [new("positive target", "squared response", 1, .01, new Dictionary<string, double> { ["signed_root"] = 1 })],
            "synthetic", "generated:calibration-multiple-roots-v1");
        var multimodal = Run(multimodalProblem, 40, 12, 12000);
        if (Math.Abs(good.Parameters[0].Value - 1.25) > 1e-4 || Math.Abs(good.Parameters[1].Value + .35) > 1e-4)
            throw new InvalidOperationException("Well-conditioned synthetic calibration failed recovery.");
        if (weak.Parameters.Any(x => x.Status == ParameterStatus.Identified)) throw new InvalidOperationException("Rank-deficient case was incorrectly identified.");
        if (!budget.BudgetExhausted || !constrained.Parameters[0].Value.Equals(1d) || !constrained.Parameters[0].BoundaryActive || constrained.Parameters[0].Status != ParameterStatus.Indeterminate || fixedResult.Parameters[0].Status != ParameterStatus.Fixed)
            throw new InvalidOperationException("Budget, bounds, or fixed-parameter checks failed.");
        if (multimodal.AlternativeSolutions.Count == 0) throw new InvalidOperationException("Multiple-solution case did not preserve its competing mode.");
        return [good, correlated, weak, partial, noise, multi, constrained, budget, fixedResult, multimodal];
    }

    private static CalibrationResult Run(CalibrationProblem p, int seed, int starts, int budget) => CalibrationEngine.Run(p, seed, starts, budget);
}
