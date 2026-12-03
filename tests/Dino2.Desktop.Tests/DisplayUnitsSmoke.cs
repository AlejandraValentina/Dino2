using System.Globalization;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;

namespace Dino2.Desktop.Tests;

internal static class DisplayUnitsSmoke
{
    internal static int Run()
    {
        var app = new Application();
        app.Resources.MergedDictionaries.Add(new ResourceDictionary
        {
            Source = new Uri("/Dino2.Desktop;component/Styles.xaml", UriKind.Relative)
        });
        var pref = DisplayPreferences.Current;
        var original = pref.UseHp;
        try
        {
            static void Check(bool ok, string label)
            {
                if (!ok) throw new InvalidOperationException(label);
                Console.WriteLine("PASS units " + label);
            }

            pref.SetPowerUnit(false, persist: false);
            var plot = new ScientificPlot { Caption = "Potencia [kW]" };
            var raw = new[] { new PlotLine("A", new[] { new Point(3000, 10.0), new Point(4000, -1.0) }, Brushes.SteelBlue) };
            plot.SetLines(raw);
            var field = typeof(ScientificPlot).GetField("lines", BindingFlags.Instance | BindingFlags.NonPublic)!;
            double Y() => ((IReadOnlyList<PlotLine>)field.GetValue(plot)!)[0].Points[0].Y;
            Check(plot.Caption == "Potencia [kW]" && Y() == 10, "original kW");

            var grid = new DataGrid { AutoGenerateColumns = false };
            var w = new DataGridTextColumn { Header = "Potencia [W]", Binding = new Binding("PowerW") };
            var kw = new DataGridTextColumn { Header = "Potencia [kW]", Binding = new Binding("PowerKw") };
            var torque = new DataGridTextColumn { Header = "Par [N·m]", Binding = new Binding("Torque") };
            grid.Columns.Add(w); grid.Columns.Add(kw); grid.Columns.Add(torque);
            DisplayPreferences.AttachPowerGrid(grid);
            double Convert(DataGridTextColumn c, double v) => (double)((Binding)c.Binding).Converter
                .Convert(v, typeof(string), null!, CultureInfo.InvariantCulture)!;
            Check(w.Header.ToString() == "Potencia [kW]" && Convert(w, 10000) == 10, "W to kW");

            pref.SetPowerUnit(true, persist: false);
            double hp = 10000 / DisplayPreferences.WattsPerHp;
            Check(plot.Caption == "Potencia [HP]" && Math.Abs(Y() - hp) < 1e-12, "plot updates immediately");
            Check(w.Header.ToString() == "Potencia [HP]" && kw.Header.ToString() == "Potencia [HP]" &&
                Math.Abs(Convert(w, 10000) - hp) < 1e-12 && Math.Abs(Convert(kw, 10) - hp) < 1e-12,
                "W and kW columns agree");
            Check(torque.Header.ToString() == "Par [N·m]" && ((Binding)torque.Binding).Converter is null, "torque unchanged");

            var later = new ScientificPlot { Caption = "Potencia [kW]" };
            later.SetLines(raw);
            Check(later.Caption == "Potencia [HP]", "new plot inherits preference");
            var dialog = new SettingsWindow();
            Check(((ComboBox)dialog.FindName("PowerUnitBox")).SelectedIndex == 1, "settings selection reflects preference");
            dialog.Close();
            pref.SetPowerUnit(false, persist: false);
            Check(plot.Caption == "Potencia [kW]" && Y() == 10 && raw[0].Points[0].Y == 10 &&
                Convert(w, 10000) == 10 && Convert(kw, 10) == 10, "round trip without cumulative conversion");
            Console.WriteLine("DISPLAY_UNITS=PASS");
            return 0;
        }
        finally { pref.SetPowerUnit(original, persist: false); }
    }
}
