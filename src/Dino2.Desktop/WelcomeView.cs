using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using MahApps.Metro.Controls;

namespace Dino2.Desktop;

/// <summary>Pantalla inicial: elegir motor, abrir un proyecto reciente o empezar desde una plantilla
/// de `examples/` como copia editable. No inicia ninguna simulación.</summary>
internal sealed class WelcomeView : UserControl
{
    private sealed record ExampleTemplate(string File, string Title, string Detail);

    internal static bool TryFindExamples(out string directory)
    {
        foreach (string start in new[] { AppDomain.CurrentDomain.BaseDirectory, Directory.GetCurrentDirectory() })
        {
            var dir = new DirectoryInfo(start);
            for (int i = 0; i < 8 && dir is not null; i++, dir = dir.Parent)
            {
                string candidate = Path.Combine(dir.FullName, "examples");
                if (File.Exists(Path.Combine(candidate, "2t-125cc.json")) || File.Exists(Path.Combine(candidate, "4t-400cc.json")))
                {
                    directory = candidate;
                    return true;
                }
            }
        }
        directory = "";
        return false;
    }

    private readonly Action<int> openEngine;
    private readonly Action openProject;
    private readonly Action<int> openResearch;
    private readonly Action<string?> openGeneralized;
    private readonly StackPanel recentPanel = new();

    internal WelcomeView(Action<int> openEngine, Action openProject, Action<int> openResearch, Action<string?> openGeneralized)
    {
        this.openEngine = openEngine;
        this.openProject = openProject;
        this.openResearch = openResearch;
        this.openGeneralized = openGeneralized;
        var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        var body = new StackPanel { Margin = new Thickness(22) };
        scroll.Content = body;

        body.Children.Add(new TextBlock { Text = "Dino2", FontSize = 26, FontWeight = FontWeights.SemiBold });
        body.Children.Add(new TextBlock { Text = $"Versión {ProductVersion.FullVersion}", Margin = new Thickness(0, 0, 0, 8),
            Foreground = (Brush)FindResource("Dino2.Brushes.TextMuted") });
        body.Children.Add(new TextBlock
        {
            Text = "Diseño y simulación de motores 2T y 4T. Elegí un motor para empezar o abrí un proyecto existente.",
            TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 14),
            Foreground = (Brush)FindResource("Dino2.Brushes.TextMuted")
        });

        var skip = new CheckBox
        {
            Content = "Abrir directamente el último motor utilizado en la próxima sesión",
            IsChecked = UxPreferences.Current.SkipWelcome, Margin = new Thickness(0, 0, 0, 14)
        };
        skip.Checked += (_, _) => UxPreferences.Current.SetSkipWelcome(true);
        skip.Unchecked += (_, _) => UxPreferences.Current.SetSkipWelcome(false);
        AutomationProperties.SetName(skip, "Abrir directamente el último motor");
        body.Children.Add(skip);

        body.Children.Add(Section("Motores"));
        body.Children.Add(CardRow([
            ("Motor 2T", "Monocilíndrico · láminas, pistón o disco", 1),
            ("Motor 4T", "Monocilíndrico · válvulas y conductos 1D", 0),
            ("Multicilíndrico 2T", "En línea · cárteres separados", 3),
            ("Multicilíndrico 4T", "En línea · 2 a 4 cilindros", 2),
            ("Otto ideal", "Ciclo de referencia", 4),
        ]));

