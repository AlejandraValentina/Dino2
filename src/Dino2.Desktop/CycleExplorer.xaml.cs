using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Threading;
using Dino2.Core.FourStroke;
using Dino2.Core.TwoStroke;

namespace Dino2.Desktop;

public partial class CycleExplorer : UserControl
{
    private enum Metric { Pressure, Temperature, Flow, Mass, Heat, Area }
    private static readonly (string Text, double Factor)[] Speeds = [("¼×", .25), ("½×", .5), ("1×", 1), ("2×", 2), ("4×", 4)];
    private readonly Stopwatch clock = new();
    private readonly DispatcherTimer timer = new(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(33) };
    private CyclePresentation? cycle;
    private CyclePresentation? comparison;
    private Metric metric;
    private bool initialized;

    internal event Action<double, CycleReading?>? InspectionChanged;
    internal double Angle => AngleControl.Value;
    internal bool Playing => timer.IsEnabled;
    internal CyclePresentation? Model => cycle;

    public CycleExplorer()
    {
        InitializeComponent();
        foreach (var speed in Speeds) Speed.Items.Add(speed.Text);
        Speed.SelectedIndex = 2;
        Plot.ReferenceRequested += Seek;
        timer.Tick += (_, _) =>
        {
            double elapsed = Math.Min(.2, clock.Elapsed.TotalSeconds);
            clock.Restart();
            Seek((Angle + AngleControl.Maximum * elapsed / 4 * Speeds[Math.Max(0, Speed.SelectedIndex)].Factor) % AngleControl.Maximum);
        };
        IsVisibleChanged += (_, _) => { if (!IsVisible) Pause(); };
        Unloaded += (_, _) => Pause();
        initialized = true;
    }

    internal void BindRpm(ComboBox box)
    {
        Rpm.SetBinding(ItemsControl.ItemsSourceProperty, new Binding(nameof(ItemsControl.ItemsSource)) { Source = box });
        Rpm.SetBinding(System.Windows.Controls.Primitives.Selector.SelectedItemProperty,
            new Binding(nameof(Rpm.SelectedItem)) { Source = box, Mode = BindingMode.TwoWay });
    }

    internal void Show(CyclePresentation? value, int period, CyclePresentation? reference = null)
    {
        cycle = value;
        comparison = reference;
        AngleControl.Maximum = period;
        AngleControl.IsEnabled = Playback.IsEnabled = value is not null;
        if (value is null) Pause();
        SourceLabel.Text = value switch
        {
            null => "Parámetros inválidos o incompletos.",
            { Readings.Count: 0 } => $"Esquema cinemático · {value.Rpm} RPM de referencia. Simulá para inspeccionar los estados y caudales.",
            { Historical: true } => $"Traza histórica · {value.Rpm} RPM. Las lecturas usan la muestra guardada más próxima.",
            _ => $"Cinemática esquemática · último ciclo a {value.Rpm} RPM. Lecturas de la muestra más próxima. Mayús + clic para situar el cursor."
        };
        var trapped = new List<string>();
        if (value?.TrappedMassKg is double mass) trapped.Add($"Masa atrapada al cierre {mass * 1e6:F1} mg");
        if (value?.Filling is double filling) trapped.Add(value.Period == 360 ? $"Eficiencia de carga {filling:P1}" : $"Rendimiento volumétrico {filling:P1}");
        if (value?.ResidualFraction is double residual) trapped.Add(value.Period == 360 ? $"Residual atrapado {residual:P1}" : $"Residual al inicio de combustión {residual:P1}");
        TrappedReading.Text = string.Join(" · ", trapped);
        TrappedReading.Visibility = trapped.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        var spark = value?.Events.FirstOrDefault(item => item.Name == "Chispa");
        var burn = value?.Events.FirstOrDefault(item => item.Name == "Combustión");
        double advance = value?.Four?.Combustion.SparkAdvanceDeg ?? value?.Two?.Combustion.AdvanceDeg ?? 0;
        TimingReading.Text = spark is null || value is null ? "" :
            $"Avance {advance:F1}° · chispa {CyclePresentation.Wrap(spark.Start, period):F1}° · " +
            (burn is null ? "sin intervalo de combustión disponible." :
                $"inicio {CyclePresentation.Wrap(burn.Start, period):F1}° · duración {burn.Duration:F1}°.");
        TimingReading.Visibility = spark is null ? Visibility.Collapsed : Visibility.Visible;
        RenderMetric();
        RenderAngle();
    }

