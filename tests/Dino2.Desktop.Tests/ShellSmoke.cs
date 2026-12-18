using System.Windows;
using System.IO;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using MahApps.Metro.Controls;
using MahApps.Metro.IconPacks;

namespace Dino2.Desktop.Tests;

/// <summary>Verifica simuladores y calibración en la misma ventana y conserva el trabajo entre documentos.</summary>
internal static class ShellSmoke
{
    internal static async Task Run(string output)
    {
        static void Check(bool pass, string label)
        {
            if (!pass) throw new Exception(label);
            Console.WriteLine("PASS shell " + label);
        }
        static async Task Idle() => await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        static IEnumerable<DependencyObject> Logical(DependencyObject root) =>
            new[] { root }.Concat(LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>().SelectMany(Logical));

        var productVersion = typeof(ShellWindow).Assembly.GetName().Version ?? new Version(0, 0, 0, 0);
        string fullVersion = productVersion.ToString();
        string sidebarVersion = $"Dino2 {productVersion.Major}.{productVersion.Minor}";
        var shell = new ShellWindow(() => true) { Width = 1440, Height = 850 };
        try
        {
            shell.Show();
            await Idle();
            var four = (FourStrokeWindow)shell.Active!;
            var workspace = (ContentControl)shell.FindName("Workspace");
            Check(shell.Entries.Count == 7 && workspace.Content == four.HostedRoot && !four.IsVisible,
                "inicia con el 4T alojado en la ventana única");
            var settingsButton = (Button)shell.FindName("SettingsButton");
            var settingsLabels = Logical(settingsButton).OfType<TextBlock>().Select(x => x.Text).ToArray();
            Check(System.Windows.Automation.AutomationProperties.GetName(settingsButton) == "Configuración" &&
                  settingsLabels.SequenceEqual(new[] { "Configuración", "Unidades y preferencias" }) &&
                  Logical(settingsButton).OfType<TextBlock>().All(x => x.IsVisible),
                "la entrada de configuración presenta los textos UTF-8 esperados");
            Check(Logical(settingsButton).OfType<PackIconMaterial>().Single().Kind == PackIconMaterialKind.CogOutline,
                "la entrada de configuración usa el engranaje outline estándar");
            var generalizedMenu = (MenuItem)shell.FindName("GeneralizedMulticylinderMenuItem");
            generalizedMenu.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent, generalizedMenu));
            await Idle();
            var generalizedWindow = Application.Current.Windows.OfType<GeneralizedMulticylinderWindow>().SingleOrDefault();
            Check(generalizedWindow is { IsVisible: true, Owner: not null } && generalizedWindow.Owner == shell,
                "el menú Herramientas abre el editor generalizado 4T como ventana del shell");
            generalizedWindow!.Close();
            SettingsWindow? openedSettings = null;
            _ = shell.Dispatcher.BeginInvoke(new Action(() =>
            {
                openedSettings = Application.Current.Windows.OfType<SettingsWindow>().SingleOrDefault();
                openedSettings?.Close();
            }));
            settingsButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(openedSettings is not null && openedSettings.Owner == shell,
                "el botón de configuración abre su ventana modal asociada al shell");
            var bore = (TextBox)four.FindName("Field_Bore");
            Check(Window.GetWindow(bore) == shell && four.DialogOwner == shell && bore.ActualHeight > 0,
                "los controles alojados se muestran y los diálogos pertenecen al shell");
            Check(shell.Title == $"{four.Title} · {fullVersion}" &&
                  ((TextBlock)shell.FindName("NavFooter")).Text == sidebarVersion,
                "el título y el pie del shell derivan la versión del ensamblado");

            foreach (var (key, value) in new[] { ("RpmStart", "3000"), ("RpmEnd", "3000"), ("RpmStep", "1000") })
                ((TextBox)four.FindName("Field_" + key)).Text = value;
            Check(shell.Entries[0].IsDirty && shell.Title.Contains('*') && shell.Title.EndsWith(fullVersion),
                "la edición marca el motor con cambios sin guardar");

            var nav = (ListBox)shell.FindName("EngineNav");
            nav.Focus();
            var simulate = shell.InputBindings.OfType<KeyBinding>().Single(b => b.Key == Key.F5);
            var command = (RoutedCommand)simulate.Command;
            Check(command.CanExecute(null, simulate.CommandTarget), "F5 disponible con el foco en el panel lateral");
            command.Execute(null, simulate.CommandTarget);
            var cancel = (Button)four.FindName("CancelButton");
            var ring = Logical(four.HostedRoot!).OfType<MetroProgressBar>().Single();
            for (int i = 0; i < 100 && !cancel.IsEnabled && four.CurrentResult is null; i++) await Task.Delay(10);
            Check(cancel.IsEnabled && ring.Visibility == Visibility.Visible ||
                  !cancel.IsEnabled && ring.Visibility == Visibility.Collapsed && four.CurrentResult?.Points.Count == 1,
                "el atajo inicia el cálculo y muestra el indicador mientras trabaja, o publica el resultado si termina antes de observarlo");
            for (int i = 0; i < 600 && cancel.IsEnabled; i++) await Task.Delay(50);
            Check(four.CurrentResult?.Points.Count == 1 && ring.Visibility == Visibility.Collapsed,
                "el cálculo alojado termina y publica resultados");
            await CaptureLayout(shell, output, "04t");