        var generalized = new Button { Content = "Multicilíndrico 4T generalizado · V, W y bóxer",
            HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 4, 0, 8) };
        generalized.Click += (_, _) => openGeneralized(null);
        body.Children.Add(generalized);
        body.Children.Add(recentPanel);
        RefreshRecent();

        body.Children.Add(Section("Plantillas para empezar (copias editables)"));
        body.Children.Add(new TextBlock
        {
            Text = "Abrir una plantilla crea un proyecto nuevo e independiente: guardar no sobrescribe el ejemplo.",
            TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8),
            Foreground = (Brush)FindResource("Dino2.Brushes.TextMuted")
        });
        if (TryFindExamples(out string examples))
        {
            var templates = new[]
            {
                new ExampleTemplate("2t-125cc.json", "2T monocilíndrico · 125 cc", "Admisión por láminas · escape de expansión · caso sintético de referencia"),
                new ExampleTemplate("advanced-aux-directo.json", "2T de competición con escape auxiliar", "Escape auxiliar directo al colector · para comparar con el 2T sencillo"),
                new ExampleTemplate("powervalve-law.json", "2T con powervalve", "Ley de apertura por régimen de la válvula de escape"),
                new ExampleTemplate("boost.json", "2T con boost port", "Canal de sobrealimentación del cárter al cilindro"),
                new ExampleTemplate("4t-400cc.json", "4T monocilíndrico · 400 cc", "Distribución por válvulas · conductos 1D · referencia"),
                new ExampleTemplate("4t-ducts-muscl-ab.json", "4T con conductos MUSCL y comparador A/B", "Para aprender el flujo Fijar como A → editar → comparar"),
                new ExampleTemplate("multi-4t-inline3.json", "4T en línea ×3", "Tres cilindros con colectores y fases de ejemplo"),
                new ExampleTemplate("multi-2t-inline2.json", "2T en línea ×2", "Cárteres separados · escapes independientes"),
                new ExampleTemplate("otto-400cc.json", "Otto ideal de referencia", "Ciclo ideal sin intercambio de gases; solo referencia"),
            };
            foreach (var template in templates)
            {
                string path = Path.Combine(examples, template.File);
                if (!File.Exists(path)) continue;
                var row = new WrapPanel { Margin = new Thickness(0, 2, 0, 2) };
                var open = new Button { Content = "Abrir plantilla: " + template.Title, MinWidth = 340, HorizontalAlignment = HorizontalAlignment.Left };
                open.ToolTip = template.Detail + " (" + path + ")";
                string captured = path;
                open.Click += (_, _) => OpenTemplate(captured);
                row.Children.Add(open);
                row.Children.Add(new TextBlock { Text = "  " + template.Detail, VerticalAlignment = VerticalAlignment.Center });
                body.Children.Add(row);
            }
        }
        else
        {
            body.Children.Add(new TextBlock { Text = "No se encontró la carpeta examples junto a la aplicación." });
        }

        body.Children.Add(Section("Proyecto existente"));
        var openB = new Button { Content = "Abrir proyecto…", HorizontalAlignment = HorizontalAlignment.Left };
        openB.Click += (_, _) => openProject();
        body.Children.Add(openB);

        body.Children.Add(Section("Herramientas de investigación"));
        body.Children.Add(new TextBlock
        {
            Text = "Calibración de campañas y validación experimental: no son motores de trabajo diario.",
            Foreground = (Brush)FindResource("Dino2.Brushes.TextMuted"), Margin = new Thickness(0, 0, 0, 6)
        });
        body.Children.Add(CardRow([
            ("Calibración", "Campañas, residuos e identificabilidad", 5),
            ("Validación experimental", "Comparaciones con banco y procedencia", 6),
        ]));
        Content = scroll;
    }

    private async void OpenTemplate(string path)
    {
        int engine = EngineForExample(Path.GetFileName(path));
        openEngine(engine);
        // La shell crea el documento al seleccionarlo; la apertura completa la resuelve el llamador vía evento.
        TemplateRequested?.Invoke(path, engine);
        await Task.CompletedTask;
    }

    private async void OpenRecent(string path)
    {
        if (Path.GetExtension(path).Equals(".d4m", StringComparison.OrdinalIgnoreCase))
        {
            openGeneralized(path);
            return;
        }
        int engine = EngineForProject(path);
        openEngine(engine);
        TemplateRequested?.Invoke(path, engine);
        await Task.CompletedTask;
    }

    internal void RefreshRecent()
    {
        recentPanel.Children.Clear();
        var recent = UxPreferences.Current.RecentProjects.Where(File.Exists).ToArray();
        if (recent.Length == 0) return;
        recentPanel.Children.Add(Section("Proyectos recientes"));
        foreach (string path in recent)
        {
            var button = new Button { Content = Path.GetFileName(path), ToolTip = path,
                HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 2, 0, 2) };
            button.Click += (_, _) => OpenRecent(path);
            recentPanel.Children.Add(button);
        }
    }

    internal event Action<string, int>? TemplateRequested;

    internal static int EngineForExample(string file) => file switch
    {
        var f when f.StartsWith("multi-2t", StringComparison.OrdinalIgnoreCase) => 3,
        var f when f.StartsWith("multi-4t", StringComparison.OrdinalIgnoreCase) => 2,
        var f when f.StartsWith("otto", StringComparison.OrdinalIgnoreCase) => 4,
        var f when f.StartsWith("4t", StringComparison.OrdinalIgnoreCase) => 0,
        _ => 1
    };

    private static int EngineForProject(string path) => EngineForExample(Path.GetFileName(path));

    private TextBlock Section(string text) => new()
    {
        Text = text, FontSize = 15, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 12, 0, 6)
    };

    private UIElement CardRow(IReadOnlyList<(string Title, string Detail, int Index)> cards)
    {
        var row = new WrapPanel();
        foreach (var (title, detail, index) in cards)
        {
            var button = new Button { Margin = new Thickness(0, 0, 8, 8), Padding = new Thickness(14, 10, 14, 10), MinWidth = 190 };
            var panel = new StackPanel();
            panel.Children.Add(new TextBlock { Text = title, FontWeight = FontWeights.SemiBold, FontSize = 14 });
            panel.Children.Add(new TextBlock { Text = detail, FontSize = 11, Foreground = (Brush)FindResource("Dino2.Brushes.TextMuted") });
            button.Content = panel;
            AutomationProperties.SetName(button, title);
            if (index <= 4) button.Click += (_, _) => openEngine(index);
            else button.Click += (_, _) => openResearch(index);
            row.Children.Add(button);
        }
        return row;
    }

    internal static void OpenDocsFolder()
    {
        string? docs = DocsDirectory();
        if (docs is not null) Process.Start(new ProcessStartInfo("explorer.exe", $"\"{docs}\"") { UseShellExecute = true });
    }

    internal static string? DocsDirectory()
    {
        var dir = new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory);
        for (int i = 0; i < 8 && dir is not null; i++, dir = dir.Parent)
        {
            string candidate = Path.Combine(dir.FullName, "docs");
            if (File.Exists(Path.Combine(candidate, "manual-desktop.md"))) return candidate;
        }
        return null;
    }
}

