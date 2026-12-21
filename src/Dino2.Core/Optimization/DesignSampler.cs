namespace Dino2.Core.Optimization;

/// <summary>
/// Muestreo inicial reproducible: Latin hypercube (LHS) con PRNG propio documentado
/// (diseño OPT-01, sección "Muestreo inicial reproducible"). Estratifica cada dimensión en N
/// estratos con una permutación sembrada por dimensión; cada muestra cae en el centro del estrato
/// asignado más un offset uniforme [0,1). La semilla y el estado del PRNG se persisten, de modo
/// que la misma configuración reproduce exactamente la misma secuencia de candidatos.
/// </summary>
public static class DesignSampler
{
    /// <summary>
    /// Genera <paramref name="count"/> muestras normalizadas en [0,1)^dimensions.
    /// Orden de consumo del PRNG (determinista y documentado): primero las permutaciones
    /// dimensión por dimensión (Fisher-Yates), después los offsets fila por fila.
    /// </summary>
    public static double[][] Sample(int count, int dimensions, DesignPrng prng)
    {
        ArgumentNullException.ThrowIfNull(prng);
        if (count < 1 || dimensions < 1)
            throw new ArgumentException("El muestreo LHS requiere al menos una muestra y una dimensión.");

        var permutations = new int[dimensions][];
        for (int d = 0; d < dimensions; d++)
        {
            var permutation = new int[count];
            for (int i = 0; i < count; i++) permutation[i] = i;
            for (int i = count - 1; i > 0; i--)
            {
                int j = (int)(prng.NextUInt64() % (ulong)(i + 1));
                (permutation[i], permutation[j]) = (permutation[j], permutation[i]);
            }
            permutations[d] = permutation;
        }

        var samples = new double[count][];
        for (int row = 0; row < count; row++)
        {
            var values = new double[dimensions];
            for (int d = 0; d < dimensions; d++)
                values[d] = (permutations[d][row] + prng.NextDouble()) / count;
            samples[row] = values;
        }
        return samples;
    }
}