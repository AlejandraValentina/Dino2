namespace Dino2.Core.Calibration;

/// <summary>
/// Spectral factorization of a symmetric positive-semidefinite measurement covariance.
/// Eigenvalues at or below RelativeEigenvalueTolerance × λmax are unresolved and projected out.
/// This corresponds to retaining covariance singular values above sqrt(tolerance) of the largest.
/// </summary>
public sealed class CovarianceSubspace
{
    public const double DefaultRelativeEigenvalueTolerance = 1e-10;
    private readonly double[] eigenvalues;
    private readonly double[,] eigenvectors;
    private readonly int[] resolved;

    private CovarianceSubspace(double[] eigenvalues, double[,] eigenvectors, int[] resolved, double tolerance)
    { this.eigenvalues = eigenvalues; this.eigenvectors = eigenvectors; this.resolved = resolved; RelativeEigenvalueTolerance = tolerance; }

    public int Dimension => eigenvalues.Length;
    public int Rank => resolved.Length;
    public double RelativeEigenvalueTolerance { get; }
    public double MaximumEigenvalue => eigenvalues.Length == 0 ? 0 : eigenvalues[0];
    public double PseudoLogDeterminant => resolved.Sum(i => Math.Log(eigenvalues[i]));
    public IReadOnlyList<double> Eigenvalues => eigenvalues;

    public static CovarianceSubspace Factor(double[,] covariance, double relativeEigenvalueTolerance = DefaultRelativeEigenvalueTolerance)
    {
        int n = covariance.GetLength(0);
        if (n == 0 || covariance.GetLength(1) != n || !(relativeEigenvalueTolerance > 0 && relativeEigenvalueTolerance < 1))
            throw new ArgumentException("Covariance must be nonempty, square and use a relative eigenvalue tolerance in (0,1).");
        var a = (double[,])covariance.Clone();
        var v = new double[n, n];
        for (int i = 0; i < n; i++) v[i, i] = 1;
        double scale = 0;
        for (int i = 0; i < n; i++) for (int j = 0; j < n; j++)
        {
            if (!double.IsFinite(a[i, j])) throw new ArgumentException("Covariance entries must be finite.");
            scale = Math.Max(scale, Math.Abs(a[i, j]));
            if (Math.Abs(a[i, j] - a[j, i]) > 1e-12 * Math.Max(Math.Abs(a[i, j]), Math.Abs(a[j, i])))
                throw new ArgumentException("Covariance must be symmetric.");
        }
        if (!(scale > 0)) throw new ArgumentException("Covariance must contain a positive resolved mode.");
        for (int sweep = 0; sweep < Math.Max(24, 8 * n); sweep++)
        {
            double largest = 0;
            for (int p = 0; p < n - 1; p++) for (int q = p + 1; q < n; q++) largest = Math.Max(largest, Math.Abs(a[p, q]));
            if (largest <= 1e-14 * scale) break;
            for (int p = 0; p < n - 1; p++) for (int q = p + 1; q < n; q++)
            {
                double apq = a[p, q];
                if (Math.Abs(apq) <= 1e-15 * scale) continue;
                double angle = .5 * Math.Atan2(2 * apq, a[q, q] - a[p, p]);
                double c = Math.Cos(angle), s = Math.Sin(angle);
                double app = a[p, p], aqq = a[q, q];
                a[p, p] = c * c * app - 2 * s * c * apq + s * s * aqq;
                a[q, q] = s * s * app + 2 * s * c * apq + c * c * aqq;
                a[p, q] = a[q, p] = 0;
                for (int k = 0; k < n; k++) if (k != p && k != q)
                {
                    double akp = a[k, p], akq = a[k, q];
                    a[k, p] = a[p, k] = c * akp - s * akq;
                    a[k, q] = a[q, k] = s * akp + c * akq;
                }
                for (int k = 0; k < n; k++)
                {
                    double vkp = v[k, p], vkq = v[k, q];
                    v[k, p] = c * vkp - s * vkq;
                    v[k, q] = s * vkp + c * vkq;
                }
            }
        }
        int[] order = Enumerable.Range(0, n).OrderByDescending(i => a[i, i]).ToArray();
        var values = order.Select(i => a[i, i]).ToArray();
        var vectors = new double[n, n];
        for (int k = 0; k < n; k++) for (int i = 0; i < n; i++) vectors[i, k] = v[i, order[k]];
        double max = values[0];
        if (!(max > 0)) throw new ArgumentException("Covariance must contain a positive resolved mode.");
        if (values.Any(value => value < -relativeEigenvalueTolerance * max))
            throw new ArgumentException("Covariance is indefinite; only positive-semidefinite blocks can be projected.");
        int[] resolved = Enumerable.Range(0, n).Where(i => values[i] > relativeEigenvalueTolerance * max).ToArray();
        if (resolved.Length == 0) throw new ArgumentException("Covariance has no eigenmode above the declared rank threshold.");
        return new(values, vectors, resolved, relativeEigenvalueTolerance);
    }

