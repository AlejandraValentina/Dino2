using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Dino2.Core.FourStroke;
using Dino2.Core.TwoStroke;
using Dino2.Core.Wizard;
using Dino2.Storage;
using Microsoft.Win32;

namespace Dino2.Desktop;

/// <summary>
/// Asistente de creación de motor (WIZ-03): ventana de código puro sobre el modelo inmutable
/// <see cref="WizardSession"/> del Core. Navegación atrás/adelante, pocos campos por pantalla,
/// errores por campo con mensaje accionable y creación de un proyecto editable al completar.
/// No reescribe el Core: sólo presenta, valida el formato y mapea los valores a la configuración.
/// </summary>
public sealed class WizardWindow : Window
{
    private static readonly Dictionary<WizardStep, string> StepNames = new()
    {
        [WizardStep.Template] = "Plantilla",
        [WizardStep.Geometry] = "Geometría",
        [WizardStep.Valvetrain] = "Lumbreras",
        [WizardStep.Intake] = "Admisión",
        [WizardStep.Exhaust] = "Escape",
        [WizardStep.Combustion] = "Combustión",
        [WizardStep.Operating] = "Régimen",
        [WizardStep.Review] = "Revisión",
    };

    // Campos que el modelo exige enteros (válvulas por conducto y régimen RPM).
    private static readonly HashSet<string> IntegerFields = new(StringComparer.Ordinal)
    {
        WizardFields.IntakeValveCount, WizardFields.ExhaustValveCount,
        WizardFields.RpmStart, WizardFields.RpmEnd, WizardFields.RpmStep,
    };

    private WizardSession _session;
    private readonly Dictionary<string, TextBox> _boxes = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _formatErrors = new(StringComparer.Ordinal);

    private RadioButton _fourTRadio = null!;
    private RadioButton _twoTRadio = null!;
    private TextBlock _stepLabel = null!;
    private TextBlock _statusLabel = null!;
    private TextBlock _banner = null!;
    private StackPanel _stepHost = null!;
    private Button _backButton = null!;
    private Button _forwardButton = null!;
    private Button _createButton = null!;
    private RadioButton _guidedMode = null!;
    private RadioButton _advancedMode = null!;
    private bool _isAdvancedMode;

    /// <summary>Ruta del proyecto a crear; nulo = diálogo SaveFileDialog. Las pruebas la sustituyen.</summary>
    internal Func<string>? ProjectPathProvider { get; set; }

    /// <summary>Ventana editora abierta al crear un proyecto; nulo si aún no se crea. Las pruebas la inspeccionan.</summary>
    internal Window? OpenedEditor { get; private set; }

    /// <summary>Sesión actual (inmutable); las pruebas inspeccionan pasos, campos y validaciones.</summary>
    internal WizardSession Session => _session;

    /// <summary>Texto de estado mostrado; las pruebas inspeccionan los mensajes de la guarda de formato.</summary>
    internal string StatusText => _statusLabel.Text;

    /// <summary>Campo editable de un paso; nulo si el paso actual no lo muestra.</summary>
    internal TextBox? Box(string key) => _boxes.TryGetValue(key, out var box) ? box : null;

    private readonly List<string> _combustionOptionLines = new();

    /// <summary>Líneas de dominio/modelos de combustión mostradas en el paso actual; las pruebas las inspeccionan.</summary>
    internal IReadOnlyList<string> CombustionOptionLines => _combustionOptionLines;

    private readonly List<string> _reviewInheritedLines = new();

    /// <summary>
    /// Líneas de secciones heredadas del template Example mostradas en la Revisión (dictamen WIZ-04,
    /// hallazgos 5-6: la herencia se declara con causa, no se calla). Las pruebas las inspeccionan.
    /// </summary>
    internal IReadOnlyList<string> ReviewInheritedLines => _reviewInheritedLines;

    internal bool IsAdvancedMode => _isAdvancedMode;

    internal void SetAdvancedModeForVerification(bool advanced)
    {
        if (advanced) _advancedMode.IsChecked = true;
        else _guidedMode.IsChecked = true;
    }

    public WizardWindow() : this(null) { }

