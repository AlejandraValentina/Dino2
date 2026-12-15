using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Dino2.Desktop;

/// <summary>Una comprobación del panel «Verificar». Estado: Correcta, Advertencia, Bloqueante o Requiere simulación.</summary>
internal sealed record VerificationRow(string State, string Title, string Detail, Action? Focus = null);

internal sealed class VerificationView : UserControl
{
    private static readonly Brush Ok = new SolidColorBrush(Color.FromRgb(0x1E, 0x7A, 0x34));
    private static readonly Brush Warn = new SolidColorBrush(Color.FromRgb(0x9A, 0x6B, 0x00));
    private static readonly Brush Block = new SolidColorBrush(Color.FromRgb(0xB0, 0x23, 0x18));
    private static readonly Brush Info = new SolidColorBrush(Color.FromRgb(0x17, 0x6B, 0x8C));

    private readonly EngineDocument document;
    private readonly StackPanel body = new() { Margin = new Thickness(14) };

    internal VerificationView(EngineDocument document)
    {
        this.document = document;
        var scroll = new ScrollViewer { Content = body, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        Content = scroll;
        Refresh();
    }

    internal void Refresh()
    {
        body.Children.Clear();
        body.Children.Add(new TextBlock
        {
            Text = "Verificar antes de simular", FontSize = 17, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 4)
        });
        body.Children.Add(new TextBlock
        {
            Text = "Comprobaciones con los datos de entrada. Lo que depende del estado calculado durante la " +
                   "simulación se marca «Requiere simulación»: una verificación correcta aquí no declara el " +
                   "modelo completamente dentro de dominio.",
            TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 10),
            Foreground = (Brush)FindResource("Dino2.Brushes.TextMuted")
        });
        IReadOnlyList<VerificationRow> rows;
        try { rows = document.DescribeVerification(); }
        catch (Exception error) { rows = [new("Bloqueante", "No se pudo verificar la configuración", error.Message)]; }
        if (rows.Count == 0)
        {
            body.Children.Add(new TextBlock { Text = "Este documento no aporta comprobaciones previas." });
            return;
        }
        var refresh = new Button { Content = "Volver a verificar", HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 0, 0, 10) };
        refresh.Click += (_, _) => Refresh();
        body.Children.Add(refresh);
        foreach (var row in rows)
        {
            var (mark, brush) = row.State switch
            {
                "Correcta" => ("✓", Ok),
                "Advertencia" => ("⚠", Warn),
                "Bloqueante" => ("⛔", Block),
                _ => ("?", Info)
            };
            var panel = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 3, 0, 3) };
            panel.Children.Add(new TextBlock { Text = mark, Foreground = brush, FontWeight = FontWeights.Bold, Width = 22 });
            var texts = new StackPanel { MaxWidth = 760 };
            texts.Children.Add(new TextBlock
            {
                Text = $"{row.Title}  ·  {row.State}", FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap
            });
            if (!string.IsNullOrWhiteSpace(row.Detail))
                texts.Children.Add(new TextBlock { Text = row.Detail, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 1, 0, 0) });
            panel.Children.Add(texts);
            if (row.Focus is { } focus)
            {
                var go = new Button { Content = "Ir al campo", Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Top };
                go.Click += (_, _) =>
                {
                    document.ShowEditorView();
                    focus();
                };
                panel.Children.Add(go);
            }
            body.Children.Add(panel);
        }
    }
}
