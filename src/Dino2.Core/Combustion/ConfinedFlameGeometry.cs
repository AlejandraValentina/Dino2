namespace Dino2.Core.Combustion;

/// <summary>
/// Centered cylindrical-equivalent chamber. Coordinates use the bore axis as z,
/// with the piston at z=0 and the head at z=HeightM. This is a declared
/// research geometry, not an inferred production combustion chamber.
/// </summary>
public sealed record CylindricalChamber(double BoreM, double HeightM)
{
    public void Validate()
    {
        if (!double.IsFinite(BoreM) || !double.IsFinite(HeightM) || BoreM <= 0 || HeightM <= 0)
            throw new ArgumentException("Bore and chamber height must be finite and positive.");
    }
}

/// <summary>Sphere center and radius in chamber coordinates, all in metres.</summary>
public sealed record SphericalFlame(double XCenterM, double YCenterM, double ZCenterM, double RadiusM)
{
    public void Validate()
    {
        if (!double.IsFinite(XCenterM) || !double.IsFinite(YCenterM) || !double.IsFinite(ZCenterM) ||
            !double.IsFinite(RadiusM) || RadiusM <= 0)
            throw new ArgumentException("Flame sphere coordinates must be finite and its radius positive.");
    }
}

/// <summary>
/// Geometric intersection of an ideal spherical flame front with a cylindrical
/// equivalent chamber. Area is the spherical surface inside the chamber and
/// volume is the sphere/chamber intersection. No burned-gas expansion or mass
/// relation is inferred from this geometry.
/// </summary>
public sealed record ConfinedFlameGeometryResult(double FrontAreaM2, double SweptVolumeM3,
    double RelativeVolumeErrorEstimate, double RelativeAreaErrorEstimate, int AxialIntervals)
{
    public bool IsFiniteAndNonNegative => double.IsFinite(FrontAreaM2) && FrontAreaM2 >= 0 &&
        double.IsFinite(SweptVolumeM3) && SweptVolumeM3 >= 0;
}

public sealed record FlameWallContacts(bool Head, bool Piston, bool Liner);

public static class ConfinedFlameGeometry
{
    public static FlameWallContacts Contacts(CylindricalChamber chamber, SphericalFlame flame, double toleranceM)
    {
        ArgumentNullException.ThrowIfNull(chamber); ArgumentNullException.ThrowIfNull(flame);
        chamber.Validate(); flame.Validate();
        if (!double.IsFinite(toleranceM) || toleranceM < 0) throw new ArgumentOutOfRangeException(nameof(toleranceM));
        double radialExtent = Math.Sqrt(flame.XCenterM * flame.XCenterM + flame.YCenterM * flame.YCenterM) + flame.RadiusM;
        return new(flame.ZCenterM + flame.RadiusM >= chamber.HeightM - toleranceM,
            flame.ZCenterM - flame.RadiusM <= toleranceM,
            radialExtent >= chamber.BoreM / 2 - toleranceM);
    }

    /// <summary>
    /// Integrates sphere area and volume clipped by the bore and both end planes.
    /// Doubling midpoint quadrature provides an a-posteriori refinement estimate.
    /// </summary>
    public static ConfinedFlameGeometryResult Evaluate(CylindricalChamber chamber,
        SphericalFlame flame, int axialIntervals = 128)
    {
        ArgumentNullException.ThrowIfNull(chamber);
        ArgumentNullException.ThrowIfNull(flame);
        chamber.Validate();
        flame.Validate();
        if (axialIntervals is < 8 or > 8192)
            throw new ArgumentOutOfRangeException(nameof(axialIntervals), "Use 8–8192 axial quadrature intervals.");

        double coarseArea = IntegrateArea(chamber, flame, axialIntervals);
        double coarseVolume = IntegrateVolume(chamber, flame, axialIntervals);
        double fineArea = IntegrateArea(chamber, flame, axialIntervals * 2);
        double fineVolume = IntegrateVolume(chamber, flame, axialIntervals * 2);
        double areaError = Math.Abs(fineArea - coarseArea) / Math.Max(fineArea, 1e-300);
        double volumeError = Math.Abs(fineVolume - coarseVolume) / Math.Max(fineVolume, 1e-300);
        return new(fineArea, fineVolume, volumeError, areaError, axialIntervals * 2);
    }

    private static double IntegrateArea(CylindricalChamber chamber, SphericalFlame flame, int n)
    {
        double radius = chamber.BoreM / 2;
        double z0 = Math.Max(0, flame.ZCenterM - flame.RadiusM);
        double z1 = Math.Min(chamber.HeightM, flame.ZCenterM + flame.RadiusM);
        if (z1 <= z0) return 0;
        double dz = (z1 - z0) / n;
        double area = 0;
        double offset = Math.Sqrt(flame.XCenterM * flame.XCenterM + flame.YCenterM * flame.YCenterM);
        for (int i = 0; i < n; i++)
        {
            double z = z0 + (i + .5) * dz;
            double q2 = flame.RadiusM * flame.RadiusM - (z - flame.ZCenterM) * (z - flame.ZCenterM);
            if (q2 <= 0) continue;
            double q = Math.Sqrt(q2);
            double fraction = InsideBoreAzimuthFraction(radius, offset, q);
            area += 2 * Math.PI * flame.RadiusM * fraction * dz;
        }
        return area;
    }

    private static double IntegrateVolume(CylindricalChamber chamber, SphericalFlame flame, int n)
    {
        double z0 = Math.Max(0, flame.ZCenterM - flame.RadiusM);
        double z1 = Math.Min(chamber.HeightM, flame.ZCenterM + flame.RadiusM);
        if (z1 <= z0) return 0;
        double dz = (z1 - z0) / n;
        double boreRadius = chamber.BoreM / 2;
        double offset = Math.Sqrt(flame.XCenterM * flame.XCenterM + flame.YCenterM * flame.YCenterM);
        double volume = 0;
        for (int i = 0; i < n; i++)
        {
            double z = z0 + (i + .5) * dz;
            double q2 = flame.RadiusM * flame.RadiusM - (z - flame.ZCenterM) * (z - flame.ZCenterM);
            if (q2 > 0) volume += CircleIntersectionArea(boreRadius, Math.Sqrt(q2), offset) * dz;
        }
        return volume;
    }

    private static double InsideBoreAzimuthFraction(double boreRadius, double offset, double ringRadius)
    {
        if (offset <= 1e-15) return ringRadius <= boreRadius ? 1 : 0;
        double threshold = (boreRadius * boreRadius - offset * offset - ringRadius * ringRadius) /
            (2 * offset * ringRadius);
        if (threshold >= 1) return 1;
        if (threshold <= -1) return 0;
        return 1 - Math.Acos(threshold) / Math.PI;
    }

    private static double CircleIntersectionArea(double a, double b, double d)
    {
        if (d >= a + b) return 0;
        if (d <= Math.Abs(a - b)) return Math.PI * Math.Min(a, b) * Math.Min(a, b);
        double alpha = Math.Acos(Math.Clamp((d * d + a * a - b * b) / (2 * d * a), -1, 1));
        double beta = Math.Acos(Math.Clamp((d * d + b * b - a * a) / (2 * d * b), -1, 1));
        double radicand = Math.Max(0, (-d + a + b) * (d + a - b) * (d - a + b) * (d + a + b));
        return a * a * alpha + b * b * beta - .5 * Math.Sqrt(radicand);
    }
}
