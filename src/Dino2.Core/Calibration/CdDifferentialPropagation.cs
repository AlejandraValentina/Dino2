namespace Dino2.Core.Calibration;

/// <summary>Propagates fixed inputs in the support of the declared covariance.</summary>
public static class CdDifferentialPropagation
{
    public sealed record Result(IReadOnlyList<double[]> Modes, IReadOnlyList<IReadOnlyList<double>> Responses,
        IReadOnlyList<IReadOnlyList<double>> Covariance, IReadOnlyList<double> Disagreement, string Status);

    public static Result Evaluate(double[] center, double[,] covariance, Func<double[], double[]> predict)
    {
        int n = center.Length;
        var modes = Modes(covariance);
        int count = predict(center).Length;
        var coarse = new double[count, modes.Count];
        var fine = new double[count, modes.Count];
        for (int k = 0; k < modes.Count; k++)
        {
            Probe(k, .5, coarse);
            Probe(k, .25, fine);
        }
        var disagreement = new double[count];
        for (int i = 0; i < count; i++)
        {
            double signal = 0, difference = 0;
            for (int k = 0; k < modes.Count; k++)
            {
                signal += fine[i, k] * fine[i, k];
                difference += Math.Pow(coarse[i, k] - fine[i, k], 2);
            }
            disagreement[i] = Math.Sqrt(difference) / Math.Max(Math.Sqrt(signal), 1e-15);
        }
        var result = new double[count, count];
        for (int i = 0; i < count; i++)
            for (int j = 0; j < count; j++)
                for (int k = 0; k < modes.Count; k++)
                    result[i, j] += fine[i, k] * fine[j, k];

        return new(modes, Rows(fine), Rows(result), disagreement,
            disagreement.Any(value => value > .1) ? "PerturbationSensitive" :
            fine.Cast<double>().All(value => value == 0) ? "VanishingDifferential" : "StableAcrossPerturbationSteps");

        void Probe(int k, double step, double[,] response)
        {
            var plus = predict(Enumerable.Range(0, n).Select(i => center[i] + step * modes[k][i]).ToArray());
            var minus = predict(Enumerable.Range(0, n).Select(i => center[i] - step * modes[k][i]).ToArray());
            for (int i = 0; i < count; i++)
                response[i, k] = (plus[i] - minus[i]) / (2 * step);
        }
    }

    private static IReadOnlyList<double[]> Modes(double[,] covariance)
    {
        int n = covariance.GetLength(0);
        var scales = Enumerable.Range(0, n).Select(i => Math.Sqrt(covariance[i, i])).ToArray();
        if (scales.Any(value => !double.IsFinite(value))) throw new ArgumentException("Invalid input variances.");
        var correlation = new double[n, n];
        for (int i = 0; i < n; i++)
            for (int j = 0; j < n; j++)
            {
                if (!double.IsFinite(covariance[i,j]) || ((scales[i] == 0 || scales[j] == 0) && covariance[i,j] != 0))
                    throw new ArgumentException("Invalid covariance for a deterministic input.");
                if (scales[i] > 0 && scales[j] > 0) correlation[i, j] = covariance[i,j] / scales[i] / scales[j];
            }
        if (scales.All(value => value == 0)) return [];
        var factor = CovarianceSubspace.Factor(correlation);
        return Enumerable.Range(0, factor.Rank).Select(k =>
        {
            var basis = new double[factor.Rank];
            basis[k] = 1;
            return factor.TransformStandardNormal(basis).Select((value, i) => value * scales[i]).ToArray();
        }).ToArray();
    }

    public sealed record ConditionalInput(double[,] Covariance, double[,] Gain, CovarianceSubspace Support)
    {
        public double[] Means(double[] means, double[] deltas)
        {
            var projected = Support.ProjectResolved(deltas);
            double error = deltas.Zip(projected, (a,b) => Math.Pow(a - b, 2)).Sum();
            if (Math.Sqrt(error) > 1e-10 * Math.Max(1, Math.Sqrt(deltas.Sum(value => value * value))))
                throw new CalibrationEvaluationException("CdPriorSupportMismatch", "Controlled map coefficients are outside the measured covariance support.");
            return means.Select((mean, i) => mean + deltas.Select((delta, j) => Gain[i, j] * delta).Sum()).ToArray();
        }
    }

    public static ConditionalInput Condition(double[,] joint, IReadOnlyList<int> held, IReadOnlyList<int> controlled)
    {
        var block = new double[controlled.Count, controlled.Count];
        for (int i = 0; i < controlled.Count; i++)
            for (int j = 0; j < controlled.Count; j++)
                block[i,j] = joint[controlled[i], controlled[j]];
        var support = CovarianceSubspace.Factor(block);
        var gain = new double[held.Count, controlled.Count];
        var whitened = held.Select(i => support.Whiten(controlled.Select(j => joint[i,j]).ToArray())).ToArray();
        for (int j = 0; j < controlled.Count; j++)
        {
            var unit = new double[controlled.Count];
            unit[j] = 1;
            var column = support.Whiten(unit);
            for (int i = 0; i < held.Count; i++) gain[i,j] = Dot(whitened[i], column);
        }
        var covariance = new double[held.Count, held.Count];
        for (int i = 0; i < held.Count; i++)
            for (int j = 0; j < held.Count; j++)
            {
                double reduction = Dot(whitened[i], whitened[j]);
                double original = joint[held[i], held[j]];
                double value = original - reduction;
                covariance[i,j] = Math.Abs(value) <= 1e-12 * Math.Max(Math.Abs(original), Math.Abs(reduction)) ? 0 : value;
            }
        return new(covariance, gain, support);
    }

    private static double Dot(double[] left, double[] right) => left.Zip(right, (a,b) => a*b).Sum();

    private static IReadOnlyList<IReadOnlyList<double>> Rows(double[,] matrix) =>
        Enumerable.Range(0, matrix.GetLength(0))
            .Select(i => (IReadOnlyList<double>)Enumerable.Range(0, matrix.GetLength(1)).Select(j => matrix[i,j]).ToArray()).ToArray();
}
