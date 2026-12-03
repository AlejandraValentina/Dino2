using System.Windows;
using System.Windows.Controls;
using Dino2.Core.FourStroke;

namespace Dino2.Desktop;

public partial class GeometryReference : UserControl
{
    public GeometryReference() => InitializeComponent();

    internal void ConnectFields(TextBox bore, TextBox stroke, TextBox rod, TextBox compression)
    {
        ParameterReference.Connect(BoreTarget, bore, BoreDimension);
        ParameterReference.Connect(StrokeTarget, stroke, StrokeDimension);
        ParameterReference.Connect(RodTarget, rod, RodDimension);
        ParameterReference.Connect(ChamberTarget, compression, Chamber, ChamberDimension);
        ParameterReference.Connect(ChamberLabelTarget, compression);
        ParameterReference.Connect(FormulaTarget, compression, CompressionFormula);
    }

    internal void ShowDerived(CylinderGeometry? geometry, string? unavailableReason)
    {
        DerivedValues.Visibility = Visibility.Visible;
        DerivedValues.ToolTip = unavailableReason;
        DisplacementValue.Text = geometry is null ? "—" : FormattableString.Invariant($"{geometry.DisplacementM3 * 1e6:F2} cm³");
        ClearanceValue.Text = geometry is null ? "—" : FormattableString.Invariant($"{SliderCrank.At(geometry, 0).VolumeM3 * 1e6:F2} cm³");
        RodRatioValue.Text = geometry is null ? "—" : FormattableString.Invariant($"{geometry.RodLengthM / geometry.StrokeM:F2}");
    }
}
