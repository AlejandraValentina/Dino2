using System.IO.Compression;
using System.Text;
using Dino2.Core.Multicylinder;

namespace Dino2.Storage;

/// <summary>Export all sampled regimes and elements together in a single archive.</summary>
public static class GeneralizedTraceCsv
{
    public static void Save(string path, GeneralizedMultiResult result)
    {
        string destination = Path.GetFullPath(path);
        string temporary = destination + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var archive = ZipFile.Open(temporary, ZipArchiveMode.Create))
            {
                using (var csv = Open(archive, "performance.csv"))
                {
                    csv.WriteLine("rpm,status,cycles,periodic_error,brake_power_W,brake_torque_Nm,bmep_Pa,fuel_kg_cycle,bsfc_g_kWh");
                    foreach (var p in result.Points)
                    {
                        var m = p.Metrics;
                        double? bsfc = m is { BrakePowerW: > 0 } ? m.FuelKgPerCycle * p.Rpm / 120 * 3.6e9 / m.BrakePowerW : null;
                        csv.WriteLine(FormattableString.Invariant($"{p.Rpm},{p.Status},{p.Cycles},{p.PeriodicError:R},{m?.BrakePowerW:R},{m?.BrakeTorqueNm:R},{m?.BmepPa:R},{m?.FuelKgPerCycle:R},{bsfc:R}"));
                    }
                }
                using (var csv = Open(archive, "cylinders.csv"))
                {
                    csv.WriteLine("rpm,cylinder,angle_deg,pressure_Pa,temperature_K,volume_m3,mass_kg,fresh_kg,intake_kg_s,exhaust_out_kg_s,intake_port_Pa,exhaust_port_Pa,heat_released_J,flow_enthalpy_J,inertia_force_N,inertia_torque_Nm,force_X_N,force_Y_N,moment_X_Nm,moment_Y_Nm,moment_Z_Nm");
                    var architecture = result.Configuration.Architecture;
                    foreach (var p in result.Points.Where(p => p.Cylinders.Count > 0))
                    {
                        for (int k = 0; k < p.Cycle.Count; k++)
                        {
                            var mechanics = architecture.At(p.Cycle[k].CrankAngleDeg, p.Rpm);
                            for (int i = 0; i < p.Cylinders.Count; i++)
                            {
                                var s = p.Cylinders[i].Trace[k];
                                var f = mechanics[i];
                                csv.WriteLine(FormattableString.Invariant($"{p.Rpm},{Quote(f.Id)},{s.AngleDeg:R},{s.PressurePa:R},{s.TemperatureK:R},{s.VolumeM3:R},{s.MassKg:R},{s.FreshMassKg:R},{s.IntakeFlowKgPerS:R},{-s.ExhaustFlowKgPerS:R},{s.IntakePortPressurePa:R},{s.ExhaustPortPressurePa:R},{s.HeatReleasedJ:R},{s.FlowEnthalpyJ:R},{f.InertiaForceAlongAxisN:R},{f.InertiaTorqueNm:R},{f.ForceX_N:R},{f.ForceY_N:R},{f.MomentX_Nm:R},{f.MomentY_Nm:R},{f.MomentZ_Nm:R}"));
                            }
                        }
                    }
                }
                using (var csv = Open(archive, "network.csv"))
                {
                    csv.WriteLine("rpm,angle_deg,element,pressure_Pa,temperature_K,mass_flow_kg_s,trunk_pressure_Pa,indicated_torque_Nm");
                    foreach (var p in result.Points)
                    foreach (var s in p.Cycle)
                    {
                        if (s.NetworkNodes is { } nodes)
                            foreach (var (id, node) in nodes)
                                csv.WriteLine(FormattableString.Invariant($"{p.Rpm},{s.CrankAngleDeg:R},{Quote(id)},{node.PressurePa:R},{node.TemperatureK:R},{node.MassFlowKgPerS:R},,{s.IndicatedTorqueNm:R}"));
                        foreach (var (id, group) in s.IntakeByGroup.Concat(s.ExhaustByGroup))
                            csv.WriteLine(FormattableString.Invariant($"{p.Rpm},{s.CrankAngleDeg:R},{Quote(id)},{group.JunctionPa:R},,,{group.TrunkPa:R},{s.IndicatedTorqueNm:R}"));
                    }
                }
            }
            File.Move(temporary, destination, true);
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }

    private static StreamWriter Open(ZipArchive archive, string name) =>
        new(archive.CreateEntry(name).Open(), new UTF8Encoding(false));
    private static string Quote(string value) => "\"" + value.Replace("\"", "\"\"") + "\"";
}
