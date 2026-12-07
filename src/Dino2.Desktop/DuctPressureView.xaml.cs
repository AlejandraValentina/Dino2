using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Dino2.Core.GasDynamics;
using Dino2.Storage;
using System.Text.Json;
using Microsoft.Win32;

namespace Dino2.Desktop;

public partial class DuctPressureView : UserControl
{
    private IReadOnlyList<DuctPressureFrame> frames = [];
    private (double Angle, float[] Values)[] shown = [];
    private int period;
    private IReadOnlyList<CycleEvent> cycleEvents = [];
    private double step, angle;
    private int selectedFrame = -1;
    private bool updatingSides;
    private Func<PressureFieldData>? archiveFactory;
    private PressureFieldData? loadedArchive;
    private string unavailable = "";
    internal event Action<double>? AngleRequested;
    internal int FrameCount => shown.Length;

    public DuctPressureView()
    {
        InitializeComponent();
        Map.AngleRequested += a => AngleRequested?.Invoke(a);
        IsVisibleChanged += (_, _) => { if (IsVisible) Seek(angle); };
        Side.SelectedIndex = 0;
    }

    internal void BindRpm(ComboBox box)
    {
        Rpm.SetBinding(ItemsControl.ItemsSourceProperty, new Binding(nameof(ItemsControl.ItemsSource)) { Source = box });
        Rpm.SetBinding(Selector.SelectedItemProperty, new Binding(nameof(Selector.SelectedItem)) { Source = box, Mode = BindingMode.TwoWay });
    }

    internal void Show(IReadOnlyList<DuctPressureFrame>? data, int cyclePeriod, string missingReason,
        Func<PressureFieldData>? createArchive = null, IReadOnlyList<CycleEvent>? events = null)
    {
        archiveFactory = data is { Count: > 0 } ? createArchive : null;
        ArchiveButton.IsEnabled = archiveFactory is not null;
        period = cyclePeriod;
        unavailable = missingReason;
        bool sameEvents = ReferenceEquals(cycleEvents, events) || events is not null && cycleEvents.SequenceEqual(events);
        cycleEvents = events ?? [];
        if (ReferenceEquals(frames, data) && sameEvents) return;
        frames = data ?? [];
        int old = Side.SelectedIndex;
        updatingSides = true;
        try
        {
            while (Side.Items.Count > 2) Side.Items.RemoveAt(Side.Items.Count - 1);
            foreach (var branch in frames.FirstOrDefault()?.Transfers ?? [])
                Side.Items.Add(new ComboBoxItem { Content = $"Transfer {branch.Branch}" });
            Side.SelectedIndex = old >= 0 && old < Side.Items.Count ? old : 0;
        }
        finally { updatingSides = false; }
        RenderSide();
    }

    private void SideChanged(object sender, SelectionChangedEventArgs e)
    {
        if (Map is not null && !updatingSides) RenderSide();
    }

    private void RenderSide()
    {
        bool exhaust = Side.SelectedIndex == 0;
        int branch = Side.SelectedIndex - 2;
        float[] Values(DuctPressureFrame f) => branch >= 0
            ? f.Transfers![branch].PressurePa : exhaust ? f.ExhaustPa : f.IntakePa;
        shown = frames.Select(f => (Angle: period == 360 ? CyclePresentation.Wrap(f.AngleDeg, period) : f.AngleDeg,
                Values: Values(f)))
            .OrderBy(f => f.Angle).DistinctBy(f => f.Angle).ToArray();
        step = frames.Count == 0 ? 0 : branch >= 0 ? frames[0].Transfers![branch].StepM
            : exhaust ? frames[0].ExhaustStepM : frames[0].IntakeStepM;
        Map.Visibility = Profile.Visibility = shown.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        ExportCsvButton.IsEnabled = ExportPngButton.IsEnabled = shown.Length > 0;
        Notice.Text = shown.Length == 0 ? unavailable :
            (loadedArchive is { } saved ? $"Archivo · {saved.Rpm} RPM · ciclo de {saved.PeriodDeg}° · {saved.Provenance?.NumericalRevision ?? saved.Model}. " : "") +
            (branch >= 0 ? $"Transfer {branch + 1}: desde el cárter hacia el cilindro."
                : exhaust ? "Escape: desde el motor hacia la salida." : "Admisión: desde el depósito hacia el motor.") +
            " Presión absoluta en centros de celda del último ciclo. Clic en el mapa para sincronizar el ángulo.";
        string eventName = branch >= 0 ? $"Transfer {branch + 1}" : exhaust ? "Escape" : "Admisión";
        Map.SetEvents(cycleEvents.Where(item => item.Name == eventName).ToArray());
        Map.Show(shown, step, period);
        selectedFrame = -1;
        Seek(angle);
    }

