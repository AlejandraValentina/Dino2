using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using Dino2.Core.FourStroke;
using Dino2.Core.Multicylinder;
using Dino2.Core.TwoStroke;

namespace Dino2.Desktop;

internal sealed record WorkspaceComponent(string Name, string Detail, string EditorGroup);

internal sealed record WorkspaceTopology(string Title, string Description, IReadOnlyList<WorkspaceComponent> Flow,
    IReadOnlyList<WorkspaceComponent> Controls)
{
    internal static WorkspaceTopology Four(FourStrokeConfiguration config, MultiConfiguration? network = null)
    {
        string geometry = network is null ? "Geometría" : "Motor";
        string ducts = network?.Manifolds is not null ? "Colectores" : network is not null ? "Ramales" :
            config.Ducts is null ? "Contornos" : "Conductos";
        int cylinders = network?.Phases.Count ?? 1;
        string title = cylinders == 1 ? "Motor 4T monocilíndrico" : $"Motor 4T en línea · {cylinders} cilindros";
        string shared = network?.Manifolds is null ? "" : "Colectores compartidos. ";
        return new(title,shared + (config.Ducts is null ? "Depósitos 0D." : "Conductos cuasi-1D."),
        [
            new("Admisión", config.Ducts is { } d ? $"{d.Intake.LengthM*1000:G5} mm por ramal" : "Depósito y válvula",ducts),
            new(cylinders == 1 ? "Cilindro" : "Cilindros", $"{config.Geometry.DisplacementM3*1e6:G5} cm³ por cilindro · RC {config.Geometry.CompressionRatio:G5}",geometry),
            new("Escape",config.Ducts is { } e ? $"{e.Exhaust.LengthM*1000:G5} mm por ramal" : "Válvula y depósito",ducts)
        ],
        [
            new("Distribución", $"{config.IntakeValve.Count} admisión · {config.ExhaustValve.Count} escape","Válvulas"),
            new("Combustión",config.Thermochemistry is null ? "Pseudoaire" :
                config.Thermochemistry.UsesEquilibrium ? "Iso-octano con equilibrio UV" : "Iso-octano con productos congelados","Combustión"),
            new("Resolución numérica", $"{config.Solver.MaximumStepDeg:G4}° de paso máximo","RPM / cálculo")
        ]);
    }

    internal static WorkspaceTopology Two(TwoStrokeConfiguration config, MultiTwoStrokeConfiguration? network = null)
    {
        const string intake = "Cárter, láminas y admisión", transfer = "Lumbreras y transfers", exhaust = "Escape de expansión";
        int cylinders = network?.Phases.Count ?? 1;
        string title = cylinders == 1 ? "Motor 2T monocilíndrico" : $"Red 2T · {cylinders} cilindros";
        string manifold = network is null ? "" :
            (network.SharedIntake is null ? "Admisiones independientes. " : "Admisión compartida. ") +
            (network.SharedExhaust is null ? "Escapes independientes." : "Escape compartido.");
        return new(title,"Cárter 0D por cilindro. " + manifold,
        [
            new("Admisión", $"{config.IntakeDuct.LengthM*1000:G5} mm",intake),
            new("Láminas y cárter",config.Reed.DynamicLeaf is null ? "Lámina cuasiestática" : "Lámina modal",intake),
            new("Transfers",config.IndependentTransfers is { } paths ? $"{paths.Paths.Count} ramas 1D por cara" : "Transfer agregado",transfer),
            new(cylinders == 1 ? "Cilindro" : "Cilindros",$"{config.Geometry.DisplacementM3*1e6:G5} cm³ por cilindro","Motor y regímenes"),
            new("Escape de expansión",$"{config.Expansion.LengthM*1000:G5} mm",exhaust)
        ],
        [
            new("Combustión y pérdidas",config.DryMotoring ? "Arrastre con aire seco" :
                config.Combustion.ProductEquilibrium ? "Wiebe con equilibrio UV" : "Wiebe con productos congelados","Combustión y pérdidas"),
            new("Resolución numérica", $"CFL {config.Numerics.Courant:G4}","Resolución numérica")
        ]);
    }
}

internal sealed class WorkspaceTopologyView : ScrollViewer
{
    internal WorkspaceTopologyView(WorkspaceTopology topology, Action<string> navigate)
    {
        VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
        var section = new StackPanel { Margin = new Thickness(18) };
        Content = section;
        section.Children.Add(new TextBlock { Text = topology.Title, FontSize = 23, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap });
        section.Children.Add(new TextBlock { Text = topology.Description, Margin = new Thickness(0,5,0,18), TextWrapping = TextWrapping.Wrap });
        void Build(IReadOnlyList<WorkspaceComponent> items, bool flow)
        {
            var strip = new WrapPanel { Margin = new Thickness(0,0,0,15) };
            section.Children.Add(strip);
            foreach (var item in items)
            {
                if (flow && strip.Children.Count != 0)
                    strip.Children.Add(new TextBlock { Text = "→", FontSize = 19, Margin = new Thickness(5), VerticalAlignment = VerticalAlignment.Center });
                var card = new StackPanel { Margin = new Thickness(6) };
                card.Children.Add(new TextBlock { Text = item.Name, FontWeight = FontWeights.SemiBold });
                card.Children.Add(new TextBlock { Text = item.Detail, Margin = new Thickness(0,4,0,0) });
                var button = new Button { Content = card, Margin = new Thickness(2), MinHeight = 56, ToolTip = "Editar " + item.EditorGroup };
                AutomationProperties.SetName(button,item.Name);
                button.Click += (_,_) => navigate(item.EditorGroup);
                strip.Children.Add(button);
            }
        }
        Build(topology.Flow,true);
        Build(topology.Controls,false);
    }
}
