using System.IO;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Dino2.Desktop;
using Dino2.Storage;
using Dino2.Core.GasDynamics;
using Dino2.Core.FourStroke;
using Dino2.Core.Thermochemistry;

namespace Dino2.Desktop.Tests;

internal static class FourStrokeSmoke
{
    internal static async Task PhysicalDefaults(string output)
    {
        var window = new FourStrokeWindow(() => true);
        try
        {
            window.Show();
            if (window.PhysicsModelIndex != 8) throw new Exception($"Nuevo motor 4T no selecciona v4 MUSCL + Wiebe escalada: {window.PhysicsModelIndex}");
            await window.SimulateAsync();
            var result = window.CurrentResult ?? throw new Exception(((TextBlock)window.FindName("Status")).Text);
            var design = new FourStrokeDesignWindow(result.Configuration, _ => { });
            var optimizerParameters = design.OptimizationParameterIdsForVerification;
            var optimizerObjectives = design.OptimizationObjectivesForVerification;
            if (optimizerParameters.Count < 10 || !optimizerParameters.Contains("cam:exhaust-lift-mm") ||
                !optimizerParameters.Contains("study:Compression") || optimizerObjectives.Count < 6 ||
                !optimizerObjectives.Contains(Dino2.Core.Studies.ObjectiveKind.MaximumVolumetricEfficiency) ||
                !optimizerObjectives.Contains(Dino2.Core.Studies.ObjectiveKind.MinimumPumpingWorkMagnitude))
                throw new Exception("El optimizador 4T Desktop no expone los parámetros multiparámetro/objetivos físicos previstos.");
            design.GenerateForVerification();
            if (design.ConfigurationForVerification.IntakeValve.CamDesign is null ||
                design.ConfigurationForVerification.IntakeValve.LiftProfile is not { Count: > 1000 })
                throw new Exception("El diseñador de leva no generó un perfil conectado al contrato de válvula del solver.");
            design.AnalyzeHeadForVerification();
            if (design.ConfigurationForVerification.HeadDesign is null)
                throw new Exception("El análisis de tapa no persistió geometría conceptual en la configuración 4T.");
            design.Close();
            Console.WriteLine("PASS 4T Diseño · leva conectada al perfil del solver y tapa conceptual persistida");
            int[] rpm = Enumerable.Range(2, 11).Select(i => 500 * i).ToArray();
            if (!result.Configuration.Speeds.Values().SequenceEqual(rpm) || !result.Points.Select(p => p.Rpm).SequenceEqual(rpm) ||
                result.Failures.Count != 0 || result.Configuration.Ducts?.Courant != .20 || result.Configuration.Solver.MaximumStepDeg != .15 ||
                result.Configuration.Solver.PeriodicTolerance != 1e-6 || result.Configuration.Combustion.DurationDeg is not null)
                throw new Exception("Barrido físico predeterminado incompleto: " + string.Join(" | ", result.Failures));
            foreach (var point in result.Points)
                if (!(point.PeriodicError < 1e-6 && Math.Abs(point.MassResidualKg) < 1e-12 &&
                    Math.Abs(point.EnergyResidualJ) < 1e-7 && point.GasDynamics is { } diagnostics &&
                    Math.Abs(diagnostics.EnergyResidualJ) < 1e-7))
                    throw new Exception($"Periodicidad o balance incompatible a {point.Rpm} RPM.");
            FourStrokeFiles.Save(Path.Combine(output, "stage14b-4t-default.json"), new(result.Configuration, null));
            File.WriteAllText(Path.Combine(output, "stage14b-4t-default-result.json"),
                System.Text.Json.JsonSerializer.Serialize(result));
            Console.WriteLine($"PASS 4T Desktop · 11/11 RPM, CFL .20, paso .15°, periódico 1e-6 · {result.ElapsedMilliseconds:F0} ms");
        }
        finally { window.Close(); }
    }

