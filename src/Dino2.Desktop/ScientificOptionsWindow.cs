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
    public Blair1990ScavengingProfile? Blair1990Scavenging { get; init; }
    public TwoStrokeBlairProfile? CustomBlairProfile { get; init; }
    public IReadOnlyList<TwoStrokeBlairProfile>? BlairProfilesByCylinder { get; init; }
    public BlairZoneExtraction? BlairExtraction { get; init; }
    public TwoStrokeFrictionModel FrictionModel { get; init; }
    public TwoStrokeHeatTransfer? CylinderHeatTransfer { get; init; }
    public TwoStrokeWiebe? Wiebe { get; init; }
    public TwoStrokeCombustionCorrelation? CombustionCorrelation { get; init; }
    public BlairCdaMap? ExhaustCdaForward { get; init; }
    public BlairCdaMap? ExhaustCdaReverse { get; init; }
    public CdMapPolicy CdPolicy { get; init; }
    public TwoStrokeIntegrator Integrator { get; init; }
    public bool RadiatingExhaust { get; init; }
    public bool RadiationFlanged { get; init; }
    public double? PressureSampleStepDeg { get; init; }

    public static TwoStrokeScientificOptions From(TwoStrokeConfiguration c) => new(c.RotaryIntake,
        c.Expansion.Restriction, c.Numerics.IntakeRadialMouth, c.Numerics.ExhaustRadialMouth,
        c.ChamberWalls, c.Combustion.PartialOxidation, c.IntakeDuct.InteriorSections, c.Numerics.ResearchHighSpeed)
    {
        Blair1990Scavenging = c.Blair1990Scavenging, CustomBlairProfile = c.CustomBlairProfile,
        BlairExtraction = c.BlairExtraction, FrictionModel = c.FrictionModel, CylinderHeatTransfer = c.CylinderHeatTransfer,
        Wiebe = c.Combustion.Wiebe, CombustionCorrelation = c.Combustion.Correlation,
        ExhaustCdaForward = c.Exhaust.BlairCdaMap, ExhaustCdaReverse = c.Exhaust.BlairCdaReverseMap,
        CdPolicy = c.Numerics.CdPolicy, Integrator = c.Numerics.Integrator, RadiatingExhaust = c.Numerics.RadiatingExhaust,
        RadiationFlanged = c.Numerics.RadiationFlanged, PressureSampleStepDeg = c.Numerics.PressureSampleStepDeg
    };

    public TwoStrokeConfiguration Apply(TwoStrokeConfiguration c) => c with
    {
        RotaryIntake = RotaryIntake,
        ChamberWalls = ChamberWalls,
        Blair1990Scavenging = Blair1990Scavenging,
        CustomBlairProfile = CustomBlairProfile,
        BlairExtraction = BlairExtraction,
        FrictionModel = FrictionModel,
        CylinderHeatTransfer = CylinderHeatTransfer,
        Expansion = c.Expansion with { Restriction = ExhaustRestriction },
        Exhaust = c.Exhaust with { BlairCdaMap = ExhaustCdaForward, BlairCdaReverseMap = ExhaustCdaReverse },
        IntakeDuct = c.IntakeDuct with { InteriorSections = IntakeSections },
        Combustion = c.Combustion with { PartialOxidation = PartialOxidation, Wiebe = Wiebe,
            Correlation = CombustionCorrelation },
        Numerics = c.Numerics with { IntakeRadialMouth = IntakeRadialMouth,
            ExhaustRadialMouth = ExhaustRadialMouth, ResearchHighSpeed = ResearchHighSpeed, Integrator = Integrator,
            CdPolicy = CdPolicy, RadiatingExhaust = RadiatingExhaust, RadiationFlanged = RadiationFlanged,
            PressureSampleStepDeg = PressureSampleStepDeg }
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
            var window = new Window { Owner = owner, Title = "Opciones científicas", Width = 685, Height = 560,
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
