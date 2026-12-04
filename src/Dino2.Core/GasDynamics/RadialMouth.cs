namespace Dino2.Core.GasDynamics;

/// <summary>Quasi-spherical exterior for an unflanged circular mouth. Radii are relative to the pipe.</summary>
public sealed record RadialMouthOptions(int Cells = 12, double FarRadiusRatio = 8, double EndCorrectionRatio = .6133,
    bool MatchMonopole = false, bool SecondOrder = true)
{
    internal void Validate()
    {
        if (Cells is < 8 or > 128 || !(FarRadiusRatio is >= 4 and <= 64) ||
            !(EndCorrectionRatio is >= .5 and <= 1))
            throw new ArgumentException("Boca radial: 8–128 celdas, radio exterior 4–64 y corrección 0,5–1 radios de tubo.");
    }
}

// The plane at the duct has area πa². The spherical exterior starts at r=a/2
// so its area is the same. An inertive collar bridges a/2 and the prescribed
// low-frequency inertance length. The collar is part of the FV inventory.
internal sealed class RadialMouth
{
    private readonly DuctMesh mesh;
    private readonly GasEquation equation;
    internal int Size => mesh.Size;
    internal int Cells => mesh.Cells;
    internal double Volume(int cell) => mesh.Volume(cell);

    internal RadialMouth(GasEquation equation, double area, RadialMouthOptions options)
    {
        this.equation = equation;
        double radius = Math.Sqrt(area / Math.PI);
        double sphereEnd = options.FarRadiusRatio * radius;
        double sphereStart = options.MatchMonopole ? .5 * radius :
            2 * options.EndCorrectionRatio * radius / (1 + Math.Sqrt(1 - 4 * options.EndCorrectionRatio / options.FarRadiusRatio));
        double solidAngle = area / (sphereStart * sphereStart);
        double collar = (options.EndCorrectionRatio - .5 + .25 / options.FarRadiusRatio) * radius;
        int collarCells = options.MatchMonopole ? Math.Max(1, options.Cells / 12) : 0;
        int radialCells = options.Cells - collarCells;
        var areas = new double[options.Cells + 1];
        var volumes = new double[options.Cells];
        var leftLengths = new double[options.Cells];
        var rightLengths = new double[options.Cells];
        double Radius(int i) => sphereEnd * Math.Pow(sphereStart / sphereEnd, (double)i / radialCells);
        areas[0] = solidAngle * sphereEnd * sphereEnd;
        for (int i = 0; i < radialCells; i++)
        {
            double outer = Radius(i), inner = Radius(i + 1);
            areas[i + 1] = solidAngle * inner * inner;
            double width = outer - inner, midArea = solidAngle * Math.Pow((outer + inner) / 2, 2);
            double weights = areas[i] + 4 * midArea + areas[i + 1];
            volumes[i] = width * weights / 6;
            leftLengths[i] = width * (2 * midArea + areas[i + 1]) / weights;
            rightLengths[i] = width - leftLengths[i];
        }
        areas[radialCells] = area;
        for (int i = radialCells; i < volumes.Length; i++)
        {
            areas[i + 1] = area;
            volumes[i] = area * collar / collarCells;
            leftLengths[i] = rightLengths[i] = collar / (2 * collarCells);
        }
        mesh = new(equation, areas, volumes, leftLengths, rightLengths, options.SecondOrder);
    }

    internal double Rates(ReadOnlySpan<double> values, Span<double> rates,
        ReadOnlySpan<double> pipe, GasState pipeState, ReadOnlySpan<double> ambient, GasState ambientState,
        Span<double> farFlux, Span<double> interfaceFlux, out double support)
    {
        // Fluxes point from the far field toward the engine, including during
        // discharge. At the physical plane the same conservative flux enters
        // one mesh and leaves the other. The remote plane uses a matched load.
        mesh.Prepare(values);
        Span<double> face = stackalloc double[equation.Size];
        var near = mesh.BoundaryState(values, true, face);
        equation.Flux(face, near, pipe, pipeState, interfaceFlux);
        var far = mesh.BoundaryState(values, false, face);
        equation.Flux(ambient, ambientState, face, far, farFlux);
        for (int i = 0; i < equation.Size; i++)
        {
            farFlux[i] *= mesh.ReservoirArea;
            interfaceFlux[i] *= mesh.ValveArea;
        }
        return mesh.Rates(values, rates, farFlux, interfaceFlux, out support);
    }
}
