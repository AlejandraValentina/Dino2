using Dino2.Core.Studies;

namespace Dino2.Core.Optimization;

/// <summary>
/// Sensibilidad de un parámetro sobre el objetivo (OPT-03, diseño OPT-01): diferencias finitas por
/// pares sobre la muestra inicial (rango de |Δobjetivo/Δparámetro|) y coeficiente lineal de mínimos
/// cuadrados sobre la preferencia del objetivo como estimador robusto. <see cref="NormalizedCoefficient"/>
/// = coeficiente × (máx−mín) de la campaña: cambio de preferencia al recorrer todo el rango editable
/// del parámetro (en minimización el signo se invierte, coherente con <see cref="StudyObjective.Preference"/>).
/// </summary>
public sealed record DesignSensitivity(string ParameterId, double MinimumSlope, double MaximumSlope,
    double SlopeRange, double LinearCoefficient, double NormalizedCoefficient, int Pairs, int Samples);

/// <summary>
/// Interacción por pares (OPT-03): término cruzado c_de de un ajuste local bilineal con los
/// parámetros normalizados a [0,1] sobre su rango editable (u = (x−mín)/(máx−mín)). El modelo es
/// score ≈ a + b_d·u_d + b_e·u_e + c_de·u_d·u_e; c_de es el contraste de esquinas
/// f(1,1)−f(1,0)−f(0,1)+f(0,0). |c_de| grande indica que el efecto de un parámetro depende del otro.
/// </summary>
public sealed record DesignInteraction(string ParameterA, string ParameterB, double CrossCoefficient, int Samples);

/// <summary>
/// Cambio recomendado por parámetro (OPT-03): mover el parámetro desde su valor de la línea base
/// hasta el valor del mejor punto observado (máxima preferencia entre todas las evaluaciones
/// elegibles, incluida la muestra inicial y el refinamiento adaptativo). ExpectedGain =
/// ganancia observada de preferencia entre la base y ese punto (evidencia real, no extrapolación
/// lineal); LinearCoefficient (ajuste lineal sobre la preferencia, calculado sobre las mismas
/// evaluaciones elegibles observadas) y SlopeRange (estimador sin sesgo adaptativo de la muestra
/// inicial) son evidencia adicional. BestCandidateId identifica el punto observado que respalda
/// el cambio (trazabilidad).
/// </summary>
public sealed record DesignRecommendation(string ParameterId, double CurrentValue, double RecommendedValue,
    double ExpectedGain, double LinearCoefficient, double SlopeRange, double BaseScore, double CurrentScore,
    int BestCandidateId);

/// <summary>
/// Comparación A/B (OPT-03): curvas de candidato y referencia, ventaja de preferencia y veredicto
/// de escala única vía <see cref="StudyVerification.ClassifySingle"/> (sin banda empírica; el
/// refinamiento ×2/×4 es alcance de OPT-04). Las curvas provienen de evaluaciones con curvas de una
/// ejecución no pausada; las recargadas del checkpoint traen Points vacíos (documentado).
/// </summary>
public sealed record DesignComparison(int CandidateId, int ReferenceId, StudyVerdict Verdict,
    double? Advantage, IReadOnlyList<StudyPoint> CandidateCurve, IReadOnlyList<StudyPoint> ReferenceCurve);

