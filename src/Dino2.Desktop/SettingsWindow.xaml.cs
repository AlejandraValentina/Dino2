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
        PowerUnitBox.SelectedIndex = DisplayPreferences.Current.UseHp ? 1 : 0;
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            DisplayPreferences.Current.SetPowerUnit(PowerUnitBox.SelectedIndex == 1);
            DialogResult = true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show(this, "No se pudo guardar la preferencia: " + ex.Message, "Dino2", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }
}
