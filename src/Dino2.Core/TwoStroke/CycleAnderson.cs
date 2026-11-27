namespace Dino2.Core.TwoStroke;

// Type-II Anderson on a fixed cycle map, with a short memory and fixed physical scales.
// Center the affine least-squares problem at the newest evaluation.
internal sealed class CycleAnderson(double[] scales, int depth)
{
    private readonly List<(double[] Image, double[] Residual)> history = [];

    internal void Clear() => history.Clear();

    internal void Add(double[] input, double[] image)
    {
        var residual = new double[scales.Length];
        for (int i = 0; i < residual.Length; i++)
            if (scales[i] > 0) residual[i] = (image[i] - input[i]) / scales[i];
        if (history.Count == depth + 1) history.RemoveAt(0);
        history.Add((image, residual));
    }

    internal bool TryExtrapolate(out double[] proposal)
    {
        proposal = [];
        int count = history.Count - 1;
        if (count < 2) return false;
        var latest = history[^1];
        var basis = new double[count][];
        var matrix = new double[count, count];
        var rhs = new double[count];
        double initialNorm = Math.Sqrt(Dot(latest.Residual, latest.Residual));
        int rank = 0;
        for (int j = 0; j < count; j++)
        {
            var older = history[count - 1 - j];
            var column = new double[scales.Length];
            for (int i = 0; i < column.Length; i++)
                column[i] = latest.Residual[i] - older.Residual[i];
            // Reorthogonalize because the slow modes make consecutive columns almost parallel.
            for (int pass = 0; pass < 2; pass++)
                for (int k = 0; k < j; k++)
                {
                    double projection = Dot(basis[k], column);
                    matrix[k, j] += projection;
                    for (int i = 0; i < column.Length; i++) column[i] -= projection * basis[k][i];
                }
            double norm = Math.Sqrt(Dot(column, column));
            if (!(norm > Math.Max(1e-14, 1e-7 * initialNorm))) break;
            matrix[j, j] = norm;
            for (int i = 0; i < column.Length; i++) column[i] /= norm;
            basis[j] = column;
            rhs[j] = Dot(column, latest.Residual);
            rank++;
        }
        if (rank == 0 || Dot(rhs, rhs) < .04 * initialNorm * initialNorm) return false;

        for (int j = rank - 1; j >= 0; j--)
        {
            for (int k = j + 1; k < rank; k++) rhs[j] -= matrix[j, k] * rhs[k];
            rhs[j] /= matrix[j, j];
            if (!double.IsFinite(rhs[j]) || Math.Abs(rhs[j]) > 1e4) return false;
        }

        var delta = new double[scales.Length];
        double largest = 0;
        for (int i = 0; i < delta.Length; i++)
        {
            if (scales[i] == 0) continue;
            for (int j = 0; j < rank; j++)
                delta[i] -= rhs[j] * (latest.Image[i] - history[count - 1 - j].Image[i]);
            largest = Math.Max(largest, Math.Abs(delta[i]) / scales[i]);
        }
        if (!(largest > 0 && double.IsFinite(largest))) return false;
        double damping = Math.Min(1, .15 / largest);
        proposal = (double[])latest.Image.Clone();
        for (int i = 0; i < delta.Length; i++) proposal[i] += damping * delta[i];
        return true;
    }

    private static double Dot(double[] left, double[] right)
    {
        double sum = 0;
        for (int i = 0; i < left.Length; i++) sum += left[i] * right[i];
        return sum;
    }
}