/// <summary>
/// Conclusiones del optimizador de diseño (OPT-03): sensibilidad e interacciones de parámetros sobre
/// la muestra inicial, cambios recomendados con evidencia y comparación A/B con curvas. Reutiliza
/// <see cref="StudyObjective.Preference"/> (no reimplementa fórmulas de objetivos) y
/// <see cref="StudyVerification.ClassifySingle"/> (no duplica la lógica de veredicto en Studies).
/// Solo evaluaciones elegibles (factibles + puntuaciones finitas) y objetivo 0 por defecto (el que
/// gobierna la búsqueda adaptativa). La sensibilidad y las interacciones usan solo la muestra inicial
/// (id ≤ SampleSize, sin sesgo adaptativo); las recomendaciones usan todas las evaluaciones
/// elegibles observadas (incluido el refinamiento adaptativo), porque el mejor cambio observado
/// puede estar fuera de la muestra inicial. Ajustes por mínimos cuadrados con eliminación gaussiana,
/// pivoteo parcial y guarda de pivote cero (variable libre → 0, determinista, sin lanzar).
/// </summary>
public static class DesignInsights
{
    /// <summary>
    /// Sensibilidad por parámetro sobre el objetivo <paramref name="objectiveIndex"/> (0 = el que
    /// gobierna la búsqueda adaptativa). Usa solo evaluaciones elegibles de la muestra inicial
    /// (id ≤ SampleSize): cobertura amplia, sin el sesgo del afinado adaptativo. Requiere al menos
    /// un par de evaluaciones elegibles con valores distintos del parámetro; los parámetros sin
    /// datos suficientes se omiten (documentado). Slopes = |Δobjetivo/Δparámetro| por par; el
    /// coeficiente lineal se ajusta sobre la preferencia del objetivo (signo según minimice/maximice).
    /// </summary>
    public static IReadOnlyList<DesignSensitivity> Sensitivity(DesignCampaign campaign,
        IReadOnlyList<DesignEvaluation> evaluations, IReadOnlyList<double[]> values, int objectiveIndex = 0)
    {
        ArgumentNullException.ThrowIfNull(campaign);
        ArgumentNullException.ThrowIfNull(evaluations);
        ArgumentNullException.ThrowIfNull(values);
        ValidateObjective(campaign, objectiveIndex);
        var objective = campaign.Objectives[objectiveIndex];
        var sample = EligibleSample(campaign, evaluations, values, objectiveIndex);
        var result = new List<DesignSensitivity>();
        for (int d = 0; d < campaign.Parameters.Count; d++)
        {
            var spec = campaign.Parameters[d];
            double minSlope = double.PositiveInfinity, maxSlope = double.NegativeInfinity;
            int pairs = 0;
            for (int i = 0; i < sample.Count; i++)
                for (int j = i + 1; j < sample.Count; j++)
                {
                    double dx = sample[j].Values[d] - sample[i].Values[d];
                    if (dx == 0) continue; // mismo valor: sin pendiente definida
                    double slope = Math.Abs((sample[j].Score - sample[i].Score) / dx);
                    minSlope = Math.Min(minSlope, slope);
                    maxSlope = Math.Max(maxSlope, slope);
                    pairs++;
                }
            if (pairs == 0) continue; // parámetro sin variación en la muestra: sin sensibilidad medible
            double coefficient = LinearCoefficient(sample, d, objective);
            double normalized = coefficient * (spec.Maximum - spec.Minimum);
            result.Add(new DesignSensitivity(spec.Id, minSlope, maxSlope, maxSlope - minSlope,
                coefficient, normalized, pairs, sample.Count));
        }
        return Array.AsReadOnly(result.ToArray());
    }

    private static void ValidateObjective(DesignCampaign campaign, int objectiveIndex)
    {
        if (objectiveIndex < 0 || objectiveIndex >= campaign.Objectives.Count)
            throw new ArgumentOutOfRangeException(nameof(objectiveIndex), "El objetivo indicado no existe en la campaña.");
    }

    /// <summary>Punto de muestra: id del candidato, valores y puntuación del objetivo (ya finita y elegible).</summary>
    private sealed record SamplePoint(int CandidateId, double[] Values, double Score);

    /// <summary>
    /// Evaluaciones elegibles con puntuación finita del objetivo. Con <paramref name="initialOnly"/>
    /// (sensibilidad/interacciones) se excluye el afinado adaptativo (id &gt; SampleSize) para no
    /// sesgar la estimación; sin esa exclusión (recomendaciones) se incluye todo el cambio
    /// observado, porque el mejor punto puede estar en el refinamiento adaptativo.
    /// </summary>
    private static List<SamplePoint> EligibleSample(DesignCampaign campaign,
        IReadOnlyList<DesignEvaluation> evaluations, IReadOnlyList<double[]> values, int objectiveIndex,
        bool initialOnly = true)
    {
        var sample = new List<SamplePoint>();
        for (int i = 0; i < evaluations.Count && i < values.Count; i++)
        {
            var evaluation = evaluations[i];
            if (initialOnly && evaluation.CandidateId > campaign.SampleSize) continue;
            if (!evaluation.Eligible) continue;
            if (evaluation.Scores.Count <= objectiveIndex) continue;
            var score = evaluation.Scores[objectiveIndex];
            if (score is not double finite || !double.IsFinite(finite)) continue;
            sample.Add(new SamplePoint(evaluation.CandidateId, values[i], finite));
        }
        return sample;
    }

