using System.Globalization;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using Dino2.Storage;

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

            // UX-02: factores compartidos y round-trip de unidades de parámetro (SI nativo, solo presentación)
            Check(UnitFactors.PaTo("bar") == 1e5 && UnitFactors.PaTo("kPa") == 1e3 &&
                UnitFactors.PaTo("psi") == 6894.757293168 && UnitFactors.PaTo(null) == 1e5 &&
                UnitFactors.NmTo("lbf·ft") == 1 / 1.3558179483314 && UnitFactors.NmTo("N·m") == 1,
                "los factores de presión y par coinciden con los literales históricos");
            var si = new EngineeringDisplay();
            var bore = EngineParameter.All.First(p => p.Key == "Bore");
            var mm = ParameterUnits.For(bore, si);
            var inches = ParameterUnits.For(bore, si with { Length = "in" });
            Check(mm.Label == "Diámetro [mm]" && mm.Factor == 1 &&
                inches.Label == "Diámetro [in]" && Math.Abs(inches.Factor - 1 / 25.4) < 1e-15 &&
                Math.Abs(inches.FromDisplay(inches.ToDisplay(84)) - 84) < 1e-12 &&
                Math.Abs(inches.ToDisplay(84) - 84 / 25.4) < 1e-12,
                "mm↔in round-trip exacto y factor 1/25.4");
            var refP = EngineParameter.All.First(p => p.Key == "ReferenceP");
            var bar = ParameterUnits.For(refP, si);
            var psi = ParameterUnits.For(refP, si with { Pressure = "psi" });
            var kpa = ParameterUnits.For(refP, si with { Pressure = "kPa" });
            Check(bar.Label == "p de referencia [bar]" && psi.Label == "p de referencia [psi]" &&
                kpa.Label == "p de referencia [kPa]" && kpa.Factor == 1 &&
                Math.Abs(bar.Factor - .01) < 1e-15 &&
                Math.Abs(psi.Factor - 1e3 / 6894.757293168) < 1e-15 &&
                Math.Abs(bar.FromDisplay(bar.ToDisplay(200)) - 200) < 1e-9,
                "kPa→bar y kPa→psi round-trip con factores históricos");
            var intakeT = EngineParameter.All.First(p => p.Key == "IntakeTemperature");
            var kelvin = ParameterUnits.For(intakeT, si);
            var celsius = ParameterUnits.For(intakeT, si with { Temperature = "°C" });
            Check(kelvin.Label == "Depósito admisión [K]" && kelvin.Offset == 0 &&
                celsius.Label == "Depósito admisión [°C]" && celsius.Offset == -273.15 &&
                Math.Abs(celsius.FromDisplay(celsius.ToDisplay(300)) - 300) < 1e-12 &&
                Math.Abs(celsius.ToDisplay(300) - 26.85) < 1e-12,
                "K↔°C round-trip con offset −273.15");
            var wallT = EngineParameter.All.First(p => p.Key.EndsWith("WallT", StringComparison.Ordinal));
            Check(ParameterUnits.For(wallT, si with { Temperature = "°C" }).Offset == 0 &&
                ParameterUnits.For(wallT, si with { Temperature = "°C" }).Label == ParameterControl.Label(wallT.Label),
                "la temperatura de pared se conserva en kelvins (0 adiabática)");
            var originalMagnitudes = pref.Magnitudes;
            try
            {
                pref.SetMagnitudes("kPa", "K", "N·m", persist: false);
                var (caption, scale, offset) = pref.PlotUnits("Presión [bar]", shared: true);
                Check(caption == "Presión [kPa]" && scale == 100 && offset == 0, "gráfico bar→kPa");
                pref.SetMagnitudes("psi", "°C", "lbf·ft", persist: false);
                var (psiCaption, psiScale, psiOffset) = pref.PlotUnits("Presión [bar]", shared: true);
                var (tempCaption, tempScale, tempOffset) = pref.PlotUnits("Temperatura [K]", shared: true);
                var (torqueCaption, torqueScale, torqueOffset) = pref.PlotUnits("Par [N·m]", shared: true);
                Check(psiCaption == "Presión [psi]" && psiOffset == 0 &&
                    Math.Abs(psiScale - 100000 / 6894.757293168) < 1e-9 &&
                    tempCaption == "Temperatura [°C]" && tempScale == 1 && tempOffset == -273.15 &&
                    torqueCaption == "Par [lbf·ft]" && torqueOffset == 0 &&
                    Math.Abs(torqueScale - 1 / 1.3558179483314) < 1e-15,
                    "gráfico bar→psi, K→°C y N·m→lbf·ft");
                var (plain, plainScale, plainOffset) = pref.PlotUnits("Presión [bar]", shared: false);
                Check(plain == "Presión [bar]" && plainScale == 1 && plainOffset == 0,
                    "sin shared=true la barra queda sin convertir");
            }
            finally
            {
                pref.SetMagnitudes(originalMagnitudes.Pressure, originalMagnitudes.Temperature,
                    originalMagnitudes.Torque, persist: false);
            }
            Console.WriteLine("DISPLAY_UNITS=PASS");
            return 0;
        }
        finally { pref.SetPowerUnit(original, persist: false); }
    }
}