    internal WizardWindow(WizardEngineKind? engine)
    {
        _session = WizardSession.Start(engine ?? WizardEngineKind.FourT);
        NameScope.SetNameScope(this, new NameScope());
        Title = "Dino2 · Asistente de creación";
        Width = 760;
        Height = 660;
        MinWidth = 560;
        MinHeight = 480;
        BuildChrome();
        RebuildStep();
    }

    private void BuildChrome()
    {
        var root = new DockPanel();

        var header = new StackPanel { Margin = new Thickness(16, 14, 16, 6) };
        header.Children.Add(new TextBlock
        {
            Text = "Asistente de creación de motor",
            FontSize = 18,
            FontWeight = FontWeights.SemiBold,
        });
        _stepLabel = new TextBlock { FontSize = 13, Margin = new Thickness(0, 4, 0, 0), Foreground = MutedBrush() };
        header.Children.Add(_stepLabel);
        var mode = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 0) };
        mode.Children.Add(new TextBlock { Text = "Nivel de diseño:", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) });
        _guidedMode = new RadioButton { Content = "Guiado", IsChecked = true, GroupName = "WizardDesignMode", Margin = new Thickness(0, 0, 12, 0) };
        _advancedMode = new RadioButton { Content = "Avanzado", GroupName = "WizardDesignMode", Margin = new Thickness(0, 0, 12, 0) };
        RegisterName("WizardGuidedMode", _guidedMode); RegisterName("WizardAdvancedMode", _advancedMode);
        _guidedMode.Checked += (_, _) => SetAdvancedMode(false);
        _advancedMode.Checked += (_, _) => SetAdvancedMode(true);
        mode.Children.Add(_guidedMode); mode.Children.Add(_advancedMode); header.Children.Add(mode);
        DockPanel.SetDock(header, Dock.Top);
        root.Children.Add(header);

        var nav = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(16, 8, 16, 12) };
        _backButton = NavButton("← Atrás", "WizardBack", Back_Click);
        _forwardButton = NavButton("Adelante →", "WizardForward", Forward_Click);
        _createButton = NavButton("Crear proyecto", "WizardCreate", Create_Click);
        _createButton.Style = PrimaryButtonStyle();
        nav.Children.Add(_backButton);
        nav.Children.Add(_forwardButton);
        nav.Children.Add(_createButton);
        nav.Children.Add(NavButton("Guardar borrador", "WizardSaveDraft", SaveDraft_Click));
        nav.Children.Add(NavButton("Reanudar borrador", "WizardLoadDraft", LoadDraft_Click));
        _statusLabel = new TextBlock
        {
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(12, 0, 0, 0),
            TextWrapping = TextWrapping.Wrap,
            MaxWidth = 240,
        };
        nav.Children.Add(_statusLabel);
        DockPanel.SetDock(nav, Dock.Bottom);
        root.Children.Add(nav);

        var center = new StackPanel { Margin = new Thickness(16, 0, 16, 8) };
        _banner = new TextBlock
        {
            TextWrapping = TextWrapping.Wrap,
            FontSize = 12,
            Margin = new Thickness(0, 0, 0, 8),
            Visibility = Visibility.Collapsed,
        };
        center.Children.Add(_banner);
        _stepHost = new StackPanel();
        center.Children.Add(_stepHost);
        root.Children.Add(new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = center });

        Content = root;
    }

    private Button NavButton(string content, string name, RoutedEventHandler click)
    {
        var button = new Button { Content = content, Margin = new Thickness(0, 0, 8, 0), Padding = new Thickness(12, 6, 12, 6) };
        RegisterName(name, button);
        button.Click += click;
        return button;
    }

    private static Style? PrimaryButtonStyle() =>
        Application.Current?.TryFindResource("Dino2.Button.Primary") as Style;

    private static Brush MutedBrush() =>
        Application.Current?.TryFindResource("Dino2.Brushes.TextMuted") as Brush ?? Brushes.Gray;

    private static Brush ErrorBrush() =>
        Application.Current?.TryFindResource("Dino2.Brushes.Error") as Brush ?? Brushes.Firebrick;

    /// <summary>Reconstruye la pantalla del paso actual: indica paso, campos o revisión, y refresca errores y navegación.</summary>
    private void RebuildStep()
    {
        _boxes.Clear();
        _formatErrors.Clear();
        _combustionOptionLines.Clear();
        _reviewInheritedLines.Clear();
        _stepHost.Children.Clear();
        var step = _session.CurrentStep;
        _stepLabel.Text = $"Paso {(int)step + 1} de 8 · {StepNames[step]}";
        switch (step)
        {
            case WizardStep.Template: BuildTemplate(); break;
            case WizardStep.Review: BuildReview(); break;
            default: BuildFields(step); break;
        }
        UpdateNav();
        RefreshErrors();
    }

    private void BuildTemplate()
    {
        _stepHost.Children.Add(new TextBlock
        {
            Text = "Elegí el tipo de motor. Los valores iniciales son estimados (prior Core); podés editarlos paso a paso y revisar antes de crear.",
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 0, 0, 10),
        });
        bool editable = _session.Status == WizardStatus.Draft;
        _fourTRadio = new RadioButton
        {
            Content = "Monocilíndrico 4 tiempos",
            IsChecked = _session.Engine == WizardEngineKind.FourT,
            IsEnabled = editable,
            Margin = new Thickness(0, 4, 0, 4),
        };
        _twoTRadio = new RadioButton
        {
            Content = "Monocilíndrico 2 tiempos",
            IsChecked = _session.Engine == WizardEngineKind.TwoT,
            IsEnabled = editable,
            Margin = new Thickness(0, 4, 0, 4),
        };
        _stepHost.Children.Add(_fourTRadio);
        _stepHost.Children.Add(_twoTRadio);
    }

    private void BuildFields(WizardStep step)
    {
        _stepHost.Children.Add(new TextBlock
        {
            Text = _isAdvancedMode ? "Avanzado: podés editar los controles tipados de este paso y revisar la configuración heredada." :
                "Guiado: completá los datos principales; lo que no ingreses se heredará del template y se marcará como estimado.",
            TextWrapping = TextWrapping.Wrap, Foreground = MutedBrush(), Margin = new Thickness(0, 0, 0, 8)
        });
        foreach (var (key, field) in _session.FieldsFor(step))
        {
            var label = new Label { Content = LabelFor(key), Padding = new Thickness(0, 8, 0, 2) };
            var box = new TextBox { Text = field.Value.ToString("R", CultureInfo.InvariantCulture) };
            _boxes[key] = box;
            bool integer = IntegerFields.Contains(key);
            box.TextChanged += (_, _) => OnFieldChanged(key, box, integer);
            _stepHost.Children.Add(label);
            _stepHost.Children.Add(box);
            _stepHost.Children.Add(FieldValidation.ErrorLabel(box));
        }
        if (step == WizardStep.Combustion) BuildCombustionOptions();
        if (_isAdvancedMode) BuildAdvancedFields(step);
    }

    /// <summary>
    /// Presenta el dominio de combustible fijo y los modelos de combustión con su estado y causa
    /// (dictamen WIZ-04, hallazgo 2: las opciones bloqueadas se muestran con causa, no se ocultan).
    /// Solo lectura: el flujo no inventa parámetros de modelos que no expone.
    /// </summary>
    private void BuildAdvancedFields(WizardStep step)
    {
        var fields = WizardAdvanced.Fields(_session.Engine).Where(f => f.Step == step).ToArray();
        if (fields.Length == 0) return;
        var panel = new StackPanel { Margin = new Thickness(8) };
        var expander = new Expander { Header = "Parámetros avanzados (SI)", Content = panel, Margin = new Thickness(0, 12, 0, 0) };
        _stepHost.Children.Add(expander);
        panel.Children.Add(new TextBlock { Text = "Opcional: edita parámetros avanzados o importa los de un proyecto del mismo tipo. Las estructuras y listas usan JSON tipado; null desactiva opciones compatibles. Los valores iniciales son estimados.", TextWrapping = TextWrapping.Wrap });
        var import = new Button { Content = "Importar parámetros de este paso", Margin = new Thickness(0, 6, 0, 4) };
        import.Click += (_, _) => ImportAdvanced(step);
        panel.Children.Add(import);
        foreach (var field in fields)
        {
            panel.Children.Add(new Label { Content = field.Label, Padding = new Thickness(0, 8, 0, 2) });
            panel.Children.Add(new TextBlock { Text = WizardAdvanced.TypeHint(field), TextWrapping = TextWrapping.Wrap, Foreground = MutedBrush(), FontSize = 11 });
            var box = new TextBox { Text = WizardAdvanced.Display(_session, field.Key), TextWrapping = TextWrapping.Wrap, AcceptsReturn = true, MaxHeight = 150, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            _boxes[field.Key] = box;
            box.TextChanged += (_, _) =>
            {
                try { _session = WizardAdvanced.Set(_session, field.Key, box.Text); _formatErrors.Remove(field.Key); }
                catch (Exception ex) when (ex is JsonException or ArgumentException or InvalidOperationException) { _formatErrors[field.Key] = ex.Message; }
                RefreshErrors(); UpdateCreateGate();
            };
            panel.Children.Add(box);
            panel.Children.Add(FieldValidation.ErrorLabel(box));
        }
    }

    private void ImportAdvanced(WizardStep step)
    {
        if (!EnsureNoFormatErrors()) return;
        var dialog = new OpenFileDialog { Filter = "Proyecto Dino2 (*.json;*.d4m;*.d2t)|*.json;*.d4m;*.d2t|Todos los archivos|*.*" };
        if (dialog.ShowDialog(this) != true) return;
        try
        {
            object config = _session.Engine == WizardEngineKind.TwoT ? TwoStrokeFiles.Load(dialog.FileName).Current : FourStrokeFiles.Load(dialog.FileName).Current;
            _session = WizardAdvanced.ImportStep(_session, step, config);
            RebuildStep();
            _statusLabel.Text = "Parámetros avanzados importados; comprobá su compatibilidad con la geometría actual.";
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or InvalidDataException or JsonException or UnauthorizedAccessException)
        { _statusLabel.Text = "No se pudo importar: " + ex.Message; }
    }

    private void BuildCombustionOptions()
    {
        _stepHost.Children.Add(new TextBlock
        {
            Text = "Dominio y modelos de la plantilla inicial (edición en Parámetros avanzados):",
            TextWrapping = TextWrapping.Wrap,
            FontSize = 12,
            Margin = new Thickness(0, 14, 0, 4),
            Foreground = MutedBrush(),
        });
        foreach (var option in WizardCombustionOptions.For(_session.Engine))
        {
            var line = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 2) };
            string state = option.State switch
            {
                WizardOption.FixedState => "fijo",
                WizardOption.AvailableState => "disponible",
                _ => "bloqueado",
            };
            line.Text = $"• {option.Label} [{state}] — {option.Reason}";
            if (option.IsBlocked) line.Foreground = MutedBrush();
            _stepHost.Children.Add(line);
            _combustionOptionLines.Add(line.Text);
        }
    }

    private void BuildReview()
    {
        _stepHost.Children.Add(new TextBlock
        {
            Text = "Revisá el estado de validación de cada paso. Crear proyecto exige todos los pasos válidos; los errores se corrigen volviendo atrás.",
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 0, 0, 10),
        });
        foreach (WizardStep step in Enum.GetValues<WizardStep>())
        {
            if (step is WizardStep.Template or WizardStep.Review) continue;
            var validation = _session.ValidationFor(step);
            var line = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 3, 0, 3) };
            if (validation.IsValid)
            {
                line.Text = $"{StepNames[step]}: válido";
            }
            else
            {
                line.Text = $"{StepNames[step]}: " + string.Join(" · ", validation.Errors.Select(error => error.Message));
                line.Foreground = ErrorBrush();
            }
            _stepHost.Children.Add(line);
        }
        BuildInheritedSections();
        foreach (var (key, value) in _session.AdvancedOverrides)
            _stepHost.Children.Add(new TextBlock { Text = $"• {key}: {value.GetRawText()} (editado/importado)", TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 3, 0, 3) });
        _stepHost.Children.Add(new TextBlock { Text = "Procedencia de parámetros guiados:", FontWeight = FontWeights.SemiBold,
            Margin = new Thickness(0, 12, 0, 3) });
        foreach (var entry in _session.Provenance.Values.OrderBy(p => p.Key, StringComparer.Ordinal))
        {
            string reference = string.IsNullOrWhiteSpace(entry.Reference) ? "sin referencia declarada" : entry.Reference;
            string uncertainty = string.IsNullOrWhiteSpace(entry.Uncertainty) ? "" : $" · incertidumbre {entry.Uncertainty}";
            string origin = entry.Origin switch
            {
                ProvenanceOrigin.Measured => "medido",
                ProvenanceOrigin.Estimated => "estimado/ingresado",
                _ => "no declarado"
            };
            _stepHost.Children.Add(new TextBlock { Text = $"• {LabelFor(entry.Key)} = {entry.ValueCanonical.ToString("G6", CultureInfo.InvariantCulture)} {entry.Unit} · {origin} · {reference}{uncertainty}",
                TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 1, 0, 1), Foreground = MutedBrush() });
        }
        _stepHost.Children.Add(new TextBlock
        {
            Text = $"Geometría: bore {Val(WizardFields.Bore):0.####} m · carrera {Val(WizardFields.Stroke):0.####} m · CR {Val(WizardFields.Compression):0.##} · " +
                   $"Régimen {Val(WizardFields.RpmStart):0}–{Val(WizardFields.RpmEnd):0} RPM (paso {Val(WizardFields.RpmStep):0}).",
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 12, 0, 0),
            Foreground = MutedBrush(),
        });
    }

    /// <summary>
    /// Declara las secciones del modelo que el proyecto hereda del template Example sin exponerlas
    /// (dictamen WIZ-04, hallazgos 5-6), con su causa citada de Core (WIZ-01 §4.2: no se ocultan).
    /// Solo lectura: la configuración editable de esas secciones queda en el editor avanzado.
    /// </summary>
    private void BuildInheritedSections()
    {
        _stepHost.Children.Add(new TextBlock
        {
            Text = "Valores iniciales del template Example (antes de las ediciones avanzadas):",
            TextWrapping = TextWrapping.Wrap,
            FontSize = 12,
            Margin = new Thickness(0, 14, 0, 4),
            Foreground = MutedBrush(),
        });
        foreach (var section in WizardInheritedDefaults.For(_session.Engine))
        {
            var line = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 2) };
            line.Text = $"• {section.Label} [{section.Value}] (heredado) — {section.Reason}";
            line.Foreground = MutedBrush();
            _stepHost.Children.Add(line);
            _reviewInheritedLines.Add(line.Text);
        }
    }

    private void OnFieldChanged(string key, TextBox box, bool integer)
    {
        string? formatProblem = FieldValidation.Invariant(box.Text, integer);
        if (formatProblem is not null)
        {
            _formatErrors[key] = formatProblem;
        }
        else
        {
            _formatErrors.Remove(key);
            double value = double.Parse(box.Text.Trim().Replace(',', '.'), CultureInfo.InvariantCulture);
            try
            {
                _session = _session.SetField(key, value).RevalidateAll();
            }
            catch (ArgumentException)
            {
                // El modelo rechaza el valor; el validador de paso lo marcará en RefreshErrors.
            }
        }
        RefreshErrors();
        UpdateCreateGate();
    }

    /// <summary>Refleja los errores frescos del paso actual: mensaje por campo y banner para errores agregados.</summary>
    private void RefreshErrors()
    {
        var validation = _session.ValidationFor(_session.CurrentStep);
        var fieldErrors = new Dictionary<string, string>(StringComparer.Ordinal);
        var aggregate = new List<string>();
        foreach (var error in validation.Errors)
        {
            if (_boxes.ContainsKey(error.Key)) fieldErrors[error.Key] = error.Message;
            else aggregate.Add(error.Message);
        }
        foreach (var (key, box) in _boxes)
        {
            string? message = _formatErrors.TryGetValue(key, out var format) ? format
                : fieldErrors.TryGetValue(key, out var validationMessage) ? validationMessage
                : null;
            FieldValidation.Apply(box, message);
        }
        _banner.Text = string.Join(" ", aggregate);
        _banner.Foreground = ErrorBrush();
        _banner.Visibility = aggregate.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
    }

    private void UpdateNav()
    {
        var step = _session.CurrentStep;
        _backButton.IsEnabled = step != WizardStep.Template;
        _forwardButton.IsEnabled = step != WizardStep.Review;
        _forwardButton.Visibility = step == WizardStep.Review ? Visibility.Collapsed : Visibility.Visible;
        _createButton.Visibility = step == WizardStep.Review ? Visibility.Visible : Visibility.Collapsed;
        UpdateCreateGate();
    }

    private void SetAdvancedMode(bool advanced)
    {
        if (_isAdvancedMode == advanced) return;
        _isAdvancedMode = advanced;
        if (_stepHost is not null) RebuildStep();
    }

    private void UpdateCreateGate() => _createButton.IsEnabled = _formatErrors.Count == 0 && _session.CanCreate;

    /// <summary>
    /// Bloquea navegar, guardar o crear mientras exista texto con formato ilegible: ese texto nunca llegó
    /// al modelo y RebuildStep lo descartaría silenciosamente (dictamen WIZ-03). Muestra el motivo y enfoca
    /// el primer campo marcado. La puerta blanda de valores fuera de rango no se toca.
    /// </summary>
    private bool EnsureNoFormatErrors()
    {
        if (_formatErrors.Count == 0) return true;
        _statusLabel.Text = "Corregí el campo marcado antes de navegar, guardar o crear; el texto no se ha aplicado.";
        foreach (string key in _formatErrors.Keys)
        {
            if (_boxes.TryGetValue(key, out var box))
            {
                box.Focus();
                box.SelectAll();
                break;
            }
        }
        return false;
    }

    private void Back_Click(object sender, RoutedEventArgs e)
    {
        if (!EnsureNoFormatErrors()) return;
        _session = _session.Back();
        RebuildStep();
    }

    private void Forward_Click(object sender, RoutedEventArgs e)
    {
        if (!EnsureNoFormatErrors()) return;
        if (_session.CurrentStep == WizardStep.Template)
        {
            var selected = _twoTRadio.IsChecked == true ? WizardEngineKind.TwoT : WizardEngineKind.FourT;
            // Si cambió el tipo de motor, reinicia el borrador con los defaults del nuevo motor y avanza.
            _session = selected != _session.Engine ? WizardSession.Start(selected).Advance() : _session.Advance();
        }
        else if (_session.CurrentStep == WizardStep.Operating)
        {
            // Al llegar a Revisión revalida fresco los pasos 0..Operating (puerta dura).
            _session = _session.GoToReview();
        }
        else
        {
            _session = _session.Advance();
        }
        RebuildStep();
    }

    private void Create_Click(object sender, RoutedEventArgs e)
    {
        if (!EnsureNoFormatErrors()) return;
        if (!_session.CanCreate)
        {
            _statusLabel.Text = "No se puede crear: hay pasos inválidos. Volvé atrás y corregí los errores.";
            return;
        }
        string? path = ProjectPathProvider?.Invoke();
        if (path is null)
        {
            bool fourT = _session.Engine == WizardEngineKind.FourT;
            var dialog = new SaveFileDialog
            {
                Filter = fourT ? "Proyecto 4T (*.json)|*.json" : "Proyecto 2T (*.json)|*.json",
                FileName = fourT ? "motor-4t.json" : "motor-2t.json",
            };
            if (dialog.ShowDialog(this) != true) return;
            path = dialog.FileName;
        }
        try
        {
            if (_session.Engine == WizardEngineKind.FourT) CreateFourStroke(path);
            else CreateTwoStroke(path);
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or InvalidDataException or UnauthorizedAccessException)
        {
            _statusLabel.Text = "No se completó la creación: " + ex.Message;
        }
    }

    private void CreateFourStroke(string path)
    {
        var config = WizardAdvanced.BuildFour(_session);
        config.Validate();
        FourStrokeFiles.Save(path, new FourStrokeProject(config, null));
        var editor = new FourStrokeWindow();
        editor.LoadFrom(path);
        OpenedEditor = editor;
        editor.Show();
        Close();
    }

    private void CreateTwoStroke(string path)
    {
        var config = WizardAdvanced.BuildTwo(_session);
        config.Validate();
        TwoStrokeFiles.Save(path, new TwoStrokeProject(config, null));
        var editor = new TwoStrokeWindow();
        editor.RestoreProject(TwoStrokeFiles.Load(path));
        OpenedEditor = editor;
        editor.Show();
        Close();
    }

    private double Val(string key)
    {
        // Mismo idiom que el núcleo (WizardSession.cs:66): ?? throw sobre WizardStep?.
        WizardStep owner = WizardFields.StepFor(key) ?? throw new ArgumentException($"Clave desconocida del asistente: {key}", nameof(key));
        return _session.FieldsFor(owner)[key].Value;
    }

    private void SaveDraft_Click(object sender, RoutedEventArgs e)
    {
        if (!EnsureNoFormatErrors()) return;
        try
        {
            WizardSerialization.WriteAtomic(_session, DraftPath());
            _statusLabel.Text = "Borrador guardado.";
        }
        catch (IOException)
        {
            _statusLabel.Text = "No se pudo guardar el borrador.";
        }
    }

    /// <summary>Guarda el borrador en <paramref name="path"/> aplicando la guarda de formato; falso si el
    /// texto ilegible bloquea el guardado (hook de prueba de la regresión WIZ-03).</summary>
    internal bool TrySaveDraft(string path)
    {
        if (!EnsureNoFormatErrors()) return false;
        WizardSerialization.WriteAtomic(_session, path);
        _statusLabel.Text = "Borrador guardado.";
        return true;
    }

    private void LoadDraft_Click(object sender, RoutedEventArgs e)
    {
        string path = DraftPath();
        if (!File.Exists(path))
        {
            _statusLabel.Text = "No hay borrador guardado.";
            return;
        }
        try
        {
            LoadDraft(path);
            _statusLabel.Text = "Borrador reanudado.";
        }
        catch (InvalidDataException)
        {
            _statusLabel.Text = "El borrador guardado está corrupto o es de otro tipo de motor.";
        }
    }

    /// <summary>Guarda la sesión en <paramref name="path"/> de forma atómica (hook de prueba).</summary>
    internal void SaveDraft(string path) => WizardSerialization.WriteAtomic(_session, path);

    /// <summary>Restaura la sesión desde <paramref name="path"/> y reconstruye la pantalla (hook de prueba).</summary>
    internal void LoadDraft(string path)
    {
        _session = WizardSerialization.Load(path);
        RebuildStep();
    }

    private static string DraftPath()
    {
        string directory = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        return Path.Combine(directory, "Dino2", "wizard-draft.json");
    }

    private string LabelFor(string key)
    {
        int dot = key.IndexOf('.');
        string section = dot < 0 ? key : key[..dot];
        string name = dot < 0 ? key : key[(dot + 1)..];
        string label = SectionNames.TryGetValue(section, out var sectionName) ? sectionName : section;
        string unit = UnitFor(key);
        return unit.Length == 0 ? $"{label} {name}" : $"{label} {name} [{unit}]";
    }

    private string UnitFor(string key)
    {
        if (WizardFields.StepFor(key) is not WizardStep owner) return "";
        return _session.FieldsFor(owner).TryGetValue(key, out var field) && field.Unit != "-" ? field.Unit : "";
    }

    private static readonly Dictionary<string, string> SectionNames = new(StringComparer.Ordinal)
    {
        ["geometry"] = "Geometría",
        ["intakeValve"] = "Válvula admisión",
        ["exhaustValve"] = "Válvula escape",
        ["intake"] = "Admisión",
        ["exhaust"] = "Escape",
        ["combustion"] = "Combustión",
        ["speeds"] = "Régimen",
        ["crankcase"] = "Cárter",
        ["tail"] = "Depósito escape",
        ["transfer"] = "Transfer",
        ["reed"] = "Lámina",
    };
}