    /// <summary>
    /// Coeficiente lineal de mínimos cuadrados (pendiente física) de la preferencia del objetivo
    /// (<see cref="StudyObjective.Preference"/>) sobre el valor del parámetro d: en minimización
    /// el signo se invierte respecto a la puntuación cruda, de modo que el coeficiente describe
    /// "qué dirección mejora" de forma coherente con el resto del módulo (mejor punto, ganancia
    /// observada, ventaja A/B). Fórmula cerrada exacta para un predictor; denominador cero
    /// (valores idénticos) → 0, determinista.
    /// </summary>
    private static double LinearCoefficient(List<SamplePoint> sample, int d, StudyObjective objective)
    {
        double sumX = 0, sumY = 0, sumXX = 0, sumXY = 0;
        int n = sample.Count;
        foreach (var p in sample)
        {
            double y = objective.Preference(p.Score);
            sumX += p.Values[d];
            sumY += y;
            sumXX += p.Values[d] * p.Values[d];
            sumXY += p.Values[d] * y;
        }
        double denominator = n * sumXX - sumX * sumX;
        if (denominator == 0) return 0;
        return (n * sumXY - sumX * sumY) / denominator;
    }

    /// <summary>
    /// Interacciones por pares (OPT-03): término cruzado c_de de un ajuste local bilineal. Cada
    /// parámetro se normaliza a [0,1] sobre su rango editable; el modelo es
    /// score ≈ a + b_d·u_d + b_e·u_e + c_de·u_d·u_e (diseño [1, u_d, u_e, u_d·u_e]). Usa solo
    /// evaluaciones elegibles de la muestra inicial. Un par se analiza solo si el ajuste identifica
    /// los cuatro términos (rango 4); si no (menos de cuatro muestras o columnas degeneradas), el par
    /// se omite — no se reporta c_de = 0 como si fuera "sin interacción" cuando no es identificable.
    /// </summary>
    public static IReadOnlyList<DesignInteraction> Interactions(DesignCampaign campaign,
        IReadOnlyList<DesignEvaluation> evaluations, IReadOnlyList<double[]> values, int objectiveIndex = 0)
    {
        ArgumentNullException.ThrowIfNull(campaign);
        ArgumentNullException.ThrowIfNull(evaluations);
        ArgumentNullException.ThrowIfNull(values);
        ValidateObjective(campaign, objectiveIndex);
        var sample = EligibleSample(campaign, evaluations, values, objectiveIndex);
        var result = new List<DesignInteraction>();
        for (int d = 0; d < campaign.Parameters.Count; d++)
            for (int e = d + 1; e < campaign.Parameters.Count; e++)
            {
                if (sample.Count < 4) continue; // cuatro términos requieren al menos cuatro muestras
                var design = new double[sample.Count][];
                var response = new double[sample.Count];
                for (int i = 0; i < sample.Count; i++)
                {
                    double ud = Normalize(sample[i].Values[d], campaign.Parameters[d]);
                    double ue = Normalize(sample[i].Values[e], campaign.Parameters[e]);
                    design[i] = new double[] { 1, ud, ue, ud * ue };
                    response[i] = sample[i].Score;
                }
                var (coefficients, rank) = LeastSquares(design, response);
                if (rank < 4) continue; // término cruzado no identificable: par omitido
                result.Add(new DesignInteraction(campaign.Parameters[d].Id, campaign.Parameters[e].Id,
                    coefficients[3], sample.Count));
            }
        return Array.AsReadOnly(result.ToArray());
    }

    /// <summary>Normaliza un valor al intervalo [0,1] sobre el rango editable del parámetro.</summary>
    private static double Normalize(double value, DesignParameterSpec spec) =>
        (value - spec.Minimum) / (spec.Maximum - spec.Minimum);

