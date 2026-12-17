using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using MahApps.Metro.Controls;

namespace Dino2.Desktop;

/// <summary>
/// Ventana principal. Aloja los simuladores de cada motor y alterna entre ellos desde el panel lateral.
/// Cada simulador se crea al elegirlo por primera vez y conserva su estado al cambiar de motor.
/// </summary>
public partial class ShellWindow : MetroWindow
{
    private GeneralizedMulticylinderWindow? generalizedMulticylinderWindow;
    private static readonly DependencyPropertyDescriptor TitleDescriptor =
        DependencyPropertyDescriptor.FromProperty(TitleProperty, typeof(Window));

    internal sealed class EngineEntry(string label, string detail, Geometry icon, Func<EngineDocument> create)
        : INotifyPropertyChanged
    {
        public string Label { get; } = label;
        public string Detail { get; } = detail;
        public Geometry Icon { get; } = icon;
        /// <summary>Los documentos marcan los cambios sin guardar con un asterisco final en el título.</summary>
        public bool IsDirty => Document?.Title.EndsWith('*') == true;
        internal EngineDocument? Document { get; private set; }
        public event PropertyChangedEventHandler? PropertyChanged;

        internal EngineDocument Open(ShellWindow shell)
        {
            if (Document is not null) return Document;
            Document = create();
            Document.ApplyDisplayMode(UxPreferences.Current.AdvancedMode);
            Document.Detach(shell);
            LinkCycle(Document);
            Document.RequestEditorView += () => shell.ShowEditor_Click(shell,new RoutedEventArgs());
            if (Document is TwoStrokeWindow or MultiTwoStrokeWindow or MulticylinderWindow)
                foreach (var plot in Descendants(Document.HostedRoot!).OfType<ScientificPlot>())
                    plot.UseSharedUnitPreferences = true;
            TitleDescriptor.AddValueChanged(Document, (_, _) =>
            {
                PropertyChanged?.Invoke(this, new(nameof(IsDirty)));
                if (shell.Active == Document) shell.Title = $"{Document.Title} · {ProductVersion.FullVersion}";
            });
            return Document;
        }
    }

    private static IEnumerable<DependencyObject> Descendants(DependencyObject parent)
    {
        foreach (var item in LogicalTreeHelper.GetChildren(parent).OfType<DependencyObject>())
        {
            yield return item;
            foreach (var child in Descendants(item)) yield return child;
        }
    }

    private static void LinkCycle(EngineDocument doc)
    {
        var (plotName, tabsName, rpmName) = doc switch
        {
            TwoStrokeWindow => ("PowerPlot","Analysis","TraceRpm"),
            MultiTwoStrokeWindow => ("PowerPlot","Pages","CycleRpm"),
            MulticylinderWindow => ("MultiPower","Pages","MultiRpm"),
            _ => ("","","")
        };
        if (plotName.Length == 0 || doc.FindName(plotName) is not ScientificPlot plot ||
            doc.FindName(tabsName) is not TabControl tabs || doc.FindName(rpmName) is not ComboBox rpm) return;
        plot.SelectReferenceOnClick = true;
        plot.ReferenceRequested += value =>
        {
            int[] speeds = rpm.Items.OfType<int>().ToArray();
            if (speeds.Length == 0) return;
            rpm.SelectedItem = speeds.MinBy(speed => Math.Abs(speed-value));
            tabs.SelectedIndex = doc is TwoStrokeWindow ? 3 : 2;
        };
    }

    private readonly Dictionary<EngineDocument, FrameworkElement> projects = [];
    private readonly WelcomeView welcome;
    private readonly System.Windows.Threading.DispatcherTimer summaryTimer;
    private double inspectorWidth = 220;
    private const string LayoutFile = "workspace-layout";
    private const double ExpandedNavigationWidth = 232;
    private sealed record WorkspaceLayout(bool Visible, double Width);

    internal IReadOnlyList<EngineEntry> Entries { get; }
    internal EngineDocument? Active => (EngineNav.SelectedItem as EngineEntry)?.Document;

