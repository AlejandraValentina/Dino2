using System.IO;
using System.Windows;
using MahApps.Metro.Controls;

namespace Dino2.Desktop;

public partial class SettingsWindow : MetroWindow
{
    public SettingsWindow()
    {
        InitializeComponent();
        DesktopLayout.Fit(this);
        var prefs = DisplayPreferences.Current;
        PowerUnitBox.SelectedIndex = prefs.UseHp ? 1 : 0;
        PressureUnitBox.ItemsSource = new[] { "bar", "kPa", "psi" };
        TemperatureUnitBox.ItemsSource = new[] { "K", "°C" };
        TorqueUnitBox.ItemsSource = new[] { "N·m", "lbf·ft" };
        PressureUnitBox.SelectedItem = prefs.Magnitudes.Pressure;
        TemperatureUnitBox.SelectedItem = prefs.Magnitudes.Temperature;
        TorqueUnitBox.SelectedItem = prefs.Magnitudes.Torque;
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            DisplayPreferences.Current.SetPowerUnit(PowerUnitBox.SelectedIndex == 1);
            DisplayPreferences.Current.SetMagnitudes(PressureUnitBox.SelectedItem as string ?? "bar",
                TemperatureUnitBox.SelectedItem as string ?? "K", TorqueUnitBox.SelectedItem as string ?? "N·m");
            DialogResult = true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show(this, "No se pudo guardar la preferencia: " + ex.Message, "Dino2", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }
}
