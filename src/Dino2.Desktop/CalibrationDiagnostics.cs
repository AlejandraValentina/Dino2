using System.Collections;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Dino2.Core.Calibration;

namespace Dino2.Desktop;

public partial class CalibrationWindow
{
    private void ClearDiagnostics()
    {
        foreach (var grid in new[] { ResidualRows, CovarianceRows, ParameterCovarianceRows, PropagationRows,
            Directions, Sensitivities, Conditions, RejectedConditions, NodeRows })
            grid.ItemsSource = null;
        NodeSummary.Text = "Cargue un ajuste físico con nodos Cd.";
        ClearStudies();
        CalibrationPages.SelectedIndex = 0;
    }

    private void ClearStudies()
    {
        ProfileRows.ItemsSource = RefinementRows.ItemsSource = RefinementObservables.ItemsSource = null;
        ProfilePlot.SetLines([]);
    }

    private void ShowFit(CalibrationResult fit)
    {
        Parameters.ItemsSource = fit.Parameters.Select(p => new ParameterRow(p.Name, p.Value, p.StandardUncertainty95, p.InputClass,
            p.BoundaryActive ? "Indeterminado · cota activa" : p.Status switch
            {
                ParameterStatus.Fixed => "Fijado", ParameterStatus.Identified => "Estimado · identificado",
                ParameterStatus.PartiallyIdentified => "Parcialmente identificado", _ => "Indeterminado"
            }, FormatValues(p.Correlations))).ToArray();
        ResidualRows.ItemsSource = fit.Residuals;
        CovarianceRows.ItemsSource = fit.CovarianceDiagnostics.Select(block => new
        {
            Bloque = block.Name, Dimensión = block.Dimension, Rango = block.ResolvedRank,
            ToleranciaRelativa = block.RelativeEigenvalueTolerance, ResiduoNulo = block.NullspaceResidualNorm,
            LogDeterminante = block.PseudoLogDeterminant,
            Autovalores = string.Join(", ", block.ResolvedEigenvalues.Select(value => value.ToString("G6")))
        }).ToArray();
        Directions.ItemsSource = fit.WeakDirections.Select(direction => new
        {
            SingularRelativo = direction.RelativeSingularValue, DirecciónEscalada = FormatValues(direction.ScaledParameterComponents)
        }).ToArray();
        Sensitivities.ItemsSource = fit.SensitivityStepChecks;
        RejectedConditions.ItemsSource = fit.FailedEvaluations.Select(failure => new
        {
            Estado = failure.State, Condición = failure.Run?.ConditionId, Rpm = failure.Run?.Rpm,
            Vector = FormatValues(failure.ParameterVector), Detalle = failure.Detail
        }).ToArray();
        ParameterCovarianceRows.ItemsSource = fit.JointCovariance is { } covariance
            ? MatrixRows(fit.Parameters.Select(p => p.Name).ToArray(), covariance) : null;
    }

    private void ShowPhysicalEvidence(PhysicalCalibrationResult value)
    {
        Conditions.ItemsSource = value.FinalRuns.Select(run => new
        {
            Condición = run.ConditionId, run.Rpm, Estado = run.State, Modelo = run.ModelId, Revisión = run.Revision,
            ErrorPeriódico = run.PeriodicError, Intentos = run.WorkAttempts, TiempoMs = run.ElapsedMilliseconds, Detalle = run.Detail
        }).ToArray();
        PropagationRows.ItemsSource = value.InputUncertaintyPropagation is { } propagation
            ? MatrixRows(propagation.ObservationIds, propagation.PredictedObservableCovariance) : null;
        NodeRows.ItemsSource = value.CalibratedMapNodes.Select(node => new
        {
            Parámetro = node.Parameter, Apertura = node.Opening, RelaciónP = node.PressureRatio,
            node.Cd, Incertidumbre95 = node.StandardUncertainty95, Cara = node.Face, Sentido = node.Direction,
            Correlaciones = FormatValues(node.Correlations), Modelo = node.CompatibleModel,
            Fuente = node.Source, node.SourceSha256
        }).ToArray();
        NodeSummary.Text = $"Nodos Cd · {value.NumericalIdentificationStatus ?? "diagnóstico local"} · {value.CalibratedMapNodes.Count} nodos";
    }

    private void ShowProfile(LikelihoodProfileResult profile)
    {
        var points = profile.Points;
        ProfileRows.ItemsSource = points.Select(point => new
        {
            ValorFijado = point.FixedValue, Objetivo = point.Objective, Delta = point.DeltaObjective,
            Evaluaciones = point.ObjectiveEvaluations, CorridasBúsqueda = point.SearchSolverRuns,
            CorridasDiagnóstico = point.DiagnosticSolverRuns, CorridasFinales = point.FinalSolverRuns,
            CotaActiva = point.AnyNuisanceBoundActive, PresupuestoAgotado = point.BudgetExhausted,
            Rechazos = string.Join(", ", point.InvalidEvaluationsByState.Select(pair => $"{pair.Key} {pair.Value}")),
            Parámetros = FormatValues(point.ReoptimizedParameters)
        }).ToArray();
        ProfilePlot.Caption = $"Perfil de {profile.Parameter} · ΔJ";
        ProfilePlot.SetLines([
            new("Objetivo relativo", points.Select(point => new Point(point.FixedValue, point.DeltaObjective)).ToArray(), Brushes.Teal),
            new("Umbral", [new(points[0].FixedValue, profile.Threshold), new(points[^1].FixedValue, profile.Threshold)], Brushes.Sienna, Dashed: true)
        ]);
        CalibrationPages.SelectedItem = ProfilesPage;
    }

    private void ShowRefinement(PhysicalRefinementResult value)
    {
        RefinementRows.ItemsSource = value.Categories.Select(category => new
        {
            Control = category.Category, Estado = category.Status, Ajustes = FormatValues(category.EffectiveOverrides),
            Nominales = category.AdditionalNominalSolverRuns, Sondas = category.PerturbationSolverRuns.Count,
            Detalle = category.Detail ?? value.BaselineCdFailure
        }).ToArray();
        var absolute = value.Categories.SelectMany(category => (category.ErrorBudget?.Observables ?? []).Select(observation => new
        {
            category.Category, observation.Observable, Magnitud = "Presupuesto absoluto",
            Resultado = observation.NumericalToExperimentalRatio,
            Criterio = category.ErrorBudget!.PerObservableBudgetSigma[observation.Observable],
            Estado = observation.NumericalToExperimentalRatio <= category.ErrorBudget.PerObservableBudgetSigma[observation.Observable]
                ? "Dentro del presupuesto" : "Excede el presupuesto"
        }));
        var differential = value.Categories.SelectMany(category => category.CdDifferentials.Select(observation => new
        {
            category.Category, Observable = observation.ObservationId, Magnitud = "Variación diferencial Cd",
            Resultado = observation.RelativeDifferentialChange, Criterio = 0.1, Estado = observation.Status
        }));
        RefinementObservables.ItemsSource = absolute.Concat(differential).ToArray();
        CalibrationPages.SelectedItem = RefinementPage;
    }

    private static IEnumerable MatrixRows(IReadOnlyList<string> labels, IReadOnlyList<IReadOnlyList<double>> matrix) =>
        matrix.SelectMany((row, i) => row.Select((value, j) => new { Fila = labels[i], Columna = labels[j], Valor = value })).ToArray();

    private static string FormatValues(IReadOnlyDictionary<string, double>? values) =>
        values is null ? "" : string.Join(", ", values.Select(pair => $"{pair.Key} {pair.Value:G6}"));
}