    public ShellWindow() : this(null) { }

    /// <param name="confirmDiscard">Respuesta automática a las confirmaciones de descarte (pruebas).</param>
    internal ShellWindow(Func<bool>? confirmDiscard)
    {
        InitializeComponent();
        NavFooter.Text = ProductVersion.SidebarLabel;
        System.Windows.Automation.AutomationProperties.SetName(NavFooter, ProductVersion.SidebarLabel);
        Title = $"Dino2 · {ProductVersion.FullVersion}";
        NavPane.Width = ExpandedNavigationWidth;
        DesktopLayout.Fit(this);
        Entries =
        [
            new("Motor 4T", "Monocilíndrico", SidebarIcons.Motor4T, () => new FourStrokeWindow(confirmDiscard)),
            new("Motor 2T", "Láminas · cárter 0D", SidebarIcons.Motor2T, () => new TwoStrokeWindow()),
            new("Multicilíndrico 4T", "En línea · 2 a 4 cilindros", SidebarIcons.Multi4T,
                () => new MulticylinderWindow(confirmDiscard)),
            new("Multicilíndrico 2T", "Cárteres separados", SidebarIcons.Multi2T,
                () => new MultiTwoStrokeWindow(confirmDiscard)),
            new("Otto ideal", "Ciclo de referencia", SidebarIcons.Otto, () => new MainWindow()),
            new("Calibración", "Campañas y diagnóstico", SidebarIcons.Calibration, () => new CalibrationWindow()),
            new("Validación", "Comparación con banco", SidebarIcons.Validation,
                () => new ExperimentalValidationWindow()),
        ];
        EngineNav.Tag = true;
        EngineNav.ItemsSource = Entries;
        welcome = new WelcomeView(
            index => { EngineNav.SelectedIndex = index; },
            () => MenuOpen_Click(this, new RoutedEventArgs()),
            index => { EngineNav.SelectedIndex = index; }, ShowGeneralizedMulticylinder);
        welcome.TemplateRequested += async (path, _) =>
        {
            if (Active is not { } document) return;
            try
            {
                await document.OpenProjectFileAsync(path);
                UxPreferences.Current.AddRecent(path);
                UpdateEngineSummary();
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or System.Text.Json.JsonException or ArgumentException)
            {
                MessageBox.Show(this, "No se pudo abrir la plantilla:\n" + error.Message, "Plantilla", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        };
        AdvancedModeItem.IsChecked = UxPreferences.Current.AdvancedMode;
        if (UxPreferences.Current.SkipWelcome && Application.Current is App)
        {
            EngineNav.SelectedIndex = UxPreferences.Current.LastEngine;
        }
        else if (Application.Current is App)
        {
            ShowWelcomeView();
        }
        else
        {
            EngineNav.SelectedIndex = 0;
        }
        UxPreferences.Current.Changed += (_, _) =>
        {
            AdvancedModeItem.IsChecked = UxPreferences.Current.AdvancedMode;
            foreach (var entry in Entries) entry.Document?.ApplyDisplayMode(UxPreferences.Current.AdvancedMode);
        };
        summaryTimer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(800) };
        summaryTimer.Tick += (_, _) => UpdateEngineSummary();
        summaryTimer.Start();
        ProjectTree.SelectedItemChanged += (_, e) =>
        {
            if (e.NewValue is TreeViewItem { Tag: Action navigate }) navigate();
        };
        if (Application.Current is App)
        {
            try
            {
                string path = RecoveryStore.PathFor(LayoutFile);
                if (File.Exists(path))
                {
                    var layout = RecoveryStore.Read<WorkspaceLayout>(path);
                    if (double.IsFinite(layout.Width)) inspectorWidth = Math.Clamp(layout.Width, 150, 420);
                    if (layout.Visible) ShowTree(true);
                }
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Text.Json.JsonException) { }
        }
        SizeChanged += (_, _) => CompactNavigation = ActualWidth < CompactBelow;
        Closing += (_, e) =>
        {
            foreach (var panel in projects.Values.OfType<EngineWorkspace.ISession>())
                if (!panel.CanClose()) { e.Cancel = true; return; }
            foreach (var entry in Entries)
                if (entry.Document is { } document && !document.CanCloseDocument())
                {
                    e.Cancel = true;
                    EngineNav.SelectedItem = entry;
                    return;
                }
        };
        Closed += (_, _) =>
        {
            foreach (var panel in projects.Values.OfType<EngineWorkspace.ISession>()) panel.FinishClose();
            foreach (var entry in Entries) entry.Document?.ClearRecovery();
            if (Application.Current is not App) return;
            try
            {
                bool visible = InspectorColumn.ActualWidth > 0;
                RecoveryStore.Write(RecoveryStore.PathFor(LayoutFile),
                    new WorkspaceLayout(visible, visible ? InspectorColumn.ActualWidth : inspectorWidth));
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { System.Diagnostics.Trace.WriteLine(e.Message); }
        };
    }

    /// <summary>Ancho de ventana por debajo del cual el panel lateral muestra solo íconos.</summary>
    internal const double CompactBelow = 1200;

    /// <summary>Panel lateral reducido a íconos; el nombre de cada motor queda en su ayuda emergente.</summary>
    internal bool CompactNavigation
    {
        get => EngineNav.Tag is false;
        set
        {
            if (CompactNavigation == value) return;
            EngineNav.Tag = !value;
            NavPane.Width = value ? 54 : ExpandedNavigationWidth;
            NavHeader.Visibility = NavFooter.Visibility = value ? Visibility.Collapsed : Visibility.Visible;
        }
    }

    /// <summary>Muestra el simulador indicado y lo devuelve.</summary>
    internal EngineDocument Select(int index)
    {
        EngineNav.SelectedIndex = index;
        return Active!;
    }

    private void Settings_Click(object sender, RoutedEventArgs e)
    {
        new SettingsWindow { Owner = this }.ShowDialog();
    }

    private void DesignTools_Click(object sender, RoutedEventArgs e)
    {
        var window = new DesignToolsWindow(
            () => Active is TwoStrokeWindow two ? two.CurrentConfiguration() : null,
            cfg =>
            {
                if (Active is TwoStrokeWindow two)
                    two.RestoreProject(two.WorkspaceSnapshot() with { Current = cfg });
            })
        { Owner = this };
        window.ShowDialog();
    }

    private void GeneralizedMulticylinder_Click(object sender, RoutedEventArgs e) => ShowGeneralizedMulticylinder(null);

    private void GeneralizedTwoStroke_Click(object sender, RoutedEventArgs e)
    {
        if (OwnedWindows.OfType<SharedCrankcaseWindow>().FirstOrDefault() is { } existing)
        {
            existing.Activate();
            return;
        }
        new SharedCrankcaseWindow { Owner = this }.Show();
    }

    private void ShowGeneralizedMulticylinder(string? path)
    {
        if (generalizedMulticylinderWindow is { IsLoaded: true })
        {
            generalizedMulticylinderWindow.Activate();
            if (path is not null) generalizedMulticylinderWindow.OpenProjectFromPath(path);
            return;
        }
        generalizedMulticylinderWindow = new GeneralizedMulticylinderWindow { Owner = this };
        generalizedMulticylinderWindow.Closed += (_, _) => generalizedMulticylinderWindow = null;
        generalizedMulticylinderWindow.Show();
        if (path is not null) generalizedMulticylinderWindow.OpenProjectFromPath(path);
    }

    private void EngineNav_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (EngineNav.SelectedItem is not EngineEntry entry) return;
        var document = entry.Open(this);
        Workspace.Content = document.HostedRoot;
        ShowEditor_Click(this, new RoutedEventArgs());
        ShowTopologyButton.IsEnabled = ShowProjectButton.IsEnabled = ShowVerifyButton.IsEnabled = ShowTreeButton.IsEnabled =
            document is FourStrokeWindow or TwoStrokeWindow or MulticylinderWindow or MultiTwoStrokeWindow;
        UxPreferences.Current.SetLastEngine(Entries.ToList().IndexOf(entry));
        RebuildProjectTree();
        UpdateEngineSummary();
        Title = $"{document.Title} · {ProductVersion.FullVersion}";
        // Los atajos del documento se reenvían a su raíz para que funcionen aunque el foco esté en el panel lateral.
        InputBindings.Clear();
        foreach (var shortcut in document.Shortcuts)
            InputBindings.Add(new KeyBinding(shortcut.Command, (KeyGesture)shortcut.Gesture) { CommandTarget = document.HostedRoot });
    }
    private void ShowTree_Click(object sender, RoutedEventArgs e)
    {
        bool visible = InspectorColumn.Width.Value > 0;
        if (visible) inspectorWidth = InspectorColumn.ActualWidth;
        ShowTree(!visible);
    }

    private void ShowTree(bool visible)
    {
        InspectorColumn.Width = new GridLength(visible ? Math.Clamp(inspectorWidth, 150, 420) : 0);
        InspectorHandle.Width = new GridLength(visible ? 5 : 0);
    }

    private void ShowEditor_Click(object sender, RoutedEventArgs e)
    {
        IntegratedWorkspace.Visibility = Visibility.Collapsed;
        Workspace.Visibility = Visibility.Visible;
    }

    private void ShowWelcomeView()
    {
        ShowTreeButton.IsEnabled = ShowTopologyButton.IsEnabled = ShowVerifyButton.IsEnabled =
            ShowProjectButton.IsEnabled = false;
        EngineNav.SelectedIndex = -1;
        welcome.RefreshRecent();
        Workspace.Content = welcome;
        IntegratedWorkspace.Visibility = Visibility.Collapsed;
        Workspace.Visibility = Visibility.Visible;
        EngineSummaryBar.Visibility = Visibility.Collapsed;
        Title = $"Dino2 · {ProductVersion.FullVersion} · Inicio";
    }

    private void Home_Click(object sender, RoutedEventArgs e) => ShowWelcomeView();

    private void ShowVerify_Click(object sender, RoutedEventArgs e)
    {
        if (Active is not { } doc) return;
        IntegratedWorkspace.Content = new VerificationView(doc);
        Workspace.Visibility = Visibility.Collapsed;
        IntegratedWorkspace.Visibility = Visibility.Visible;
    }

    private void UpdateEngineSummary()
    {
        if (Active is null) { EngineSummaryBar.Visibility = Visibility.Collapsed; return; }
        EngineSummaryBar.Visibility = Visibility.Visible;
        string text = "";
        try { text = Active.EngineSummaryText() ?? ""; }
        catch (Exception error) when (error is ArgumentException or ArithmeticException) { text = ""; }
        if (string.IsNullOrWhiteSpace(text))
        {
            foreach (string key in new[] { "GeometrySummary", "Summary" })
                if (Active.HostedRoot?.FindName(key) is TextBlock block && !string.IsNullOrWhiteSpace(block.Text))
                { text = block.Text; break; }
        }
        EngineSummaryText.Text = string.IsNullOrWhiteSpace(text)
            ? "Resumen del motor: sin datos todavía."
            : text + (UxPreferences.Current.AdvancedMode ? "" : "  ·  Modo Básico");
    }

    private Button? FindDocumentButton(string automationId)
    {
        if (Active?.HostedRoot is not { } root) return null;
        Button? found = null;
        void Search(DependencyObject node)
        {
            foreach (var child in LogicalTreeHelper.GetChildren(node).OfType<DependencyObject>())
            {
                if (found is not null) return;
                if (child is Button button && button.Name == automationId) { found = button; return; }
                Search(child);
            }
        }
        Search(root);
        return found;
    }

    private bool InvokeDocumentButton(params string[] automationIds)
    {
        foreach (string id in automationIds)
        {
            if (FindDocumentButton(id) is { IsEnabled: true } button)
            {
                button.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
                return true;
            }
        }
        return false;
    }

    private void MenuOpen_Click(object sender, RoutedEventArgs e)
    {
        if (Active is null) { EngineNav.SelectedIndex = UxPreferences.Current.LastEngine; }
        if (!InvokeDocumentButton("OpenTwoStroke", "OpenButton", "OpenMultiButton", "OpenMultiTwoButton"))
            MessageBox.Show(this, "Seleccioná primero un motor en el panel lateral.", "Abrir proyecto", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private void MenuSave_Click(object sender, RoutedEventArgs e)
    {
        if (!InvokeDocumentButton("SaveTwoStroke", "SaveButton", "SaveMultiButton", "SaveMultiTwoButton"))
            InvokeDocumentButton("SaveAsTwoStroke", "SaveAsButton");
    }

    private void MenuSaveAs_Click(object sender, RoutedEventArgs e) =>
        InvokeDocumentButton("SaveAsTwoStroke", "SaveAsButton");

    private void MenuExit_Click(object sender, RoutedEventArgs e) => Close();

    private void MenuFind_Click(object sender, RoutedEventArgs e)
    {
        ShowTree(true);
        ShowEditor_Click(this, new RoutedEventArgs());
        ParameterQuery.Focus();
        ParameterQuery.SelectAll();
    }

    private void MenuAdvancedMode_Click(object sender, RoutedEventArgs e)
    {
        UxPreferences.Current.SetAdvancedMode(!UxPreferences.Current.AdvancedMode);
    }

    private void MenuHelp_Click(object sender, RoutedEventArgs e) => new HelpWindow { Owner = this }.ShowDialog();

    private void MenuManual_Click(object sender, RoutedEventArgs e)
    {
        string? docs = WelcomeView.DocsDirectory();
        if (docs is null)
        {
            MessageBox.Show(this, "No se encontró docs/manual-desktop.md junto a la aplicación.", "Manual", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Path.Combine(docs, "manual-desktop.md")) { UseShellExecute = true });
    }

    private void MenuDocs_Click(object sender, RoutedEventArgs e) => WelcomeView.OpenDocsFolder();

    private void MenuAbout_Click(object sender, RoutedEventArgs e) =>
        MessageBox.Show(this, $"Dino2 {ProductVersion.FullVersion}\nCommit: {ProductVersion.Commit ?? "no disponible"}\n" +
            "Motores 2T/4T monocilíndricos y multicilíndricos, Otto ideal, calibración y validación experimental.\n" +
            "La predicción absoluta de motores reales sigue sin validación experimental; la aplicaci\u00f3n lo indica en cada motor.",
            "Acerca de Dino2", MessageBoxButton.OK, MessageBoxImage.Information);

    private void ShowTopology_Click(object sender,RoutedEventArgs e)
    {
        if (Active is not { } doc) return;
        try
        {
            if (doc.DescribeTopology() is not { } topology) return;
            IntegratedWorkspace.Content = new WorkspaceTopologyView(topology, group =>
            {
                ShowEditor_Click(this,new RoutedEventArgs());
                foreach (string key in new[] { "ParameterTabs","ParametersGroup","EditorGroups","Editor" })
                    if (doc.FindName(key) is System.Windows.Controls.Primitives.Selector selector)
                    {
                        var item = selector.Items.Cast<object>().FirstOrDefault(x => Equals(x is TabItem tab ? tab.Header : x,group));
                        if (item is not null) selector.SelectedItem = item;
                        break;
                    }
            });
        }
        catch (ArgumentException error)
        {
            IntegratedWorkspace.Content = new TextBlock { Text = error.Message, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(14) };
        }
        Workspace.Visibility = Visibility.Collapsed;
        IntegratedWorkspace.Visibility = Visibility.Visible;
    }

    private void ShowProject_Click(object sender, RoutedEventArgs e)
    {
        if (Active is not { } doc) return;
        if (doc is FourStrokeWindow)
        {
            ShowEditor_Click(this, e);
            if (doc.FindName("AnalysisTabs") is TabControl tabs) tabs.SelectedItem = doc.FindName("WorkshopTab");
            return;
        }
        if (!projects.TryGetValue(doc, out var panel))
        {
            if (EngineWorkspace.Create(doc) is not { } created) return;
            projects.Add(doc, panel = created);
        }
        IntegratedWorkspace.Content = panel;
        Workspace.Visibility = Visibility.Collapsed;
        IntegratedWorkspace.Visibility = Visibility.Visible;
    }

    private void ParameterQuery_Changed(object sender, TextChangedEventArgs e) => RebuildProjectTree();

    private void RebuildProjectTree()
    {
        if (ProjectTree is null || Active is not { } doc) return;
        string query = ParameterQuery.Text.Trim();
        var root = new TreeViewItem { Header = (EngineNav.SelectedItem as EngineEntry)?.Label ?? "Proyecto", IsExpanded = true };
        var geometry = new TreeViewItem { Header = "Motor y componentes", IsExpanded = true };
        var outputs = new TreeViewItem { Header = "Configuración y análisis", IsExpanded = true };
        ProjectTree.Items.Clear();
        ProjectTree.Items.Add(root);
        root.Items.Add(geometry);
        root.Items.Add(outputs);
        if (ShowProjectButton.IsEnabled)
            root.Items.Add(new TreeViewItem { Header = "Proyecto y variantes", Tag = (Action)(() => ShowProject_Click(this,new RoutedEventArgs())) });
        void Add(ItemsControl tree, SelectorAdapter selector)
        {
            foreach (object item in selector.Items)
            {
                string name = item is TabItem tab ? tab.Header?.ToString() ?? "" : item.ToString() ?? "";
                if (!name.Contains(query,StringComparison.CurrentCultureIgnoreCase)) continue;
                tree.Items.Add(new TreeViewItem { Header = name, Tag = (Action)(() =>
                {
                    ShowEditor_Click(this,new RoutedEventArgs());
                    selector.Select(item);
                })});
            }
        }
        foreach (string key in new[] { "ParameterTabs", "ParametersGroup", "EditorGroups", "Editor" })
        {
            if (doc.FindName(key) is System.Windows.Controls.Primitives.Selector selector)
            { Add(geometry,new(selector.Items,item => selector.SelectedItem = item)); break; }
        }
        if (query.Length > 0)
        {
            var fields = new TreeViewItem { Header = "Propiedades encontradas", IsExpanded = true };
            foreach (var property in doc.WorkspaceProperties().Where(p => p.Name.Contains(query,StringComparison.CurrentCultureIgnoreCase) ||
                p.Group.Contains(query,StringComparison.CurrentCultureIgnoreCase)))
            {
                var item = new TreeViewItem { Header = property.Name, ToolTip = property.Group, Tag = (Action)(() =>
                {
                    ShowEditor_Click(this,new RoutedEventArgs());
                    property.Focus();
                }) };
                if (property.UseAsAxis is { } use)
                {
                    var menu = new ContextMenu();
                    var axis = new MenuItem { Header = "Usar como primer eje del estudio" };
                    axis.Click += (_,_) => { ShowEditor_Click(this,new RoutedEventArgs()); use(); };
                    menu.Items.Add(axis);
                    item.ContextMenu = menu;
                }
                fields.Items.Add(item);
            }
            if (fields.Items.Count > 0) root.Items.Add(fields);
        }
        foreach (string key in new[] { "AnalysisTabs", "Analysis", "Pages", "CalibrationPages" })
        {
            if (doc.FindName(key) is TabControl selector)
            { Add(outputs,new(selector.Items,item => selector.SelectedItem = item)); break; }
        }
    }

    private sealed record SelectorAdapter(ItemCollection Items, Action<object> Select);

}
