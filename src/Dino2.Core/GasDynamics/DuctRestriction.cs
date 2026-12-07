using Dino2.Core.FourStroke;
using Dino2.Core.Thermochemistry;

namespace Dino2.Core.GasDynamics;

/// <summary>Stationary adiabatic restriction. Forward flow is from the engine toward the reservoir.</summary>
public sealed record DuctRestriction(double PositionFromReservoirM, double DiameterM, double ThicknessM,
    double ForwardCd, double ReverseCd, double DarcyFrictionFactor = .03)
{
    internal void Validate(double ductLengthM)
    {
        if (!double.IsFinite(PositionFromReservoirM + DiameterM + ThicknessM + ForwardCd + ReverseCd + DarcyFrictionFactor) ||
            PositionFromReservoirM < .001 || PositionFromReservoirM > ductLengthM - .001 ||
            DiameterM <= 0 || ThicknessM < 0 || ThicknessM > DiameterM ||
            ForwardCd is <= 0 or > 1 || ReverseCd is <= 0 or > 1 || DarcyFrictionFactor is < 0 or > .15)
            throw new ArgumentException("Restricción: revisar posición interior, diámetro, espesor y pérdidas direccionales.");
    }

    internal double Area(bool towardReservoir)
    {
        double cd = towardReservoir ? ForwardCd : ReverseCd;
        // Series loss correction for a short bore. The edge loss is in Cd.
        return Math.PI / 4 * DiameterM * DiameterM * cd /
            Math.Sqrt(1 + cd * cd * DarcyFrictionFactor * ThicknessM / DiameterM);
    }

    internal double Flux(GasEquation equation, double sectionArea, ReadOnlySpan<double> a, GasState left,
        ReadOnlySpan<double> b, GasState right, Span<double> flux)
    {
        // Outgoing acoustic impedances connect the duct states to the two plate faces.
        double wallLeft = equation.WallPressure(left, true), wallRight = equation.WallPressure(right, false);
        if (wallLeft <= 0 || wallRight <= 0)
            throw new ModelDomainException("Restricción: la aproximación de impedancia agotó la presión de cara.");
        double zl = left.SoundSpeed / sectionArea, zr = right.SoundSpeed / sectionArea;
        double equalization = (wallLeft - wallRight) / (zl + zr);
        double area = Area(equalization < 0);
        double low = 0, high = 1;
        for (int iteration = 0; iteration < 32; iteration++)
        {
            double fraction = .5 * (low + high);
            double trial = equalization * fraction;
            double capacity = ReactiveCylinder.Nozzle(area, wallLeft - zl * trial, left.Temperature,
                left.GasConstant, left.Gamma, wallRight + zr * trial, right.Temperature, right.GasConstant, right.Gamma);
            if (Math.Abs(capacity) >= Math.Abs(trial)) low = fraction;
            else high = fraction;
        }
        double mass = equalization * .5 * (low + high);
        var donor = mass >= 0 ? left : right;
        var q = mass >= 0 ? a : b;
        for (int i = 0; i < equation.SpeciesCount; i++) flux[i] = mass * q[i] / donor.Density;
        flux[equation.Tag] = mass * q[equation.Tag] / donor.Density;
        flux[equation.Energy] = mass * (donor.Energy + donor.Pressure) / donor.Density;
        double advectiveMomentum = mass * mass / (donor.Density * sectionArea);
        flux[equation.Momentum] = sectionArea * (wallLeft - zl * mass) + advectiveMomentum;
        return sectionArea * (wallRight + zr * mass) + advectiveMomentum;
    }
}