    /// <summary>
    /// Resuelve mínimos cuadrados por ecuaciones normales (XᵀX β = Xᵀy) con eliminación gaussiana,
    /// pivoteo parcial y guarda de pivote cero con tolerancia relativa (|pivote| ≤ escala × 1e-12):
    /// una columna sin variación deja su coeficiente en 0 (variable libre), determinista y sin
    /// lanzar. La tolerancia evita que residuos de coma flotante de columnas dependientes cuenten
    /// como pivote no cero. Devuelve los coeficientes en el orden del diseño y el rango de la matriz
    /// normal (número de pivotes no cero), para distinguir "coeficiente cero" de "no identificable".
    /// </summary>
    private static (double[] Coefficients, int Rank) LeastSquares(double[][] design, double[] response)
    {
        int rows = design.Length;
        int columns = rows > 0 ? design[0].Length : 0;
        var coefficients = new double[columns];
        if (rows == 0 || columns == 0) return (coefficients, 0);

        var normal = new double[columns, columns];
        var rhs = new double[columns];
        for (int i = 0; i < rows; i++)
            for (int a = 0; a < columns; a++)
            {
                rhs[a] += design[i][a] * response[i];
                for (int b = 0; b < columns; b++)
                    normal[a, b] += design[i][a] * design[i][b];
            }

        int rank = 0;
        double scale = 0;
        for (int a = 0; a < columns; a++)
            scale = Math.Max(scale, Math.Abs(normal[a, a]));
        double tol = scale * 1e-12; // pivote ≈ 0 relativo: residuo de columna dependiente, no señal
        for (int col = 0; col < columns; col++)
        {
            int pivot = col;
            for (int row = col + 1; row < columns; row++)
                if (Math.Abs(normal[row, col]) > Math.Abs(normal[pivot, col])) pivot = row;
            if (Math.Abs(normal[pivot, col]) <= tol) continue; // pivote cero: variable libre → coeficiente 0
            rank++;
            if (pivot != col)
            {
                for (int k = 0; k < columns; k++)
                    (normal[col, k], normal[pivot, k]) = (normal[pivot, k], normal[col, k]);
                (rhs[col], rhs[pivot]) = (rhs[pivot], rhs[col]);
            }
            for (int row = col + 1; row < columns; row++)
            {
                double factor = normal[row, col] / normal[col, col];
                if (factor == 0) continue;
                for (int k = col; k < columns; k++)
                    normal[row, k] -= factor * normal[col, k];
                rhs[row] -= factor * rhs[col];
            }
        }

        for (int col = columns - 1; col >= 0; col--)
        {
            if (Math.Abs(normal[col, col]) <= tol) { coefficients[col] = 0; continue; }
            double sum = rhs[col];
            for (int k = col + 1; k < columns; k++)
                sum -= normal[col, k] * coefficients[k];
            coefficients[col] = sum / normal[col, col];
        }
        return (coefficients, rank);
    }

    /// <summary>
    /// Cambio recomendado por parámetro (OPT-03). Requiere línea base elegible (id 0): sin una base
    /// válida no hay cambio defendible. Candidato recomendado = el valor del parámetro en el mejor
    /// punto observado entre todas las evaluaciones elegibles, incluida la muestra inicial y el
    /// refinamiento adaptativo (id &gt; SampleSize): la exclusión adaptativa se conserva solo en
    /// sensibilidad/interacciones (estimación sin sesgo), no en la selección del mejor cambio
    /// observado. Máxima preferencia, empate: primero, determinista. ExpectedGain = ganancia
    /// observada de preferencia entre la base y ese punto (Preference(best) − Preference(base)
    /// &gt; 0), es decir, evidencia real, no una extrapolación lineal que pueda contradecir la
    /// dirección observada. LinearCoefficient (ajuste lineal sobre la preferencia, sobre las mismas
    /// evaluaciones elegibles observadas) y SlopeRange (estimador sin sesgo adaptativo de la muestra
    /// inicial) se reportan como evidencia adicional; no condicionan la recomendación. Se omite el
    /// parámetro si el mejor punto no cambia su valor respecto a la base, y no hay cambios si la base
    /// es el mejor punto observado (o empata con él): sin mejora observada no hay cambio defendible.
    /// BestCandidateId hace trazable la evidencia. Limitación: la ganancia es el efecto conjunto
    /// base→mejor punto; en campañas multidimensionales la recomendación por parámetro es el valor
    /// de ese punto, no una descomposición del efecto por parámetro.
    /// </summary>
    public static IReadOnlyList<DesignRecommendation> Recommendations(DesignCampaign campaign,
        IReadOnlyList<DesignEvaluation> evaluations, IReadOnlyList<double[]> values, int objectiveIndex = 0)
    {
        ArgumentNullException.ThrowIfNull(campaign);
        ArgumentNullException.ThrowIfNull(evaluations);
        ArgumentNullException.ThrowIfNull(values);
        ValidateObjective(campaign, objectiveIndex);
        var objective = campaign.Objectives[objectiveIndex];
        // Todas las evaluaciones elegibles observadas, incluido el refinamiento adaptativo:
        // el mejor cambio observado puede estar fuera de la muestra inicial (corrección revisión 2).
        var sample = EligibleSample(campaign, evaluations, values, objectiveIndex, initialOnly: false);
        if (sample.Count == 0) return Array.Empty<DesignRecommendation>();

        // Línea base elegible (id 0): referencia del cambio recomendado.
        int baseIndex = -1;
        for (int i = 0; i < evaluations.Count && i < values.Count; i++)
        {
            var evaluation = evaluations[i];
            if (evaluation.CandidateId != 0 || !evaluation.Eligible || evaluation.Scores.Count <= objectiveIndex) continue;
            if (evaluation.Scores[objectiveIndex] is not double s || !double.IsFinite(s)) continue;
            baseIndex = i;
            break;
        }
        if (baseIndex < 0) return Array.Empty<DesignRecommendation>(); // sin base elegible: sin cambio defendible
        double baseScore = evaluations[baseIndex].Scores[objectiveIndex]!.Value;
        var baseValues = values[baseIndex];

        // Mejor punto observado entre las evaluaciones elegibles por preferencia (empate: primero,
        // determinista). Incluye el refinamiento adaptativo (id > SampleSize).
        var best = sample[0];
        double bestPreference = objective.Preference(best.Score);
        foreach (var p in sample)
        {
            double preference = objective.Preference(p.Score);
            if (preference > bestPreference) { best = p; bestPreference = preference; }
        }
        // Base = mejor punto (o empate): sin mejora observada, ningún cambio es defendible.
        if (best.CandidateId == 0) return Array.Empty<DesignRecommendation>();
        // Ganancia observada de preferencia base→mejor punto (evidencia real, estrictamente positiva).
        double observedGain = bestPreference - objective.Preference(baseScore);
        if (observedGain <= 0) return Array.Empty<DesignRecommendation>();

        var sensitivities = Sensitivity(campaign, evaluations, values, objectiveIndex);
        var result = new List<DesignRecommendation>();
        for (int d = 0; d < campaign.Parameters.Count; d++)
        {
            var spec = campaign.Parameters[d];
            double currentValue = baseValues[d];
            double recommendedValue = best.Values[d];
            if (recommendedValue == currentValue) continue; // el mejor punto no cambia este parámetro: sin cambio
            double coefficient = LinearCoefficient(sample, d, objective);
            double slopeRange = sensitivities.FirstOrDefault(s => s.ParameterId == spec.Id)?.SlopeRange ?? 0;
            result.Add(new DesignRecommendation(spec.Id, currentValue, recommendedValue, observedGain,
                coefficient, slopeRange, baseScore, best.Score, best.CandidateId));
        }
        return Array.AsReadOnly(result.ToArray());
    }