    public double[] Whiten(IReadOnlyList<double> vector)
    {
        if (vector.Count != Dimension) throw new ArgumentException("Vector dimension does not match covariance.");
        var result = new double[Rank];
        for (int r = 0; r < Rank; r++)
        {
            int k = resolved[r]; double projection = 0;
            for (int i = 0; i < Dimension; i++) projection += eigenvectors[i, k] * vector[i];
            result[r] = projection / Math.Sqrt(eigenvalues[k]);
        }
        return result;
    }

    public double[] WhitenInInputCoordinates(IReadOnlyList<double> vector)
    {
        double[] whitened = Whiten(vector);
        var result = new double[Dimension];
        for (int r = 0; r < Rank; r++)
            for (int i = 0; i < Dimension; i++)
                result[i] += eigenvectors[i, resolved[r]] * whitened[r];
        return result;
    }

    public double[] ProjectResolved(IReadOnlyList<double> vector)
    {
        if (vector.Count != Dimension) throw new ArgumentException("Vector dimension does not match covariance.");
        var result = new double[Dimension];
        foreach (int k in resolved)
        {
            double projection = 0;
            for (int i = 0; i < Dimension; i++) projection += eigenvectors[i, k] * vector[i];
            for (int i = 0; i < Dimension; i++) result[i] += eigenvectors[i, k] * projection;
        }
        return result;
    }

    public double[] TransformStandardNormal(IReadOnlyList<double> standardNormal)
    {
        if (standardNormal.Count != Rank) throw new ArgumentException("Standard-normal vector dimension must equal covariance rank.");
        var result = new double[Dimension];
        for (int r = 0; r < Rank; r++)
        {
            int k = resolved[r]; double scale = Math.Sqrt(eigenvalues[k]) * standardNormal[r];
            for (int i = 0; i < Dimension; i++) result[i] += eigenvectors[i, k] * scale;
        }
        return result;
    }

    public double NullspaceNorm(IReadOnlyList<double> vector)
    {
        var projected = ProjectResolved(vector);
        double sum = 0;
        for (int i = 0; i < Dimension; i++) sum += Math.Pow(vector[i] - projected[i], 2);
        return Math.Sqrt(sum);
    }

    public double[,] WhitenRows(double[,] rows)
    {
        if (rows.GetLength(0) != Dimension) throw new ArgumentException("Matrix row dimension does not match covariance.");
        var result = new double[Rank, rows.GetLength(1)];
        for (int r = 0; r < Rank; r++)
        {
            int k = resolved[r]; double scale = 1 / Math.Sqrt(eigenvalues[k]);
            for (int col = 0; col < rows.GetLength(1); col++)
                for (int i = 0; i < Dimension; i++) result[r, col] += eigenvectors[i, k] * rows[i, col] * scale;
        }
        return result;
    }

    public double[,] WhitenCovarianceDerivative(double[,] derivative)
    {
        if (derivative.GetLength(0) != Dimension || derivative.GetLength(1) != Dimension)
            throw new ArgumentException("Covariance derivative dimension does not match block.");
        var left = WhitenRows(derivative);
        var transposed = new double[Dimension, Rank];
        for (int i = 0; i < Rank; i++)
            for (int j = 0; j < Dimension; j++)
                transposed[j, i] = left[i, j];
        return WhitenRows(transposed);
    }

    public bool HasSameSupport(CovarianceSubspace other)
    {
        if (Dimension != other.Dimension || Rank != other.Rank) return false;
        if (Rank == Dimension) return true;
        foreach (int k in resolved)
        {
            var direction = Enumerable.Range(0, Dimension).Select(i => eigenvectors[i, k]).ToArray();
            if (other.NullspaceNorm(direction) > 1e-8) return false;
        }
        return true;
    }

    public IReadOnlyList<double> ProjectedEigenvalues => resolved.Select(i => eigenvalues[i]).ToArray();
}

public sealed record CovarianceBlockDiagnostic(string Name, int Dimension, int ResolvedRank,
    double RelativeEigenvalueTolerance, double NullspaceResidualNorm, double PseudoLogDeterminant,
    IReadOnlyList<double> ResolvedEigenvalues)
{
    public IReadOnlyList<double> StandardizationScales { get; init; } = [];
}