    internal void Seek(double angle) => AngleControl.Value = Math.Clamp(angle, 0, AngleControl.Maximum);

    internal void TogglePlayback()
    {
        if (Playing) { Pause(); return; }
        if (cycle is null) return;
        clock.Restart();
        timer.Start();
        Playback.Content = "Pausar";
    }

    private void Pause()
    {
        timer.Stop();
        clock.Reset();
        Playback.Content = "Reproducir";
    }

    private void PlaybackClick(object sender, RoutedEventArgs e) => TogglePlayback();
    private void AngleChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (initialized) RenderAngle();
    }

    private void RenderAngle()
    {
        AngleLabel.Text = $"{Angle:F1}° / {AngleControl.Maximum:F0}°";
        var sample = cycle?.Sample(Angle);
        Drawing.Show(cycle, Angle);
        if (sample is null) Readings.Text = "";
        else
        {
            Readings.Text = $"Muestra {sample.Angle:F1}° · cilindro {sample.Pressure / 1e5:F2} bar abs · " +
                $"{sample.Temperature:F0} K · masa {sample.Mass * 1e6:F1} mg · adm. {sample.IntakeFlow * 1000:F1} g/s · " +
                $"esc. saliente {sample.ExhaustFlow * 1000:F1} g/s";
            if (sample.CasePressure is double pk)
                Readings.Text += $" · cárter {pk / 1e5:F2} bar abs · transfer {sample.TransferFlow * 1000:F1} g/s";
            if (sample.ReedLift is double lift) Readings.Text += $" · alzada modal {lift * 1000:F2} mm";
        }
        Plot.SetReference(Angle);
        InspectionChanged?.Invoke(Angle, sample);
    }

    private void MetricClick(object sender, RoutedEventArgs e)
    {
        metric = Enum.Parse<Metric>((string)((Button)sender).Tag);
        RenderMetric();
    }

    internal void SelectMetric(string name)
    {
        metric = Enum.Parse<Metric>(name);
        RenderMetric();
    }

    private void RenderMetric()
    {
        var lines = new List<PlotLine>();
        var data = cycle?.Readings ?? [];
        void Series(string name, Brush color, Func<CycleReading, double?> get)
        {
            void Add(IReadOnlyList<CycleReading> source, bool isA)
            {
                var points = source.Select(s => (s.Angle, Value: get(s)))
                    .Select(s => new Point(s.Angle, s.Value ?? double.NaN)).ToArray();
                if (points.Any(point => double.IsFinite(point.Y)))
                    lines.Add(new PlotLine(isA ? "A · " + name : name, points, color, Dashed: isA));
            }
            if (comparison is { } a) Add(a.Readings, true);
            Add(data, false);
        }
        MetricNote.Text = "";
        switch (metric)
        {
            case Metric.Pressure:
                Plot.Caption = "Presión absoluta [bar]";
                Series("Cilindro", Brushes.SteelBlue, s => s.Pressure / 1e5);
                Series("Cárter", Brushes.DarkOrange, s => s.CasePressure / 1e5);
                break;
            case Metric.Temperature:
                Plot.Caption = "Temperatura del cilindro [K]";
                Series("Cilindro", Brushes.SteelBlue, s => s.Temperature);
                break;
            case Metric.Flow:
                Plot.Caption = "Caudal [g/s]";
                Series("Admisión entrante", Brushes.SteelBlue, s => s.IntakeFlow * 1000);
                if (cycle?.Period == 360) Series("Transfer hacia cilindro", Brushes.SeaGreen, s => s.TransferFlow * 1000);
                Series("Escape saliente", Brushes.DarkOrange, s => s.ExhaustFlow * 1000);
                MetricNote.Text = "El signo negativo indica inversión del flujo.";
                break;
            case Metric.Mass:
                Plot.Caption = "Masa del cilindro [mg]";
                Series("Total", Brushes.SteelBlue, s => s.Mass * 1e6);
                Series("Marcador de fresca", Brushes.SeaGreen, s => s.FreshMass * 1e6);
                MetricNote.Text = "La masa atrapada se evalúa al cierre; el marcador de fresca sigue la definición del modelo.";
                break;
            case Metric.Heat:
                Plot.Caption = cycle?.Period == 360 ? "Liberación química [J/°]" : "Calor liberado acumulado [J]";
                Series("Liberación", Brushes.OrangeRed, s => s.Heat);
                if (lines.Count == 0) MetricNote.Text = "Sin traza de liberación para este resultado.";
                break;
            case Metric.Area:
                Plot.Caption = "Área de paso [mm²]";
                AddAreas(lines);
                Series(cycle?.Period == 360 ? "Láminas · efectiva" : "Admisión · efectiva", Brushes.SteelBlue, s => s.IntakeArea * 1e6);
                Series("Transfer · efectiva", Brushes.SeaGreen, s => s.TransferArea * 1e6);
                if (cycle?.Two?.IndependentTransfers is { } paths)
                    for (int i = 0; i < paths.Paths.Count; i++)
                    {
                        int branch = i + 1;
                        Series($"Transfer {branch} cárter · efectiva", Brushes.MediumVioletRed,
                            s => s.TransferFaces?.FirstOrDefault(f => f.Branch == branch)?.CrankcaseEffectiveM2 * 1e6);
                        Series($"Transfer {branch} cilindro · efectiva", Brushes.SeaGreen,
                            s => s.TransferFaces?.FirstOrDefault(f => f.Branch == branch)?.CylinderEffectiveM2 * 1e6);
                    }
                Series("Escape · efectiva", Brushes.DarkOrange, s => s.ExhaustArea * 1e6);
                break;
        }
        Plot.SetLines(lines);
    }

    private void AddAreas(List<PlotLine> lines)
    {
        if (cycle is null) return;
        double[] angles = Enumerable.Range(0, cycle.Period + 1).Select(i => (double)i).ToArray();
        void Geometric(string name, Brush color, Func<double, double> area)
        {
            Point[] points = angles.Select(a => new Point(a, area(a) * 1e6)).ToArray();
            lines.Add(new(name + " · geométrica", points, color, Dashed: true));
        }
        if (cycle.Four is { } four)
        {
            void Valve(string name, Brush color, PoppetValve valve) =>
                Geometric(name, color, a => ValveFlow.GeometricArea(valve, a));
            Valve("Admisión", Brushes.SteelBlue, four.IntakeValve);
            Valve("Escape", Brushes.DarkOrange, four.ExhaustValve);
        }
        else if (cycle.Two is { } two)
        {
            Geometric("Escape", Brushes.DarkOrange, a => two.Exhaust.GeometricArea(TwoStrokeGeometry.Travel(two.Geometry, a)));
            if (two.IndependentTransfers is { } transfers)
            {
                for (int i = 0; i < transfers.Paths.Count; i++)
                {
                    var path = transfers.Paths[i];
                    Geometric($"Transfer {i + 1} · cara cárter", Brushes.MediumVioletRed,
                        a => path.AreaFraction * (path.CrankcaseFace ?? two.Transfer)
                            .GeometricArea(TwoStrokeGeometry.Travel(two.Geometry, a + path.CrankcasePhaseDeg)));
                    Geometric($"Transfer {i + 1} · cara cilindro", Brushes.SeaGreen,
                        a => path.AreaFraction * (path.CylinderFace ?? two.Transfer)
                            .GeometricArea(TwoStrokeGeometry.Travel(two.Geometry, a + path.CylinderPhaseDeg)));
                }
            }
            else Geometric("Transfer", Brushes.SeaGreen, a => two.Transfer.GeometricArea(TwoStrokeGeometry.Travel(two.Geometry, a)));
        }
        MetricNote.Text = "Geometría calculada a partir de la abertura. Área efectiva cuando la traza contiene el estado de la interfaz; los huecos indican falta de muestra.";
    }
}
