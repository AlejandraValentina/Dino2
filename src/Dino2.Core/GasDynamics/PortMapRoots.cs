using Dino2.Core.FourStroke;

namespace Dino2.Core.GasDynamics;

internal static partial class PortBoundary
{
    private readonly record struct MapSample(double Area, double Residual, double Ratio, bool Feeding)
    {
        internal bool Valid => double.IsFinite(Residual);
    }

    private readonly record struct MapBracket(MapSample Low, MapSample High);

    private ref struct MapPortQuery(GasEquation gas, double totalArea, double referenceArea,
        double opening, string model, DischargeMap? forwardMap, DischargeMap? reverseMap, bool reservoirToPipeIsForward,
        ReadOnlySpan<double> chamber, GasState reservoir, ReadOnlySpan<double> edge, GasState pipe, Span<double> flux)
    {
        private readonly ReadOnlySpan<double> chamberValues = chamber;
        private readonly ReadOnlySpan<double> edgeValues = edge;
        private readonly Span<double> trialFlux = flux;
        internal int InvalidSamples { get; private set; }

        internal MapSample Evaluate(double area)
        {
            try
            {
                double residual = MapResidual(gas, totalArea, area, referenceArea, opening, model, forwardMap,
                    reverseMap, reservoirToPipeIsForward, chamberValues, reservoir, edgeValues, pipe, trialFlux,
                    out var trace, out _);
                if (trace is { } state && double.IsFinite(residual))
                {
                    double ratio = state.FlowFromReservoir ? state.MixedPressurePa / reservoir.Pressure :
                        reservoir.Pressure / Stagnation(pipe).Pressure;
                    return new(area, residual, Math.Min(1, ratio), state.FlowFromReservoir);
                }
            }
            catch (Exception ex) when (ex is NumericalStateException or ModelDomainException)
            { InvalidSamples++; }
            return new(area, double.NaN, double.NaN, false);
        }

        internal ReadOnlySpan<double> Knots(bool feeding) =>
            SelectMap(forwardMap, reverseMap, feeding == reservoirToPipeIsForward).PressureRatios;
    }

    private struct MapRootScan
    {
        internal MapBracket Bracket;
        internal int Roots;
        internal bool Unresolved;
        internal double Minimum, Maximum;
        private MapSample previous;
        private bool hasPrevious;

        internal void Add(MapSample sample)
        {
            if (sample.Valid)
            {
                Minimum = Math.Min(Minimum, sample.Residual);
                Maximum = Math.Max(Maximum, sample.Residual);
                if (sample.Residual == 0) Register(new(sample, sample));
                else if (hasPrevious && previous.Valid)
                {
                    if (previous.Feeding != sample.Feeding) Unresolved = true;
                    else if (previous.Residual != 0 && Math.Sign(previous.Residual) != Math.Sign(sample.Residual))
                        Register(new(previous, sample));
                }
            }
            previous = sample;
            hasPrevious = true;
        }

        private void Register(MapBracket bracket)
        {
            if (Roots == 0) Bracket = bracket;
            Roots++;
        }
    }

    private static int ScanMapRoots(ref MapPortQuery query, double maxArea, out MapBracket bracket,
        out double minimum, out double maximum, out bool unresolved)
    {
        Span<double> areas = stackalloc double[32];
        for (int i = 0; i < 16; i++) areas[i] = maxArea * Math.Pow(10, -10 + 10.0 * i / 15);
        for (int i = 0; i < 16; i++) areas[16 + i] = maxArea * (i + 1) / 16;
        areas.Sort();
        var samples = new List<MapSample>(areas.Length);
        foreach (double area in areas)
        {
            if (samples.Count > 0 && samples[^1].Area == area) continue;
            var right = query.Evaluate(area);
            if (samples.Count > 0)
            {
                var left = samples[^1];
                if (left.Valid && right.Valid && left.Feeding == right.Feeding)
                {
                    var knots = query.Knots(left.Feeding);
                    bool increasing = right.Ratio > left.Ratio;
                    for (int i = 0; i < knots.Length; i++)
                    {
                        double knot = knots[increasing ? i : knots.Length - 1 - i];
                        if (knot > Math.Min(left.Ratio, right.Ratio) && knot < Math.Max(left.Ratio, right.Ratio))
                            samples.Add(FindPressureKnot(ref query, left, right, knot));
                    }
                }
            }
            samples.Add(right);
        }

        var scan = new MapRootScan { Minimum = double.PositiveInfinity, Maximum = double.NegativeInfinity };
        List<MapSample>? extrema = null;
        for (int i = 0; i < samples.Count; i++)
        {
            var center = samples[i];
            if (i > 0 && i + 1 < samples.Count)
            {
                var left = samples[i - 1];
                var right = samples[i + 1];
                if (left.Valid && center.Valid && right.Valid &&
                    left.Feeding == center.Feeding && center.Feeding == right.Feeding &&
                    Math.Sign(left.Residual) == Math.Sign(right.Residual))
                {
                    double sign = Math.Sign(left.Residual);
                    if (sign * center.Residual < Math.Min(sign * left.Residual, sign * right.Residual))
                    {
                        var extremum = FindExtremum(ref query, left, center, right, sign);
                        if (!extremum.Valid || Math.Abs(extremum.Residual) <= 1e-10) scan.Unresolved = true;
                        else if (extremum.Area != center.Area && Math.Sign(extremum.Residual) != Math.Sign(center.Residual))
                            (extrema ??= []).Add(extremum);
                    }
                }
            }
        }
        if (extrema is not null)
        {
            samples.AddRange(extrema);
            samples.Sort((a, b) => a.Area.CompareTo(b.Area));
        }
        foreach (var sample in samples) scan.Add(sample);

        bracket = scan.Bracket;
        minimum = scan.Minimum;
        maximum = scan.Maximum;
        unresolved = scan.Unresolved;
        return scan.Roots;
    }

    private static MapSample FindPressureKnot(ref MapPortQuery query, MapSample lo, MapSample hi, double knot)
    {
        bool increasing = lo.Ratio < hi.Ratio;
        var middle = lo;
        for (int i = 0; i < 48; i++)
        {
            double area = (lo.Area + hi.Area) * .5;
            if (area == lo.Area || area == hi.Area) break;
            middle = query.Evaluate(area);
            if (!middle.Valid || middle.Feeding != lo.Feeding || middle.Ratio == knot) break;
            if ((middle.Ratio < knot) == increasing) lo = middle;
            else hi = middle;
        }
        return middle;
    }

    private static MapSample FindExtremum(ref MapPortQuery query, MapSample lo, MapSample center, MapSample hi, double sign)
    {
        // The pressure-knot samples seed the search on both adjacent grid cells.
        // Ternary refinement is used only where the coarse scan found a turn.
        for (int i = 0; i < 24; i++)
        {
            double third = (hi.Area - lo.Area) / 3;
            var a = query.Evaluate(lo.Area + third);
            var b = query.Evaluate(hi.Area - third);
            if (!a.Valid || a.Feeding != center.Feeding) return a with { Residual = double.NaN };
            if (!b.Valid || b.Feeding != center.Feeding) return b with { Residual = double.NaN };
            if (sign * a.Residual < sign * center.Residual) center = a;
            if (sign * b.Residual < sign * center.Residual) center = b;
            if (sign * a.Residual <= sign * b.Residual) hi = b;
            else lo = a;
        }
        return center;
    }
}