    internal void Seek(double at)
    {
        angle = at;
        Map.Seek(at);
        if (!IsVisible) return;
        if (shown.Length == 0) { Profile.SetLines([]); return; }
        int index = DuctPressureMap.Nearest(shown, at, period);
        if (period == 720 && at <= 0) index = 0;
        if (period == 720 && at >= period) index = shown.Length - 1;
        if (index == selectedFrame) return;
        selectedFrame = index;
        var sample = shown[index];
        Profile.Caption = $"Perfil a {sample.Angle:F1}° [bar abs]";
        Profile.SetLines([new("Centros de celda", sample.Values.Select((p, i) => new Point((i + .5) * step, p / 1e5)).ToArray(), Brushes.SteelBlue)]);
    }

    internal void ExportCsv(string path)
    {
        using var writer = new StreamWriter(path, false, new System.Text.UTF8Encoding(true));
        writer.WriteLine("rpm,angulo_deg,tiempo_desde_PMS_ms,celda,centro_m,presion_Pa,conducto");
        string duct = Side.SelectedIndex switch { 0 => "exhaust", 1 => "intake", _ => $"transfer_{Side.SelectedIndex - 1}" };
        int? rpm = loadedArchive?.Rpm ?? Rpm.SelectedItem as int?;
        foreach (var (sampleAngle, values) in shown)
            for (int i = 0; i < values.Length; i++)
                writer.WriteLine(FormattableString.Invariant($"{rpm},{sampleAngle:R},{(rpm is > 0 ? sampleAngle * 1000 / (6 * rpm.Value) : (double?)null):R},{i + 1},{(i + .5) * step:R},{values[i]:R},{duct}"));
    }

    internal void ExportArchive(string path) => PressureFieldFiles.Save(path,
        archiveFactory?.Invoke() ?? throw new InvalidOperationException("No pressure field recorded."));

    private void ArchiveClick(object sender, RoutedEventArgs e)
    {
        var owner = Window.GetWindow(this);
        var dialog = new SaveFileDialog
        {
            Filter = "Campo de presión Dino2 (*.pressure.json)|*.pressure.json",
            FileName = "campo-1d.pressure.json"
        };
        if (dialog.ShowDialog(owner) != true) return;
        try { ExportArchive(dialog.FileName); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException or JsonException)
        { MessageBox.Show(owner, error.Message, "No se pudo guardar el campo", MessageBoxButton.OK, MessageBoxImage.Warning); }
    }

    internal void ShowArchive(PressureFieldData archive)
    {
        loadedArchive = archive;
        Rpm.ItemsSource = new[] { archive.Rpm };
        Rpm.SelectedIndex = 0;
        OpenArchiveButton.Visibility = Visibility.Collapsed;
        AngleRequested += Seek;
        Show(archive.Frames, archive.PeriodDeg, "", () => archive);
    }

    private void OpenArchiveClick(object sender, RoutedEventArgs e)
    {
        var owner = Window.GetWindow(this);
        var dialog = new OpenFileDialog { Filter = "Campo de presión Dino2 (*.pressure.json)|*.pressure.json" };
        if (dialog.ShowDialog(owner) != true) return;
        try
        {
            var archive = PressureFieldFiles.Load(dialog.FileName);
            var view = new DuctPressureView();
            view.ShowArchive(archive);
            new Window
            {
                Owner = owner, Title = $"Campo 1D guardado · {Path.GetFileName(dialog.FileName)}",
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Width = 850, Height = 680, MinWidth = 520, MinHeight = 420, Content = view
            }.Show();
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException or JsonException)
        {
            MessageBox.Show(owner, error.Message, "No se pudo abrir el campo", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void CsvClick(object sender, RoutedEventArgs e) => Save(csv: true);
    private void PngClick(object sender, RoutedEventArgs e) => Save(csv: false);

    private void Save(bool csv)
    {
        var owner = Window.GetWindow(this);
        var dialog = new SaveFileDialog
        {
            Filter = csv ? "Datos CSV (*.csv)|*.csv" : "Imagen PNG (*.png)|*.png",
            FileName = $"presion-{(Side.SelectedIndex < 2 ? (Side.SelectedIndex == 0 ? "escape" : "admision") : $"transfer-{Side.SelectedIndex - 1}")}.{(csv ? "csv" : "png")}"
        };
        if (dialog.ShowDialog(owner) != true) return;
        try
        {
            if (csv) ExportCsv(dialog.FileName);
            else
            {
                var dpi = VisualTreeHelper.GetDpi(Map);
                var bitmap = new RenderTargetBitmap((int)Math.Ceiling(Map.ActualWidth * dpi.DpiScaleX),
                    (int)Math.Ceiling(Map.ActualHeight * dpi.DpiScaleY), dpi.PixelsPerInchX, dpi.PixelsPerInchY, PixelFormats.Pbgra32);
                bitmap.Render(Map);
                var encoder = new PngBitmapEncoder();
                encoder.Frames.Add(BitmapFrame.Create(bitmap));
                using var stream = File.Create(dialog.FileName);
                encoder.Save(stream);
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        { MessageBox.Show(owner, error.Message, "No se pudo exportar", MessageBoxButton.OK, MessageBoxImage.Warning); }
    }
}
