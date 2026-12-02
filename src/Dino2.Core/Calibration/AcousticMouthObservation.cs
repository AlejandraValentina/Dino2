using System.Numerics;
using Dino2.Core.Thermochemistry;
using Dino2.Core.TwoStroke;

namespace Dino2.Core.Calibration;

/// <summary>Complex pressure reflection at the shared 2T exhaust mouth or a probe upstream in its uniform stinger.</summary>
public static class AcousticMouthObservation
{
    public static bool IsReflection(string observable) => observable is "reflection_real" or "reflection_imag";

    public static void Validate(PhysicalObservation observation, string solver)
    {
        if (solver != "multi-two-stroke" || observation.Route != solver ||
            observation.Component != "shared-exhaust" || observation.AngleDeg is not null || observation.Cylinder is not null ||
            observation.HarmonicOrder is not > 0 || observation.PositionM is not double position ||
            !double.IsFinite(position) ||
            !(observation.Plane == "mouth" && position == 0 && observation.AcousticPropagation is null ||
              observation.Plane == "uniform-stinger-probe" && position > 0 && observation.AcousticPropagation is null ||
              observation.Plane == "uniform-reciprocal-lossy-stinger-probe" && position > 0 &&
                observation.AcousticPropagation is { AttenuationNpPerM: >= 0 and < double.PositiveInfinity,
                    PhaseWavenumberRadPerM: > 0 and < double.PositiveInfinity }) ||
            observation.OperatorId != "pressure-wave-ratio-v1" || observation.SensorResponse is null ||
            observation.Reduction != "reflected-over-incident-exp-iwt" || observation.Unit != "1")
            throw new ArgumentException($"{observation.Id}: invalid complex mouth reflection contract.");
        observation.SensorResponse.Validate();
        if (observation.SensorResponse.Offset != 0)
            throw new ArgumentException($"{observation.Id}: a complex pressure ratio cannot carry a DC offset.");
    }

    public static double Predict(PhysicalObservation observation, MultiTwoStrokeConfiguration configuration, MultiTwoStrokePoint point)
    {
        var cylinder = configuration.Cylinder;
        var expansion = cylinder.Expansion;
        double position = observation.PositionM!.Value;
        if (configuration.SharedExhaust is null || !cylinder.Numerics.RadiatingExhaust || position > expansion.StingerM)
            throw new CalibrationEvaluationException("AcousticPlaneUnavailable", $"{observation.Id}: no active mouth or probe outside the uniform stinger.");

        double[] mixture = TwoStrokeDuct.TailMixture(cylinder);
        double temperature = cylinder.Tail.TemperatureK;
        double soundSpeed = Math.Sqrt(SpeciesThermodynamics.Gamma(mixture, temperature) *
            SpeciesThermodynamics.GasConstant(mixture) * temperature);
        int order = observation.HarmonicOrder!.Value;
        double frequency = order * (point.Rpm / 60d);
        double waveNumber = 2 * Math.PI * frequency / soundSpeed;
        double phaseWavenumber = observation.AcousticPropagation?.PhaseWavenumberRadPerM ?? waveNumber;
        if (Math.Max(waveNumber, phaseWavenumber) * expansion.StingerDiameterM / 2 > .25)
            throw new CalibrationEvaluationException("AcousticBandExceeded", $"{observation.Id}: ka exceeds .25.");

        var samples = point.Cycle.Where(sample => sample.AngleDeg >= 0 && sample.AngleDeg < 360).ToArray();
        if (samples.Length < 3 || samples.Any(sample =>
            sample.IncidentAcousticPressurePa is null || sample.ExhaustMouthPressurePa is null))
            throw new CalibrationEvaluationException("AcousticTraceUnavailable", $"{observation.Id}: incomplete mouth wave trace.");
        Complex incident = Complex.Zero, reflected = Complex.Zero;
        double basePressure = cylinder.Tail.PressurePa;
        for (int i = 0; i < samples.Length; i++)
        {
            var left = samples[i];
            bool wrap = i == samples.Length - 1;
            var right = samples[wrap ? 0 : i + 1];
            double gap = right.AngleDeg - left.AngleDeg + (wrap ? 360 : 0);
            if (!(gap > 0) || gap * order > 360d / 16)
                throw new CalibrationEvaluationException("AcousticUndersampled", $"{observation.Id}: harmonic needs at least 16 samples per wavelength in phase.");
            Add(left, gap);
            Add(right, gap);
        }

        double excursion = samples.Max(sample => Math.Abs(sample.IncidentAcousticPressurePa!.Value));
        if (2 * incident.Magnitude <= Math.Max(1e-10 * basePressure, .005 * excursion))
            throw new CalibrationEvaluationException("AcousticUnexcited", $"{observation.Id}: the incident harmonic is unresolved.");
        Complex mouth = reflected / incident;
        // For exp(+i*omega*t), each leg from probe to mouth and back contributes exp(-(alpha+i*beta)*d).
        double attenuation = observation.AcousticPropagation?.AttenuationNpPerM ?? 0;
        Complex probe = mouth * Complex.FromPolarCoordinates(Math.Exp(-2 * attenuation * position), -2 * phaseWavenumber * position);
        Complex measured = observation.SensorResponse!.Apply(frequency, probe);
        return observation.Observable == "reflection_real" ? measured.Real : measured.Imaginary;

        void Add(MultiTwoStrokeSample sample, double gap)
        {
            Complex weight = gap / 720 * Complex.FromPolarCoordinates(1, -order * sample.AngleDeg * Math.PI / 180);
            double outgoing = sample.IncidentAcousticPressurePa!.Value;
            incident += weight * outgoing;
            reflected += weight * (sample.ExhaustMouthPressurePa!.Value - basePressure - outgoing);
        }
    }
}