internal sealed class HelpWindow : MetroWindow
{
    internal HelpWindow()
    {
        Title = $"Ayuda · {ProductVersion.SidebarLabel}";
        Width = 560;
        SizeToContent = SizeToContent.Height;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        var body = new StackPanel { Margin = new Thickness(18) };
        body.Children.Add(new TextBlock { Text = "Cómo leer los modelos en Dino2", FontSize = 17, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 8) });
        foreach (string text in new[]
        {
            "Predeterminado: la opción activa al abrir un motor nuevo. Es el camino recomendado para empezar.",
            "Alternativo: modelos verificados que se eligen explícitamente (por ejemplo, otro esquema de conductos o el barrido jet–masa).",
            "Experimental: modelos en desarrollo (perfiles derivados, lámina modal, turbulenta MK). Pueden aparecer como advertencia al verificar.",
            "Bloqueado para simulación normal: modelos presentes solo como referencia de investigación (por ejemplo, el banco de entrainment).",
            "Fuera de dominio, no convergió y fallo numérico son estados distintos: el panel Verificar y la pestaña Curvas indican cuál ocurrió y dónde corregirlo.",
            "El modo Básico oculta parámetros avanzados sin cambiar ningún valor; el buscador de parámetros y el Árbol del proyecto llevan directamente a cualquier campo.",
            "Las unidades de entrada se muestran junto a cada campo; las de los gráficos se eligen en Configuración. La precisión guardada en los archivos no cambia con el modo de vista.",
        })
        {
            body.Children.Add(new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 6) });
        }
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 0) };
        var manual = new Button { Content = "Abrir el manual local", Margin = new Thickness(0, 0, 8, 0) };
        manual.Click += (_, _) =>
        {
            string? docs = WelcomeView.DocsDirectory();
            if (docs is not null) Process.Start(new ProcessStartInfo(Path.Combine(docs, "manual-desktop.md")) { UseShellExecute = true });
            else MessageBox.Show(this, "No se encontró docs/manual-desktop.md junto a la aplicación.", "Ayuda", MessageBoxButton.OK, MessageBoxImage.Warning);
        };
        var close = new Button { Content = "Cerrar", IsCancel = true, IsDefault = true };
        close.Click += (_, _) => Close();
        buttons.Children.Add(manual);
        buttons.Children.Add(close);
        body.Children.Add(buttons);
        Content = body;
    }
}
