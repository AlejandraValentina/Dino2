using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Dino2.Desktop.Tests;

/// <summary>Escalas de gráficos, validación de campos en vivo y selector de modelo dividido.</summary>
internal static class UiPolishSmoke
{
    internal static void Run(string? outputDirectory = null)
    {
        var results = new List<string>();
        void Check(bool pass, string label)
        {
            if (!pass) throw new Exception(label);
            Console.WriteLine("PASS ui " + label);
            results.Add("PASS ui " + label);
        }
        void Info(string text)
        {
            Console.WriteLine(text);
            results.Add(text);
        }

        Check(ScientificPlot.NiceStep(19.228, 5) == 5 && ScientificPlot.NiceStep(4000, 5) == 1000 &&
              Math.Abs(ScientificPlot.NiceStep(0.0042, 4) - 0.001) < 1e-15 && ScientificPlot.NiceStep(720, 8) == 100,
            "los pasos de marca son 1, 2 o 5 por potencia de diez");
        Check(ScientificPlot.Ticks(-0.3, 1.05, 0.5).SequenceEqual([0, 0.5, 1]) &&
              ScientificPlot.Ticks(2000, 6000, 1000).SequenceEqual([2000, 3000, 4000, 5000, 6000]),
            "las marcas caen en múltiplos del paso dentro de la vista");
        Check(ScientificPlot.TickLabel(2.5, 0.5) == 2.5.ToString("F1", CultureInfo.CurrentCulture) &&
              ScientificPlot.TickLabel(3000, 1000) == "3000",
            "las etiquetas usan los decimales del paso y no agregan separadores de miles");

        // UX-03: escalado (ComputeFit puro) y rendimiento del cursor (Nearest ordenado).
        var normal = new Rect(0, 0, 1920, 1040);
        Check(DesktopLayout.ComputeFit(new Size(1100, 720), new Size(810, 520), normal) == new Size(1100, 720),
            "ComputeFit no modifica una ventana que ya cabe en el área útil");
        var fitted = DesktopLayout.ComputeFit(new Size(1100, 720), new Size(810, 520), new Rect(0, 0, 533, 400));
        Check(fitted.Width > 0 && fitted.Height > 0 && fitted.Width <= 513 && fitted.Height <= 380,
            "ComputeFit no supera el área útil menos 20 aunque quede bajo el mínimo nominal");
        Check(DesktopLayout.ComputeFit(new Size(1100, 720), new Size(810, 520), new Rect(0, 0, 830, 540)) == new Size(810, 520),
            "ComputeFit con área útil igual al mínimo más 20 devuelve el mínimo");
        Check(DesktopLayout.ComputeFit(new Size(1100, 720), new Size(810, 520), new Rect(10, 30, 1920, 1040)) == new Size(1100, 720),
            "ComputeFit ignora el origen del área útil (barra de tareas a la izquierda o arriba)");
        Check(DesktopLayout.ComputeFit(new Size(1100, 720), new Size(810, 520), new Rect(0, 0, 10, 10)) == new Size(0, 0),
            "ComputeFit nunca devuelve un tamaño negativo");

        var sweep = Enumerable.Range(0, 200).Select(i => new Point(i * 10.0, Math.Sin(i / 7.0) * 5)).ToArray();
        var rng = new Random(7);
        var extent = new Rect(0, -5, 1990, 10);
        bool same = true;
        for (int i = 0; i < 50; i++)
        {
            var location = new Point(rng.Next(0, 2000), rng.Next(-5, 5));
            if (ScientificPlot.Nearest(sweep, location, extent) != ScientificPlot.Nearest(sweep, location, extent, true))
                same = false;
        }
        Check(same, "Nearest ordenado coincide con el barrido lineal en lecturas deterministas");
        // Regresión UX-03 ronda 2: barrido determinista de toda la vista. El punto medio buggy
        // (lo + hi/2) enganchaba el hilo con lecturas intermedias (bucle infinito) o salía de rango.
        bool sameSweep = true;
        for (double x = -100; x <= 2100; x += 7)
        {
            var location = new Point(x, Math.Sin(x) * 5);
            if (ScientificPlot.Nearest(sweep, location, extent) != ScientificPlot.Nearest(sweep, location, extent, true))
                sameSweep = false;
        }
        Check(sameSweep, "Nearest ordenado coincide con el barrido lineal en un barrido determinista de toda la vista");
        Check(ScientificPlot.IsMonotonicX(sweep) && !ScientificPlot.IsMonotonicX([new(1, 0), new(0, 0)]),
            "IsMonotonicX acepta X creciente y rechaza X decreciente");
        Check(ScientificPlot.IsMonotonicX([new(1, 0), new(double.NaN, 1), new(2, 0)]),
            "IsMonotonicX tolera huecos NaN");

        // UX-03 ronda 3 (F3): ApplyFit rebaja el mínimo nominal solo mientras el área útil es menor
        // y lo restaura cuando el área útil lo permite (no se pierde la restricción de tamaño mínimo).
        var layoutWindow = new Window { Width = 1100, Height = 720, MinWidth = 810, MinHeight = 520 };
        DesktopLayout.ApplyFit(layoutWindow, new Rect(0, 0, 533, 400));
        Check(layoutWindow.MinWidth == 513 && layoutWindow.MinHeight == 380 &&
              layoutWindow.Width == 513 && layoutWindow.Height == 380,
            "ApplyFit rebaja los mínimos al tamaño resultante cuando el área útil es menor que el nominal");
        DesktopLayout.ApplyFit(layoutWindow, new Rect(0, 0, 1920, 1040));
        Check(layoutWindow.MinWidth == 810 && layoutWindow.MinHeight == 520 &&
              layoutWindow.Width == 810 && layoutWindow.Height == 520,
            "ApplyFit restaura el mínimo nominal cuando el área útil lo permite");

        // UX-03 ronda 3 (F3): BuildPath diezma a extremos por columna y conserva los extremos de tramo.
        // Se comprueba sobre BuildPathPoints (figuras de puntos) para no inspeccionar la geometría congelada.
        static bool FinitePoint(Point p) => double.IsFinite(p.X) && double.IsFinite(p.Y);
        Point Identity(Point p) => p;

        var dense = Enumerable.Range(0, 4000).Select(i => new Point(i * 0.1, (i * 7) % 10)).ToArray();
        var denseArea = new Rect(0, 0, 400, 200);
        var denseFigures = ScientificPlot.BuildPathPoints(new PlotLine("D", dense, Brushes.SteelBlue), Identity, denseArea, true);
        Check(denseFigures.Count == 1 && denseFigures[0].Count == 1200,
            "BuildPath diezma la línea densa monótona a 3 puntos por columna (1200 en una figura)");
        Check(denseFigures[0][0] == dense[0] && denseFigures[0][^1] == dense[^1],
            "BuildPath conserva el primer y el último punto de la línea al diezmar");

        // Huecos NaN: cada tramo es una figura propia y se conservan sus extremos; no se emite ningún NaN.
        var gapped = Enumerable.Range(0, 4000)
            .Select(i => i % 500 == 249 ? new Point(double.NaN, double.NaN) : new Point(i * 0.1, (i * 7) % 10)).ToArray();
        var gappedFigures = ScientificPlot.BuildPathPoints(new PlotLine("G", gapped, Brushes.SteelBlue), Identity, denseArea, true);
        var starts = new List<int>(); var ends = new List<int>();
        int runStart = -1;
        for (int i = 0; i < gapped.Length; i++)
        {
            if (FinitePoint(gapped[i])) { if (runStart < 0) runStart = i; }
            else if (runStart >= 0) { ends.Add(i - 1); runStart = -1; }
        }
        if (runStart >= 0) ends.Add(gapped.Length - 1);
        for (int i = 0; i < gapped.Length; i++)
            if (FinitePoint(gapped[i]) && (i == 0 || !FinitePoint(gapped[i - 1]))) starts.Add(i);
        Check(gappedFigures.Count == 9 && starts.Count == 9 && ends.Count == 9,
            "BuildPath abre una figura por tramo cuando hay huecos NaN");
        bool tramoExtremos = true;
        for (int t = 0; t < gappedFigures.Count; t++)
            if (gappedFigures[t][0] != gapped[starts[t]] || gappedFigures[t][^1] != gapped[ends[t]]) tramoExtremos = false;
        Check(tramoExtremos && gappedFigures.All(f => f.All(FinitePoint)),
            "BuildPath conserva los extremos de cada tramo NaN y no emite puntos NaN");

        // Línea no monótona (p–V): sin diezmar, se dibuja completa.
        var loop = Enumerable.Range(0, 120).Select(i => new Point(100 * Math.Cos(i / 10.0), 50 * Math.Sin(i / 10.0))).ToArray();
        var loopFigures = ScientificPlot.BuildPathPoints(new PlotLine("PV", loop, Brushes.SteelBlue), Identity, new Rect(-150, -100, 300, 200), false);
        Check(loopFigures.Count == 1 && loopFigures[0].Count == 120,
            "BuildPath dibuja completa la línea no monótona (p–V) sin diezmar");

        // UX-03 ronda 3 (F3): Nearest ordenado con huecos NaN coincide con el barrido lineal.
        var gappedView = new Rect(0, -5, 400, 10);
        bool gappedSame = true;
        for (double x = -10; x <= 410; x += 3)
        {
            var location = new Point(x, 0);
            if (ScientificPlot.Nearest(gapped, location, gappedView) != ScientificPlot.Nearest(gapped, location, gappedView, true))
                gappedSame = false;
        }
        Check(gappedSame, "Nearest ordenado coincide con el barrido lineal en una curva con huecos NaN");

        // UX-03 ronda 3 (F3): el fallback no monótono (monotonicX:false) equivale a la sobrecarga de referencia.
        var loopView = new Rect(-150, -100, 300, 200);
        bool loopSame = true;
        var loopRng = new Random(11);
        for (int i = 0; i < 60; i++)
        {
            var location = new Point(loopRng.Next(-150, 150), loopRng.Next(-100, 100));
            if (ScientificPlot.Nearest(loop, location, loopView) != ScientificPlot.Nearest(loop, location, loopView, false))
                loopSame = false;
        }
        Check(loopSame, "El fallback no monótono de Nearest equivale a la sobrecarga de referencia (barrido lineal)");

        // UX-03 ronda 3 (F2): medición determinista de hover (Nearest) y geometría (BuildPath).
        static double MedianMs(int repeats, Action action)
        {
            var times = new List<double>();
            for (int r = 0; r < repeats; r++)
            {
                var sw = System.Diagnostics.Stopwatch.StartNew();
                action();
                sw.Stop();
                times.Add(sw.Elapsed.TotalMilliseconds);
            }
            times.Sort();
            return times[repeats / 2];
        }

        var dense20k = Enumerable.Range(0, 20000).Select(i => new Point(i * 0.5, Math.Sin(i / 200.0) * 5)).ToArray();
        var dense20kView = new Rect(0, -5, 10000, 10);
        var probeRng = new Random(11);
        var probes = Enumerable.Range(0, 200).Select(_ => new Point(probeRng.Next(0, 10000), probeRng.Next(-5, 5))).ToArray();
        double sortedMs = MedianMs(5, () => { foreach (var p in probes) ScientificPlot.Nearest(dense20k, p, dense20kView, true); });
        double linearMs = MedianMs(5, () => { foreach (var p in probes) ScientificPlot.Nearest(dense20k, p, dense20kView, false); });
        Info($"rendimiento hover 20.000 puntos / 200 lecturas: ordenado {sortedMs:F3} ms, lineal {linearMs:F3} ms (mediana de 5)");

        var denseGeomArea = new Rect(0, 0, 1000, 200);
        double decimatedMs = MedianMs(5, () => ScientificPlot.BuildPath(new PlotLine("D", dense20k, Brushes.SteelBlue), Identity, denseGeomArea, true));
        double fullMs = MedianMs(5, () => ScientificPlot.BuildPath(new PlotLine("D", dense20k, Brushes.SteelBlue), Identity, denseGeomArea, false));
        Info($"rendimiento geometría 20.000 puntos: diezmar {decimatedMs:F3} ms, completo {fullMs:F3} ms (mediana de 5)");

        var plot = new ScientificPlot { Caption = "Potencia [kW]" };
        plot.SetLines([new("A", [new(2000, 7.1), new(4000, 19.228)], Brushes.SteelBlue)]);
        double top = plot.View.Bottom, step = ScientificPlot.NiceStep(top, 5);
        Check(plot.View.Y == 0 && Math.Abs(top / step - Math.Round(top / step)) < 1e-9 && top >= 19.228,
            "el eje vertical empieza en cero y termina en un valor redondo");

        var window = new FourStrokeWindow(() => true) { Width = 1100, Height = 720 };
        try
        {
            window.Show();
            TextBox Field(string key) => (TextBox)window.FindName("Field_" + key);
            var bore = Field("Bore");
            bore.Text = "8o";
            Check(FieldValidation.GetIsInvalid(bore) && FieldValidation.GetMessage(bore) == FieldValidation.NotANumber,
                "un número mal escrito se marca al escribirlo");
            bore.Text = "80,5";
            Check(!FieldValidation.GetIsInvalid(bore), "la coma decimal se acepta y limpia la marca");
            Field("RpmStart").Text = "1000.5";
            Check(FieldValidation.GetMessage(Field("RpmStart")) == FieldValidation.NotAnInteger, "las RPM exigen enteros");
            Field("RpmStart").Text = "2000";
            var duct = Field("IntakeDuctLength");
            window.PhysicsModelIndex = 0;
            duct.Text = "x";
            Check(!duct.IsEnabled && !FieldValidation.GetIsInvalid(duct), "un campo deshabilitado no se marca");
            duct.Text = "450";
            Check(!FieldValidation.Invalid(window).Any(), "sin campos inválidos tras corregir");

            var burn = (ComboBox)window.FindName("BurnLawChoice");
            for (int model = 0; model <= 8; model++)
            {
                window.PhysicsModelIndex = model;
                Check(window.PhysicsModelIndex == model && burn.IsEnabled == (model != 0),
                    $"el selector dividido representa el modelo {model}");
            }
        }
        finally { window.Close(); }

        if (outputDirectory is string directory)
        {
            Directory.CreateDirectory(directory);
            File.WriteAllLines(Path.Combine(directory, "ux-03-evidence.txt"), results);
        }
    }
}
