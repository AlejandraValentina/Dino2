using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using Dino2.Core.GasDynamics;
using Dino2.Core.TwoStroke;

namespace Dino2.Desktop;

public sealed class ParameterLevelTitle : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) => value switch
    {
        "Motor y regímenes" or "Motor y fases" => $"Básico · {value}",
        "Resolución numérica" => $"Científico · {value}",
        string group => $"Avanzado · {group}",
        _ => value
    };

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => Binding.DoNothing;
}

internal static class TwoStrokeDesktopOptions
{
    internal static MultiTwoStrokeConfiguration NewNetwork()
    {
        var network = MultiTwoStrokeConfiguration.Example(exterior: ExteriorBoundary.PressureReservoir);
        var cylinder = TwoStrokeConfiguration.MotorcycleTemplate;
        return network with { Cylinder = cylinder with
        {
            Expansion = network.Cylinder.Expansion with { Cells = cylinder.Expansion.Cells },
            Speeds = network.Cylinder.Speeds
        } };
    }

    internal static TwoStrokeConfiguration ApplyPreset(TwoStrokeConfiguration c, int cells)
    {
        int exhaust = cells switch { 12 => 32, 24 => 64, 48 => 128, _ => throw new ArgumentOutOfRangeException(nameof(cells)) };
        return c with
        {
            IntakeDuct = c.IntakeDuct with { Cells = cells },
            Expansion = c.Expansion with { Cells = exhaust },
            IndependentTransfers = c.IndependentTransfers is { } transfers
                ? new TransferDuctSet(transfers.Paths.Select(path =>
                    path with { Geometry = path.Geometry with { Cells = cells } }).ToArray())
                : null,
            Numerics = c.Numerics with { Courant = .44, MaximumStepDeg = .65,
                PeriodicTolerance = 5e-5, Integrator = TwoStrokeIntegrator.Heun }
        };
    }

    internal static int? ChoosePreset(Window owner)
    {
        var choice = new ComboBox { Margin = new Thickness(0, 10, 0, 10), SelectedIndex = 0 };
        AutomationProperties.SetName(choice, "Preset de resolución 2T");
        foreach (string name in new[] { "Exploración · 12 / 12 / 32", "Habitual · 24 / 24 / 64",
                     "Precisión · 48 / 48 / 128", "Personalizada · usar campos de resolución" })
            choice.Items.Add(name);
        choice.SelectedIndex = 0;
        var apply = new Button { Content = "Aplicar", IsDefault = true, MinWidth = 80 };
        var panel = new StackPanel { Margin = new Thickness(16) };
        panel.Children.Add(new TextBlock { Text = "Celdas por rama de transfer, admisión y escape. En una red se conservan los colectores compartidos. " +
            "Paso 0,65°, Courant 0,44 y Heun. La precisión depende de la geometría y el régimen.", TextWrapping = TextWrapping.Wrap });
        panel.Children.Add(choice);
        panel.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right,
            Children = { apply, new Button { Content = "Cancelar", IsCancel = true, Margin = new Thickness(8, 0, 0, 0) } } });
        var dialog = new Window { Owner = owner, Title = "Resolución 2T", Width = 490, SizeToContent = SizeToContent.Height,
            WindowStartupLocation = WindowStartupLocation.CenterOwner, Content = panel };
        DesktopLayout.Fit(dialog);
        apply.Click += (_, _) => dialog.DialogResult = true;
        return dialog.ShowDialog() == true ? new[] { 12, 24, 48, 0 }[choice.SelectedIndex] : null;
    }

    internal static string Profile(TwoStrokeConfiguration c) => c.CustomBlairProfile is { } profile
        ? $"Perfil {profile.Id} · evidencia {profile.Source.Evidence} · SR 0–{profile.MaximumSr:G} · {profile.Source.Reference}"
        : c.Blair1990Scavenging switch
        {
            Blair1990ScavengingProfile.Scre => "SCRE genérico · prior ajeno al cilindro",
            Blair1990ScavengingProfile.Yamaha6 => "Yamaha6 · prior de familia",
            Blair1990ScavengingProfile.Yamaha14 => "Yamaha14 · perfil derivado experimental",
            _ => c.Scavenging is null ? "Barrido histórico" : "Barrido jet-bulk experimental"
        };

    internal static bool DifferentNumerics(TwoStrokeConfiguration a, TwoStrokeConfiguration b) =>
        a.Numerics != b.Numerics || a.IntakeDuct.Cells != b.IntakeDuct.Cells || a.Expansion.Cells != b.Expansion.Cells ||
        !(a.IndependentTransfers?.Paths.Select(path => path.Geometry.Cells) ?? [])
            .SequenceEqual(b.IndependentTransfers?.Paths.Select(path => path.Geometry.Cells) ?? []);

    internal static string Domain(TwoStrokePoint point) => point.CdDomain is null ? "" :
        string.Join(" · ", point.CdDomain.Where(face => face.OutsideDomainSamples > 0).Select(face =>
            $"{face.Face}: {face.OutsideDomainSamples}/{face.QueriedSamples} muestras fuera de dominio" +
            (face.PlateauUsed ? " (plateau)" : "")));

    internal static TwoStrokeConfiguration ForResume(TwoStrokeConfiguration c, long attempts)
    {
        long current = c.Numerics.EffectiveMaximumStepAttempts;
        long next = Math.Min(100_000_000, Math.Max(current, attempts) * 2);
        if (next <= attempts || next <= current)
            throw new ArgumentException("El reinicio ya alcanzó el presupuesto máximo de intentos.");
        return c with { Numerics = c.Numerics with { MaximumStepAttempts = next } };
    }
}
