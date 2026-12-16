#:project ../../src/Dino2.Core/Dino2.Core.csproj
#:property PublishAot=false

using System.Globalization;
using Dino2.Core.FourStroke;
using Dino2.Core.Multicylinder;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
var example = MultiConfiguration.Example(2);
var groups = example.Manifolds!;
foreach (int cells in args.Length == 0 ? new[] { 64 } : args.Select(int.Parse))
{
    var reference = example.Cylinder;
    var ducts = reference.Ducts!;
    var cylinder = reference with
    {
        Speeds = new(4000, 4000, 1),
        Ducts = ducts with { Intake = ducts.Intake with { Cells = cells }, Exhaust = ducts.Exhaust with { Cells = cells } }
    };
    ManifoldSide Refine(ManifoldSide side) => side with { Trunk = side.Trunk with { Cells = cells } };
    var grouped = GeneralizedFourStrokeConfiguration.Template(GeneralizedTemplates.Inline(4), cylinder,
        GasGrouping.Common, GasGrouping.Common, Refine(groups.Intake), Refine(groups.Exhaust));
    var physical = PhysicalGasNetwork.FromGroups(grouped).Attach(grouped);
    var point = MultiSimulator.Run(physical).Points.Single();
    Console.WriteLine($"cells={cells} status={point.Status} cycles={point.Cycles} periodic={point.PeriodicError:R} " +
        $"W={point.Metrics?.NetWorkJ:R} P={point.Metrics?.BrakePowerW:R} steps={point.AcceptedSteps}/{point.RejectedSteps} " +
        $"evals={point.CellEvaluations} mass={point.Balance?.MassKg:E6} energy={point.Balance?.TotalEnergyJ:E6}");
    if (point.Status != MultiStatus.Converged) return 1;
}
return 0;