            var expected = new[] { typeof(FourStrokeWindow), typeof(TwoStrokeWindow), typeof(MulticylinderWindow),
                typeof(MultiTwoStrokeWindow), typeof(MainWindow), typeof(CalibrationWindow), typeof(ExperimentalValidationWindow) };
            string[] labels = ["04t", "02t", "multi-4t", "multi-2t", "otto", "calibracion", "validacion-experimental"];
            for (int i = 1; i < expected.Length; i++)
            {
                var document = shell.Select(i);
                await Idle();
                Check(document.GetType() == expected[i] && workspace.Content == document.HostedRoot &&
                      document.DialogOwner == shell && !document.IsVisible && shell.Title == $"{document.Title} · {fullVersion}",
                    $"navega a {shell.Entries[i].Label}");
                if (document is CalibrationWindow calibration)
                {
                    calibration.LoadPhysicalCampaign("examples/physical-4t-friction-campaign.json");
                    var fit = await calibration.StartPhysicalCampaignAsync(Path.Combine(output, "shell-physical-fit.json"));
                    Check(fit?.Optimization.Evaluations == 69 && fit.SolverEvaluations == 43,
                        "la calibración alojada reproduce la referencia F-69");
                    var pages = (TabControl)calibration.FindName("CalibrationPages");
                    pages.SelectedItem = calibration.FindName("EvidencePage");
                    await Idle();
                    Check(((DataGrid)calibration.FindName("ResidualRows")).Items.Count == 1,
                        "los residuos se pueden inspeccionar en el mismo documento");
                    await CaptureLayout(shell, output, "calibracion-residuos");
                    pages.SelectedIndex = 0;
                    shell.Select(4);
                    await Idle();
                    Check(shell.Select(5) == calibration && ((DataGrid)calibration.FindName("Parameters")).Items.Count == 1,
                        "volver a calibración conserva el ajuste");
                }
                if (document is ExperimentalValidationWindow validation)
                {
                    await validation.CompareAsync(AppContext.BaseDirectory);
                    Check(validation.Comparison is { Series: [var pressure, ..] } &&
                          pressure.Metrics.Common == 1440 && validation.Comparison.Diagnostics["simulated_heat_release_j"] == 0,
                        "la biblioteca 4T compara 1440 medidas de arrastre empaquetadas con Desktop");
                }
                await CaptureLayout(shell, output, labels[i]);
            }
            Check(shell.Select(0) == four && workspace.Content == four.HostedRoot && four.CurrentResult is not null &&
                  ((TextBox)four.FindName("Field_RpmStart")).Text == "3000", "volver al 4T conserva configuración y resultados");

            shell.Width = ShellWindow.CompactBelow - 100;
            await Idle();
            bool compact = shell.CompactNavigation;
            shell.Width = ShellWindow.CompactBelow + 100;
            await Idle();
            Check(compact && !shell.CompactNavigation, "el panel lateral se reduce a íconos en ventanas angostas");

            shell.Close();
            await Idle();
            Check(!shell.IsVisible, "el cierre consulta cada simulador y termina");
        }
        finally { if (shell.IsVisible) shell.Close(); }
    }

    private static async Task CaptureLayout(ShellWindow shell, string output, string label)
    {
        foreach (var (width, height, dpi) in new[] { (1440, 850, 96), (1040, 660, 144) })
        {
            shell.Width = width;
            shell.Height = height;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            shell.UpdateLayout();
            var pixels = new RenderTargetBitmap((int)Math.Round(shell.ActualWidth * dpi / 96),
                (int)Math.Round(shell.ActualHeight * dpi / 96), dpi, dpi, PixelFormats.Pbgra32);
            pixels.Render(shell);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(pixels));
            string path = Path.Combine(output, $"shell-{label}-{width}-{dpi}dpi.png");
            using var stream = File.Create(path);
            encoder.Save(stream);
            Console.WriteLine($"CAPTURE {Path.GetFileName(path)} {pixels.PixelWidth}x{pixels.PixelHeight} dpi={pixels.DpiX:G}");
        }
    }
}
