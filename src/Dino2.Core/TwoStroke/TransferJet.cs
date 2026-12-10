namespace Dino2.Core.TwoStroke;

public readonly record struct TransferJetVector(double InwardRadial, double Tangential, double Axial)
{
    internal TransferJetVector Scale(double magnitude) =>
        new(InwardRadial * magnitude, Tangential * magnitude, Axial * magnitude);
}

/// <summary>Azimuth in the cylinder plane; yaw from the inward radial axis toward increasing
/// azimuth; elevation toward the head. Hydraulic diameter refers to the supplied full-open section.</summary>
public sealed record TransferJetGeometry(string Id, double AzimuthDeg, double ElevationDeg,
    double YawDeg, double? HydraulicDiameterM = null)
{
    public TransferJetVector Direction
    {
        get
        {
            double elevation = ElevationDeg * Math.PI / 180, yaw = YawDeg * Math.PI / 180;
            return new(Math.Cos(elevation) * Math.Cos(yaw), Math.Cos(elevation) * Math.Sin(yaw), Math.Sin(elevation));
        }
    }

    internal void Validate()
    {
        if (string.IsNullOrWhiteSpace(Id) || !(AzimuthDeg >= 0 && AzimuthDeg < 360) ||
            !(ElevationDeg >= -90 && ElevationDeg <= 90) || !(YawDeg >= -180 && YawDeg <= 180) ||
            (HydraulicDiameterM is double diameter && !(double.IsFinite(diameter) && diameter > 0)))
            throw new ArgumentException("Geometría TransferJet inválida.");
    }
}

/// <summary>Diagnostic of the accepted cylinder face. Positive mass, velocity and enthalpy
/// enter the cylinder. Temperature and density are throat conditions when a flowing trace exists.</summary>
public sealed record TransferJetSample(TransferJetGeometry Geometry, double GeometricAreaM2,
    double? EffectiveAreaM2, double MassKgPerS, double FreshKgPerS, double EnthalpyW,
    double? ThroatPressurePa, double? TemperatureK, double? DensityKgPerM3, double? VelocityMps,
    TransferJetVector? MomentumFluxN, double CylinderPressurePa, double RunnerEdgePressurePa)
{
    /// <summary>Signed species mass fluxes at this runner's cylinder face.</summary>
    public IReadOnlyList<double>? SpeciesKgPerS { get; init; }
}