    /// <summary>
    /// Comparación A/B (OPT-03): ventaja de preferencia entre candidato y referencia y veredicto de
    /// escala única vía <see cref="StudyVerification.ClassifySingle"/>. Las curvas provienen de las
    /// evaluaciones pasadas (deben traerse Points; las recargadas del checkpoint traen Points vacíos,
    /// documentado). La ventaja es Preference(candidate) − Preference(reference); el veredicto la
    /// interpreta sin banda empírica (el refinamiento ×2/×4 es alcance de OPT-04).
    /// Solo compara evaluaciones elegibles (convergidas, factibles y con puntuaciones finitas): si
    /// cualquiera de los dos lados no es elegible (p. ej. un candidato Completed con Feasibility=false
    /// al violar una restricción dura), la comparación se clasifica Unavailable sin ventaja fabricada
    /// y las curvas se conservan; un diseño prohibido no puede declararse Superior.
    /// </summary>
    public static DesignComparison Compare(DesignCampaign campaign, DesignEvaluation candidate,
        DesignEvaluation reference, int objectiveIndex = 0)
    {
        ArgumentNullException.ThrowIfNull(campaign);
        ArgumentNullException.ThrowIfNull(candidate);
        ArgumentNullException.ThrowIfNull(reference);
        ValidateObjective(campaign, objectiveIndex);
        if (candidate.CandidateId == reference.CandidateId)
            throw new ArgumentException("El candidato y la referencia deben ser distintos.");
        if (candidate.Scores.Count <= objectiveIndex || reference.Scores.Count <= objectiveIndex)
            throw new ArgumentException("Las evaluaciones no traen la puntuación del objetivo indicado.");
        if (!candidate.Eligible || !reference.Eligible)
            return new DesignComparison(candidate.CandidateId, reference.CandidateId, StudyVerdict.Unavailable,
                null, candidate.Points, reference.Points);
        var objective = campaign.Objectives[objectiveIndex];
        double? advantage = candidate.Scores[objectiveIndex] is double c && reference.Scores[objectiveIndex] is double r
            && double.IsFinite(c) && double.IsFinite(r)
            ? objective.Preference(c) - objective.Preference(r)
            : null;
        var level = new StudyLevel(1, candidate.Scores[objectiveIndex], reference.Scores[objectiveIndex],
            advantage, null, null, candidate.Error ?? reference.Error);
        var (verdict, _) = StudyVerification.ClassifySingle(level);
        return new DesignComparison(candidate.CandidateId, reference.CandidateId, verdict, advantage,
            candidate.Points, reference.Points);
    }
}