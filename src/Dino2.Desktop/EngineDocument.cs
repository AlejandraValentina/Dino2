using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Threading;
using System.Windows.Input;
using MahApps.Metro.Controls;

namespace Dino2.Desktop;

internal sealed record WorkspaceProperty(string Group, string Name, Action Focus, Action? UseAsAxis = null);

/// <summary>
/// Simulador de un tipo de motor. Puede mostrarse como ventana independiente (lo usan las pruebas)
/// o cederle su contenido a <see cref="ShellWindow"/>, que lo aloja junto a los demás motores.
/// </summary>
public class EngineDocument : MetroWindow
{
    private Window? host;
    private string? recoveryPath;
    private Action<string>? reportRecovery;
    private bool checkpointProtected;

    internal void ConfigureRecovery(string module, Func<bool> hasChanges, Action<string> snapshot,
        Action<string> restore, Action<string> report)
    {
        if (Application.Current is not App) return;
        recoveryPath = RecoveryStore.PathFor(module);
        reportRecovery = report;
        bool offered = false;
        var timer = new DispatcherTimer(DispatcherPriority.ApplicationIdle) { Interval = TimeSpan.FromSeconds(12) };
        timer.Tick += (_, _) =>
        {
            if (!offered || !hasChanges() || checkpointProtected) return;
            try { snapshot(recoveryPath); }
            catch (Exception error) when (RecoveryFailure(error))
            { report("No se pudo autoguardar. Guardá el proyecto manualmente. " + error.Message); }
        };
        void Offer()
        {
            if (offered) return;
            offered = true;
            timer.Start();
            if (!File.Exists(recoveryPath)) return;
            if (MessageBox.Show(DialogOwner, "Hay un borrador autoguardado de " + Title + ". ¿Recuperarlo?",
                "Recuperar sesión", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.Yes) != MessageBoxResult.Yes)
            {
                checkpointProtected = true;
                report("El borrador anterior se conserva. Guardá un proyecto nuevo para comenzar otro autoguardado.");
                return;
            }
            try { restore(recoveryPath); report("Borrador recuperado. Usá Guardar para confirmar los cambios."); }
            catch (Exception error) when (RecoveryFailure(error))
            {
                checkpointProtected = true;
                report("No se pudo abrir el borrador. Se conserva en " + recoveryPath + ". " + error.Message);
            }
        }

        Loaded += (_, _) => Offer();
        Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(Offer));
        Closed += (_, _) => timer.Stop();
    }

    internal void ClearRecovery(bool explicitSave = false)
    {
        if (recoveryPath is null || checkpointProtected && !explicitSave) return;
        try
        {
            File.Delete(recoveryPath);
            checkpointProtected = false;
        }
        catch (DirectoryNotFoundException)
        {
            // On first launch there may be no recovery directory or draft to clear.
            checkpointProtected = false;
        }
        catch (Exception error) when (RecoveryFailure(error))
        { reportRecovery?.Invoke("El autoguardado anterior sigue disponible. " + error.Message); }
    }

    private static bool RecoveryFailure(Exception error) =>
        error is IOException or UnauthorizedAccessException or JsonException or ArgumentException or ArithmeticException;

    /// <summary>Ventana dueña de diálogos y mensajes: el shell cuando el documento está alojado.</summary>
    internal Window DialogOwner => host ?? this;

    /// <summary>Raíz visual cedida al shell; nula mientras el documento sea una ventana independiente.</summary>
    internal FrameworkElement? HostedRoot { get; private set; }

    /// <summary>
    /// Entrega el contenido al shell. Conserva el ámbito de nombres para que los enlaces ElementName y
    /// <c>FindName</c> sigan resolviendo, y traslada los comandos de los atajos de teclado a la raíz.
    /// El documento queda como ventana oculta que nunca se muestra.
    /// </summary>
    internal FrameworkElement Detach(Window shell)
    {
        if (HostedRoot is not null) return HostedRoot;
        var root = (FrameworkElement)Content;
        NameScope.SetNameScope(root, NameScope.GetNameScope(this));
        Content = null;
        foreach (CommandBinding binding in CommandBindings.Cast<CommandBinding>().ToArray())
        {
            CommandBindings.Remove(binding);
            root.CommandBindings.Add(binding);
        }
        host = shell;
        return HostedRoot = root;
    }

    /// <summary>Atajos registrados por el documento, para que el shell los reenvíe a la raíz alojada.</summary>
    internal IEnumerable<KeyBinding> Shortcuts => InputBindings.OfType<KeyBinding>();

    /// <summary>
    /// Indica si el documento puede cerrarse. Si hay un cálculo en curso lo cancela y devuelve falso;
    /// si hay cambios sin guardar pide confirmación.
    /// </summary>
    internal virtual bool CanCloseDocument() => true;

    internal virtual WorkspaceTopology? DescribeTopology() => null;

    /// <summary>Resumen permanente del motor (cilindrada, admisión, escape, combustión, subsistemas activos).</summary>
    internal virtual string EngineSummaryText() => "";

    /// <summary>Ítems del panel «Verificar» previo a simular. Solo estado de presentación (Desktop).</summary>
    internal virtual IReadOnlyList<VerificationRow> DescribeVerification() => [];

    /// <summary>Aplica el modo Básico/Avanzado a los editores del documento sin tocar valores.</summary>
    internal virtual void ApplyDisplayMode(bool advanced) { }

    /// <summary>Abre un proyecto/plantilla desde la pantalla inicial como copia editable independiente.</summary>
    internal virtual Task<bool> OpenProjectFileAsync(string path) => Task.FromResult(false);

    internal virtual IEnumerable<WorkspaceProperty> WorkspaceProperties() => [];
    internal event Action? RequestEditorView;
    internal void ShowEditorView() => RequestEditorView?.Invoke();

    internal static void SelectTab(System.Windows.Controls.TabControl tabs, string header)
    {
        var item = tabs.Items.OfType<System.Windows.Controls.TabItem>().FirstOrDefault(t => Equals(t.Header,header));
        if (item is not null) tabs.SelectedItem = item;
        tabs.UpdateLayout();
    }
}
