using System.ComponentModel;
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
    private static readonly DependencyPropertyDescriptor TitleDescriptor =
        DependencyPropertyDescriptor.FromProperty(TitleProperty, typeof(Window));

    private static Geometry MakeIcon(string data)
    {
        var geometry = Geometry.Parse(data);
        geometry.Freeze();
        return geometry;
    }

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
            Document.Detach(shell);
            TitleDescriptor.AddValueChanged(Document, (_, _) =>
            {
                PropertyChanged?.Invoke(this, new(nameof(IsDirty)));
                if (shell.Active == Document) shell.Title = Document.Title;
            });
            return Document;
        }
    }

    internal IReadOnlyList<EngineEntry> Entries { get; }
    internal EngineDocument? Active => (EngineNav.SelectedItem as EngineEntry)?.Document;

    public ShellWindow() : this(null) { }

    /// <param name="confirmDiscard">Respuesta automática a las confirmaciones de descarte (pruebas).</param>
    internal ShellWindow(Func<bool>? confirmDiscard)
    {
        InitializeComponent();
        DesktopLayout.Fit(this);
        Entries =
        [
            new("Motor 4T", "Monocilíndrico", MakeIcon("M7 3H17V8H7Z M7 9H17V12H7Z M11 12V15L17 20 M15 18L18 21 M16 19A2 2 0 1 0 20 19A2 2 0 1 0 16 19"), () => new FourStrokeWindow(confirmDiscard)),
            new("Motor 2T", "Láminas · cárter 0D", MakeIcon("M7 3H17V20H7Z M8 9H16 M10 10V13H14V10 M2 11H6 M4 9L6 11L4 13 M22 11H18 M20 9L18 11L20 13"), () => new TwoStrokeWindow()),
            new("Multicilíndrico 4T", "En línea · 2 a 4 cilindros", MakeIcon("M3 4H21 M4 4V15 M9 4V15 M14 4V15 M19 4V15 M5 10H8 M10 10H13 M15 10H18 M6.5 15V19 M5.3 18L6.5 19.5L7.7 18 M11.5 15V19 M10.3 18L11.5 19.5L12.7 18 M16.5 15V19 M15.3 18L16.5 19.5L17.7 18"),
                () => new MulticylinderWindow(confirmDiscard)),
            new("Multicilíndrico 2T", "Cárteres separados", MakeIcon("M3 4H21 M4 4V15 M9 4V15 M14 4V15 M19 4V15 M5 9H8 M10 9H13 M15 9H18 M6.5 11V15 M5.3 13.5L6.5 15L7.7 13.5 M11.5 11V15 M10.3 13.5L11.5 15L12.7 13.5 M16.5 11V15 M15.3 13.5L16.5 15L17.7 13.5 M6.5 15V19 M5.3 18L6.5 19.5L7.7 18 M11.5 15V19 M10.3 18L11.5 19.5L12.7 18 M16.5 15V19 M15.3 18L16.5 19.5L17.7 18"),
                () => new MultiTwoStrokeWindow(confirmDiscard)),
            new("Otto ideal", "Ciclo de referencia", MakeIcon("M4 3V19 M4 19H21 M2.8 5L4 3L5.2 5 M19 17.8L21 19L19 20.2 M8 16V9 C10 9 14 8 17 6 V13 C14 15 10 16 8 16Z"), () => new MainWindow()),
            new("Calibración", "Campañas y diagnóstico", MakeIcon("M3 19V5 M3 19H12 M5 16L7 13L9 14L12 9 M16 5V19 M15 8H21 M17 13H22 M14 17H20 M18.5 7V9 M19.5 12V14 M17 16V18 M5 16A1 1 0 1 0 7 16A1 1 0 1 0 5 16 M8 13A1 1 0 1 0 10 13A1 1 0 1 0 8 13 M11 9A1 1 0 1 0 13 9A1 1 0 1 0 11 9"), () => new CalibrationWindow()),
        ];
        EngineNav.Tag = true;
        EngineNav.ItemsSource = Entries;
        EngineNav.SelectedIndex = 0;
        SizeChanged += (_, _) => CompactNavigation = ActualWidth < CompactBelow;
        Closing += (_, e) =>
        {
            foreach (var entry in Entries)
                if (entry.Document is { } document && !document.CanCloseDocument())
                {
                    e.Cancel = true;
                    EngineNav.SelectedItem = entry;
                    return;
                }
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
            NavPane.Width = value ? 52 : 176;
            NavHeader.Visibility = NavFooter.Visibility = value ? Visibility.Collapsed : Visibility.Visible;
        }
    }

    /// <summary>Muestra el simulador indicado y lo devuelve.</summary>
    internal EngineDocument Select(int index)
    {
        EngineNav.SelectedIndex = index;
        return Active!;
    }

    private void EngineNav_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (EngineNav.SelectedItem is not EngineEntry entry) return;
        var document = entry.Open(this);
        Workspace.Content = document.HostedRoot;
        Title = document.Title;
        // Los atajos del documento se reenvían a su raíz para que funcionen aunque el foco esté en el panel lateral.
        InputBindings.Clear();
        foreach (var shortcut in document.Shortcuts)
            InputBindings.Add(new KeyBinding(shortcut.Command, (KeyGesture)shortcut.Gesture) { CommandTarget = document.HostedRoot });
    }
}
