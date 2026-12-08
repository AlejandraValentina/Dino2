using System.Text.Json;
using System.Text.Json.Serialization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Dino2.Core.FourStroke;
using Dino2.Core.GasDynamics;
using Dino2.Core.Thermochemistry;
using Dino2.Core.TwoStroke;

namespace Dino2.Desktop;

internal sealed record TwoStrokeScientificOptions(RotaryIntake? RotaryIntake, DuctRestriction? ExhaustRestriction,
    RadialMouthOptions? IntakeRadialMouth, RadialMouthOptions? ExhaustRadialMouth, TwoStrokeChamberWalls? ChamberWalls,
    RestrictedOxidationOptions? PartialOxidation, IReadOnlyList<DuctSection>? IntakeSections, bool ResearchHighSpeed)
{
    public static TwoStrokeScientificOptions From(TwoStrokeConfiguration c) => new(c.RotaryIntake,
        c.Expansion.Restriction, c.Numerics.IntakeRadialMouth, c.Numerics.ExhaustRadialMouth,
        c.ChamberWalls, c.Combustion.PartialOxidation, c.IntakeDuct.InteriorSections, c.Numerics.ResearchHighSpeed);

    public TwoStrokeConfiguration Apply(TwoStrokeConfiguration c) => c with
    {
        RotaryIntake = RotaryIntake,
        ChamberWalls = ChamberWalls,
        Expansion = c.Expansion with { Restriction = ExhaustRestriction },
        IntakeDuct = c.IntakeDuct with { InteriorSections = IntakeSections },
        Combustion = c.Combustion with { PartialOxidation = PartialOxidation },
        Numerics = c.Numerics with { IntakeRadialMouth = IntakeRadialMouth,
            ExhaustRadialMouth = ExhaustRadialMouth, ResearchHighSpeed = ResearchHighSpeed }
    };
}

internal sealed record FourStrokeScientificOptions(RestrictedOxidationOptions? PartialOxidation,
    IReadOnlyList<DuctSection>? IntakeSections, IReadOnlyList<DuctSection>? ExhaustSections)
{
    public static FourStrokeScientificOptions From(FourStrokeConfiguration c) => new(c.Thermochemistry?.PartialOxidation,
        c.Ducts?.Intake.InteriorSections, c.Ducts?.Exhaust.InteriorSections);

    public FourStrokeConfiguration Apply(FourStrokeConfiguration c)
    {
        if (PartialOxidation is not null && c.Thermochemistry is null)
            throw new ArgumentException("Seleccioná primero un modelo termoquímico.");
        if ((IntakeSections is not null || ExhaustSections is not null) && c.Ducts is null)
            throw new ArgumentException("Activá primero los conductos 1D.");
        return c with
        {
            Thermochemistry = c.Thermochemistry is { } thermo ? thermo with { PartialOxidation = PartialOxidation } : null,
            Ducts = c.Ducts is { } ducts ? ducts with
            {
                Intake = ducts.Intake with { InteriorSections = IntakeSections },
                Exhaust = ducts.Exhaust with { InteriorSections = ExhaustSections }
            } : null
        };
    }
}

internal static class ScientificOptionsWindow
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        IgnoreReadOnlyProperties = true,
        RespectRequiredConstructorParameters = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        Converters = { new JsonStringEnumConverter() }
    };

    internal static T Read<T>(string json) where T : class => JsonSerializer.Deserialize<T>(json, Json)
        ?? throw new ArgumentException("Ingresá un objeto JSON de opciones físicas.");

    public static void Edit<TOptions, TConfiguration>(Window owner, TOptions initial,
        Func<TOptions, TConfiguration> apply, Action<TConfiguration> validate, Action<TConfiguration> commit,
        string details) where TOptions : class
    {
        var window = new Window { Owner = owner, Title = "Opciones físicas avanzadas", Width = 685, Height = 560,
            MinWidth = 460, MinHeight = 380, WindowStartupLocation = WindowStartupLocation.CenterOwner };
        DesktopLayout.Fit(window);
        var panel = new DockPanel { Margin = new Thickness(12), LastChildFill = true };
        var help = new TextBlock { Text = "Editá las opciones en formato JSON y unidades SI. Usá null para desactivar una opción. " + details,
            TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8) };
        DockPanel.SetDock(help, Dock.Top);
        panel.Children.Add(help);
        var footer = new StackPanel { Margin = new Thickness(0, 8, 0, 0) };
        var error = new TextBlock { TextWrapping = TextWrapping.Wrap };
        AutomationProperties.SetLiveSetting(error, AutomationLiveSetting.Polite);
        footer.Children.Add(error);
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        var save = new Button { Content = "Aplicar", IsDefault = true, MinWidth = 88, Margin = new Thickness(0, 0, 8, 0) };
        buttons.Children.Add(save);
        buttons.Children.Add(new Button { Content = "Cancelar", IsCancel = true, MinWidth = 88 });
        footer.Children.Add(buttons);
        DockPanel.SetDock(footer, Dock.Bottom);
        panel.Children.Add(footer);
        string startingJson = JsonSerializer.Serialize(initial, Json);
        var input = new TextBox { Text = startingJson, AcceptsReturn = true, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, FontFamily = new System.Windows.Media.FontFamily("Consolas") };
        AutomationProperties.SetName(input, "Opciones físicas en formato JSON");
        panel.Children.Add(input);
        window.Content = panel;
        save.Click += (_, _) =>
        {
            try
            {
                var edited = Read<TOptions>(input.Text);
                if (JsonSerializer.Serialize(edited, Json) != startingJson)
                {
                    var configuration = apply(edited);
                    validate(configuration);
                    commit(configuration);
                }
                window.DialogResult = true;
            }
            catch (Exception ex) when (ex is ArgumentException or JsonException)
            {
                error.Text = ex.Message;
            }
        };
        window.ShowDialog();
    }
}