    public static async Task Run(string output)
    {
        var window = new FourStrokeWindow(() => true);
        window.Show();
        int count = 0;
        void Assert(bool condition, string message)
        {
            if (!condition) throw new Exception(message);
            count++; Console.WriteLine("PASS 4T UI " + message);
        }
        TextBox Field(string key) => (TextBox)window.FindName("Field_" + key);
        void Capture(string file, int dpi = 96)
        {
            window.UpdateLayout();
            var content = (FrameworkElement)window.Content;
            var bitmap = new RenderTargetBitmap((int)Math.Ceiling(content.ActualWidth * dpi / 96),
                (int)Math.Ceiling(content.ActualHeight * dpi / 96), dpi, dpi, PixelFormats.Pbgra32);
            var visual = new DrawingVisual();
            using (var dc = visual.RenderOpen())
            {
                var bounds = new Rect(0, 0, content.ActualWidth, content.ActualHeight);
                dc.DrawRectangle(window.Background, null, bounds); dc.DrawRectangle(new VisualBrush(content), null, bounds);
            }
            bitmap.Render(visual);
            var encoder = new PngBitmapEncoder(); encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using var stream = File.Create(Path.Combine(output, file)); encoder.Save(stream);
        }

        async Task VerifyGeometry()
        {
            var tabs = (TabControl)window.FindName("ParameterTabs");
            tabs.SelectedIndex = 0;
            var scroll = (ScrollViewer)((TabItem)tabs.SelectedItem).Content;
            var reference = (GeometryReference)window.FindName("GeometryReference");
            var editorGrid = (Grid)scroll.Content;
            var parameterColumn = ((Grid)tabs.Parent).ColumnDefinitions[0];
            var initialWidth = parameterColumn.Width;
            string Value(string name) => ((TextBlock)reference.FindName(name)).Text;
            bool Active(string name) => ParameterReference.GetIsActive((DependencyObject)reference.FindName(name));
            bool activeWindow = window.Activate();
            var bore = Field("Bore");
            bool focusAccepted = bore.Focus();
            for (int attempt = 0; attempt < 20 && (!bore.IsKeyboardFocused || !Active("BoreDimension")); attempt++)
            {
                await Task.Delay(10);
                await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            }
            Assert(focusAccepted && reference.IsVisible && reference.ActualWidth > 160 &&
                bore.IsKeyboardFocused && Active("BoreDimension"),
                $"Geometry is visible and bore focus highlights its dimension (activate={activeWindow}, request={focusAccepted}, focused={bore.IsKeyboardFocused}, active={Active("BoreDimension")})");
            Capture("4t-geometria-normal-96dpi.png");

            foreach (var (targetName, fieldName, artworkName) in new[]
            {
                ("BoreTarget", "Bore", "BoreDimension"), ("StrokeTarget", "Stroke", "StrokeDimension"),
                ("RodTarget", "Rod", "RodDimension"), ("ChamberTarget", "Compression", "Chamber"),
                ("ChamberLabelTarget", "Compression", "ChamberDimension"), ("FormulaTarget", "Compression", "CompressionFormula")
            })
            {
                var target = (Button)reference.FindName(targetName);
                var peer = new ButtonAutomationPeer(target);
                Field(fieldName == "Bore" ? "Stroke" : "Bore").Focus();
                ((IInvokeProvider)peer.GetPattern(PatternInterface.Invoke)).Invoke();
                await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
                Assert(Field(fieldName).IsKeyboardFocused && Active(artworkName), targetName + " focuses its editor and highlights the artwork");
            }
            Assert(Active("Chamber") && Active("ChamberDimension") && Active("CompressionFormula") && !Active("BoreDimension"),
                "Compression highlights the chamber and formula together");
            Capture("4t-geometria-normal-144dpi.png", 144);

            Field("Bore").Text = "80,0";
            Field("Stroke").Text = "80";
            Field("Rod").Text = "120";
            Field("Compression").Text = "11";
            Assert(Value("DisplacementValue") == "402.12 cm³" && Value("ClearanceValue") == "40.21 cm³" &&
                Value("RodRatioValue") == "1.50" && window.CurrentResult is null,
                "Geometry metrics update from decimal comma input without running the simulator");
            foreach (string invalid in new[] { "", "-", "NaN", "1", "17" })
            {
                Field("Compression").Text = invalid;
                Assert(Value("DisplacementValue") == "—" && Value("ClearanceValue") == "—" && Value("RodRatioValue") == "—",
                    $"Geometry clears stale metrics for compression value [{invalid}]");
            }
            Field("Compression").Text = "11";
            Assert(Value("ClearanceValue") == "40.21 cm³", "Metrics recover when the input is corrected");

            parameterColumn.Width = new GridLength(590);
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert(Grid.GetColumn(reference) == 1 && Grid.GetRow(reference) == 0 &&
                editorGrid.ColumnDefinitions[0].ActualWidth >= 200, "Widening the parameter panel puts editors and diagram side by side");
            Capture("4t-geometria-panel-ampliado-96dpi.png");
            parameterColumn.Width = new GridLength(parameterColumn.MinWidth);
            window.Width = 810; window.Height = 520;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert(Grid.GetColumn(reference) == 0 && Grid.GetRow(reference) == 1 && scroll.ScrollableHeight > 0 &&
                ((TabControl)window.FindName("AnalysisTabs")).ActualWidth >= 380, "Compact panel stacks the diagram and preserves the results viewport");
            scroll.ScrollToTop();
            Capture("4t-geometria-compacta-edicion-144dpi.png", 144);
            var compression = Field("Compression");
            Assert(compression.TranslatePoint(new Point(0, compression.ActualHeight), editorGrid).Y +
                editorGrid.Margin.Top <= scroll.ViewportHeight, "All four editors fit in the compact viewport at the top");
            scroll.ScrollToVerticalOffset(reference.TranslatePoint(new Point(), editorGrid).Y + editorGrid.Margin.Top);
            Capture("4t-geometria-compacta-esquema-144dpi.png", 144);
            scroll.ScrollToEnd();
            Capture("4t-geometria-compacta-valores-144dpi.png", 144);
            window.Width = 1350; window.Height = 900;
            parameterColumn.Width = initialWidth;
            scroll.ScrollToTop();
        }

        try
        {
            var projectBar = (WrapPanel)window.FindName("ProjectBar");
            string[] projectOrder = projectBar.Children.OfType<StackPanel>().SelectMany(group => group.Children.OfType<Button>())
                .Select(button => button.Name).ToArray();
            Assert(projectOrder.SequenceEqual(new[] { "ExampleButton", "OpenButton", "SaveButton", "SaveAsButton", "ExportButton", "CalculateButton", "ReferenceButton", "RemoveReferenceButton", "UndoReferenceButton" }),
                "Project and execution commands follow the requested order");
            string[] projectLabels = projectBar.Children.OfType<StackPanel>().SelectMany(group => group.Children.OfType<Button>())
                .Select(button => button.Content is StackPanel group ? group.Children.OfType<TextBlock>().Single().Text : (string)button.Content).ToArray();
            Assert(projectLabels.SequenceEqual(new[] { "Nuevo proyecto", "Abrir", "Guardar", "Guardar como…", "Exportar", "Simular", "Fijar como A", "Quitar A…", "Restaurar A" }),
                "Project command labels are complete and untruncated");
            var physicsBar = (WrapPanel)window.FindName("PhysicsBar");
            string[] physicalButtonOrder = physicsBar.Children.OfType<StackPanel>().SelectMany(group => group.Children.OfType<Button>())
                .Select(button => button.Name).ToArray();
            var advancedTab = (TabItem)window.FindName("AdvancedModelTab");
            Assert(((ComboBox)window.FindName("ModelFamily")).IsVisible &&
                advancedTab.Header?.ToString() == "Avanzada" &&
                System.Windows.Automation.AutomationProperties.GetName(advancedTab) == "Configuración avanzada" &&
                ((ComboBox)window.FindName("ModelFamily")).SelectedIndex == 4 &&
                ((ComboBox)window.FindName("BurnLawChoice")).SelectedIndex == 1 &&
                physicalButtonOrder.SequenceEqual(new[] { "ImportIntakeLiftButton", "ImportExhaustLiftButton", "ImportIntakeMapButton", "ImportExhaustMapButton", "ClearDischargeMapsButton", "ViewDischargeMapsButton" }) &&
                ((TextBlock)((StackPanel)((Button)window.FindName("ImportIntakeLiftButton")).Content).Children.OfType<TextBlock>().Single()).Text == "Alzada admisión" &&
                ((TextBlock)((StackPanel)((Button)window.FindName("ImportExhaustLiftButton")).Content).Children.OfType<TextBlock>().Single()).Text == "Alzada escape" &&
                ((TextBlock)((StackPanel)((Button)window.FindName("ImportIntakeMapButton")).Content).Children.OfType<TextBlock>().Single()).Text == "Cd admisión" &&
                ((TextBlock)((StackPanel)((Button)window.FindName("ImportExhaustMapButton")).Content).Children.OfType<TextBlock>().Single()).Text == "Cd escape",
                "Advanced model settings are outside both bars and new motors default to v4 MUSCL with estimated Wiebe");
            var exampleButton = (Button)window.FindName("ExampleButton");
            Assert(exampleButton.Style == window.FindResource("Dino2.Button.Primary") && exampleButton.Foreground == Brushes.White,
                "Example uses the primary blue style with white foreground");
            var referenceButton = (Button)window.FindName("ReferenceButton");
            var referenceIcon = (MahApps.Metro.IconPacks.PackIconMaterial)window.FindName("ReferenceIcon");
            Assert(!referenceButton.IsEnabled && Equals(referenceButton.ToolTip, "Fijar el resultado actual como A") &&
                referenceIcon.Kind == MahApps.Metro.IconPacks.PackIconMaterialKind.PinOutline,
                "A pin starts neutral and disabled without a reference");
            await VerifyGeometry();
            exampleButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert(((TextBlock)window.FindName("Status")).Text.Contains("Proyecto nuevo") && window.PhysicsModelIndex == 8,
                "New project starts with the same 1D model as the default document");
            window.PhysicsModelIndex = 3; // Preserve the original equilibrium test configurations below.
            Field("RpmStart").Text = "2000"; Field("RpmEnd").Text = "4000"; Field("RpmStep").Text = "1000";
            var pending = window.SimulateAsync();
            Assert(!((TabControl)window.FindName("ParameterTabs")).IsEnabled, "Inputs disabled during background calculation");
            await pending;
            Assert(window.CurrentResult?.Points.Count == 3, "3 RPM simulated off the UI thread");
            Assert(window.CurrentResult!.Model==ThermochemicalOptions.EquilibriumModelId&&window.CurrentResult.Points.All(p=>p.Chemistry is not null),"Default model includes species and chemical-energy diagnostics");
            var designWindow = new FourStrokeDesignWindow(window.CurrentResult.Configuration, _ => { });
            designWindow.GenerateForVerification();
            Assert(designWindow.ConfigurationForVerification.IntakeValve.CamDesign is not null &&
                designWindow.ConfigurationForVerification.IntakeValve.LiftProfile is { Count: > 1000 },
                "Cam designer creates a persisted 720° valve trace consumed by the solver");
            designWindow.AnalyzeHeadForVerification();
            Assert(designWindow.ConfigurationForVerification.HeadDesign is not null,
                "Head designer attaches an editable conceptual geometry to the 4T configuration");
            designWindow.Close();
            Assert(Field("Lhv").IsReadOnly,"Reactive heating value is derived, not an independent heat input");
            var a = window.CurrentResult!;
            Assert(referenceButton.IsEnabled, "A pin enables after a current result is available");
            referenceButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert(referenceIcon.Kind == MahApps.Metro.IconPacks.PackIconMaterialKind.Pin &&
                Equals(referenceButton.ToolTip, "La referencia A ya está fijada") &&
                Equals(referenceButton.Foreground, window.FindResource("Dino2.Brushes.Accent")) &&
                Equals(referenceButton.Background, window.FindResource("Dino2.Brushes.AccentSoft")) &&
                Equals(referenceButton.BorderBrush, window.FindResource("Dino2.Brushes.Accent")),
                "A pin becomes active, larger and highlighted when A is retained");
            Field("IntakeLift").Text = "4,0";
            Assert(window.CurrentResult is null && ReferenceEquals(window.OriginalResult, a) && referenceIcon.Kind == MahApps.Metro.IconPacks.PackIconMaterialKind.Pin,
                "Editing invalidates B and preserves immutable A and its pin state");
            Assert(!((Button)window.FindName("ExportButton")).IsEnabled, "Stale results cannot be exported");
            await window.SimulateAsync();
            Assert(window.CurrentResult!.Points[1].BrakePowerW < a.Points[1].BrakePowerW, "Valve lift changes physical simulation");
            Assert(((DataGrid)window.FindName("ComparisonGrid")).Items.Count == 3, "A/B differences visible at matching RPM");
            Capture("4t-curves-ab.png");
            var tabs = (TabControl)window.FindName("AnalysisTabs");
            tabs.SelectedIndex = 2; Capture("4t-comparison.png");
            tabs.SelectedIndex = 3; Capture("4t-cycle.png");
            tabs.SelectedIndex = 0;
            double expected = window.CurrentResult.Points[1].BrakePowerW;
            string file = Path.Combine(output, "4t-ui-project.json");
            window.SaveTo(file); window.LoadFrom(file);
            Assert(window.CurrentResult is null && window.OriginalResult is null && window.HasReferenceAForDisplay &&
                referenceIcon.Kind == MahApps.Metro.IconPacks.PackIconMaterialKind.Pin && !referenceButton.IsEnabled &&
                Equals(referenceButton.ToolTip, "La referencia A ya está fijada"),
                "Loaded project restores the visible A reference before recalculation");
            await window.SimulateAsync();
            Assert(Math.Abs(window.CurrentResult!.Points[1].BrakePowerW - expected) < 1e-9 && window.OriginalResult!.Configuration == a.Configuration,
                "Project reload reproduces B and original A");
            ((Button)window.FindName("RemoveReferenceButton")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert(!window.HasReferenceAForDisplay && referenceIcon.Kind == MahApps.Metro.IconPacks.PackIconMaterialKind.PinOutline &&
                Equals(referenceButton.ToolTip, "Fijar el resultado actual como A"), "Removing A returns the pin to its neutral state");
            Field("Rod").Text = "1"; await window.SimulateAsync();
            Assert(window.CurrentResult is null && ((TextBlock)window.FindName("Status")).Text.StartsWith("No se completó"), "Invalid mechanics rejected visibly");
            window.LoadFrom(file);
            Field("RpmEnd").Text = "6000"; Field("RpmStart").Text = "500"; Field("RpmStep").Text = "100";
            pending = window.SimulateAsync();
            ((Button)window.FindName("CancelButton")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await pending;
            Assert(window.CurrentResult is null && ((TextBlock)window.FindName("Status")).Text.StartsWith("Simulación cancelada"), "Cancellation preserves input and publishes no partial B");
            window.LoadFrom(file); await window.SimulateAsync();
            FourStrokeFiles.Export(Path.Combine(output, "4t-ui.csv"), window.CurrentResult!);
            FourStrokeFiles.ExportComparison(Path.Combine(output, "4t-ui.comparison.csv"), window.OriginalResult!, window.CurrentResult!);
            window.Width = 1080; window.Height = 750; Capture("4t-minimum.png");
            window.Width = 810; window.Height = 520; Capture("4t-toolbar-compact-minimum.png");
            window.Width=1350;window.Height=900;
            var savedOriginal=window.OriginalResult;
            window.PhysicsModelIndex=0;
            await window.SimulateAsync();
            Assert(window.CurrentResult!.Model!=window.OriginalResult!.Model&&ReferenceEquals(window.OriginalResult,savedOriginal),
                "Reference v1 remains selectable while preserving saved original A");
            Assert(((TextBlock)window.FindName("ComparisonNotice")).Text.Contains("modelos diferentes"),"Cross-model A/B cannot masquerade as a mechanical gain");
            window.PhysicsModelIndex=1;
            await window.SimulateAsync();
            Assert(window.CurrentResult!.Model == ThermochemicalOptions.ModelId && window.CurrentResult.Configuration.Thermochemistry!.BurnLaw==BurnLaw.PrescribedWiebe,"Frozen species model supports prescribed reference combustion");
            window.LoadFrom(file);await window.SimulateAsync();
            var parameterTabs=(TabControl)window.FindName("ParameterTabs");
            parameterTabs.SelectedItem = parameterTabs.Items.OfType<TabItem>().Single(tab => Equals(tab.Header, "Evidencia"));
            Capture("stage2-evidence.png");parameterTabs.SelectedIndex=0;
            window.SaveTo(file);
            var ducts = FourStrokeFiles.Load("examples/4t-ducts.json").Current;
            string ductFile = Path.Combine(output, "4t-ui-ducts.json");
            FourStrokeFiles.Save(ductFile, new(ducts with { Speeds = new(4000, 4000, 1) }, null));
            window.LoadFrom(ductFile);
            Assert(window.PhysicsModelIndex == 5 && Field("IntakeDuctLength").IsEnabled, "1D project restores duct model and editable geometry");
            await window.SimulateAsync();
            Assert(window.CurrentResult?.Model == GasPath.ModelId && window.CurrentResult.Points.Single().GasDynamics is not null,
                "1D Windows calculation publishes diagnostics");
            var originalDuct = window.CurrentResult;
            window.KeepOriginal();
            Field("IntakeDuctLength").Text = "550";
            await window.SimulateAsync();
            Assert(ReferenceEquals(window.OriginalResult, originalDuct) &&
                window.CurrentResult!.Points.Single().VolumetricEfficiency != originalDuct!.Points.Single().VolumetricEfficiency,
                "Duct length changes B filling and preserves immutable A");
            tabs.SelectedIndex = 4; Capture("stage4-port-pressure.png");
            tabs.SelectedIndex = 2; Capture("stage4-comparison.png");
            window.SaveTo(ductFile);
            var ductProject = FourStrokeFiles.Load(ductFile);
            Assert(ductProject.Current.Ducts!.Intake.LengthM == .55 && ductProject.Original!.Ducts!.Intake.LengthM == .35,
                "Desktop saves both duct geometries");
            var example = FourStrokeFiles.Load("examples/4t-ducts-muscl-ab.json");
            FourStrokeConfiguration Reduced(FourStrokeConfiguration c, int intakeCells) => c with
            {
                Speeds = new(4000, 4000, 1),
                Ducts = c.Ducts! with { Intake = c.Ducts.Intake with { Cells = intakeCells }, Exhaust = c.Ducts.Exhaust with { Cells = 8 } }
            };
            string musclFile = Path.Combine(output, "4t-ui-muscl.json");
            FourStrokeFiles.Save(musclFile, new(Reduced(example.Current, 12), Reduced(example.Original!, 8)));
            window.LoadFrom(musclFile);
            await window.SimulateAsync();
            Assert(window.PhysicsModelIndex == 7 && window.CurrentResult?.Model == GasPath.MusclModelId, "MUSCL example selects the correct model");
            Assert(((Button)window.FindName("ResolveMeshButton")).IsEnabled, "Equivalent A/B enables resolution check");
            var originalMuscl = window.OriginalResult;
            await window.CheckResolutionAsync(4000);
            Assert(window.Resolution?.Rpm == 4000 && ReferenceEquals(window.OriginalResult, originalMuscl), "Refined A/B preserves original result");
            tabs.SelectedIndex = 2; Capture("stage4-closure-resolution.png");
            tabs.SelectedIndex = 4; Capture("stage4-closure-ports.png");
            string export = Path.Combine(output, "muscl.csv");
            window.ExportTo(export);
            Assert(File.Exists(Path.ChangeExtension(export, ".mesh.json")) &&
                File.ReadAllText(Path.ChangeExtension(export, ".trace.csv")).Contains("intake_flow_kg_s"), "Export includes mesh evidence and valve flows");
            Field("IntakeDuctLength").Text = "540";
            Assert(window.Resolution is null && window.CurrentResult is null, "Editing invalidates resolution and B only");
            Console.WriteLine($"{count}/{count} 4T desktop checks passed.");
        }
        finally { window.Close(); }
    }
}
