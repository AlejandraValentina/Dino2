using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Dino2.Core.GasDynamics;
using Microsoft.Win32;

namespace Dino2.Desktop;

public partial class DuctPressureView : UserControl
{
    private IReadOnlyList<DuctPressureFrame> frames = [];
    private (double Angle, float[] Values)[] shown = [];
    private int period;
    private double step, angle;
    private int selectedFrame = -1;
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

    internal void Show(IReadOnlyList<DuctPressureFrame>? data, int cyclePeriod, string missingReason)
    {
        period = cyclePeriod;
        unavailable = missingReason;
        if (ReferenceEquals(frames, data)) return;
        frames = data ?? [];
        RenderSide();
    }

    private void SideChanged(object sender, SelectionChangedEventArgs e)
    {
        if (Map is not null) RenderSide();
    }

    private void RenderSide()
    {
        bool exhaust = Side.SelectedIndex == 0;
        shown = frames.Select(f => (Angle: period == 360 ? CyclePresentation.Wrap(f.AngleDeg, period) : f.AngleDeg,
                Values: exhaust ? f.ExhaustPa : f.IntakePa))
            .OrderBy(f => f.Angle).DistinctBy(f => f.Angle).ToArray();
        step = frames.Count == 0 ? 0 : exhaust ? frames[0].ExhaustStepM : frames[0].IntakeStepM;
        Map.Visibility = Profile.Visibility = shown.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        ExportCsvButton.IsEnabled = ExportPngButton.IsEnabled = shown.Length > 0;
        Notice.Text = shown.Length == 0 ? unavailable :
            (exhaust ? "Escape: desde el motor hacia la salida." : "Admisión: desde el depósito hacia el motor.") +
            " Presión absoluta en centros de celda del último ciclo. Clic en el mapa para sincronizar el ángulo.";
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
        writer.WriteLine("rpm,angulo_deg,tiempo_desde_PMS_ms,celda,centro_m,presion_Pa");
        int? rpm = Rpm.SelectedItem as int?;
        foreach (var (sampleAngle, values) in shown)
            for (int i = 0; i < values.Length; i++)
                writer.WriteLine(FormattableString.Invariant($"{rpm},{sampleAngle:R},{(rpm is > 0 ? sampleAngle * 1000 / (6 * rpm.Value) : (double?)null):R},{i + 1},{(i + .5) * step:R},{values[i]:R}"));
    }

    private void CsvClick(object sender, RoutedEventArgs e) => Save(csv: true);
    private void PngClick(object sender, RoutedEventArgs e) => Save(csv: false);

    private void Save(bool csv)
    {
        var owner = Window.GetWindow(this);
        var dialog = new SaveFileDialog
        {
            Filter = csv ? "Datos CSV (*.csv)|*.csv" : "Imagen PNG (*.png)|*.png",
            FileName = csv ? "presion-conducto.csv" : "presion-conducto.png"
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
