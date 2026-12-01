using System.Text.Json;
using Dino2.Core.Calibration;
using Dino2.Core.GasDynamics;
using Dino2.Core.TwoStroke;

namespace Dino2.Storage;

public sealed record InstalledCdMap(string Target, string Face, string Direction, string SourceSha256,
    double ObservedCoverageFraction, int GridNodes, string CompatibleModel, string OutputConfigurationPath);

/// <summary>Installs one calibrated face/direction map into an active 2T solver contract.</summary>
public static class CdMapCalibrationInstaller
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { PropertyNameCaseInsensitive = true };

    public static InstalledCdMap Install(string calibrationResultPath, string baseProjectPath,
        string outputProjectPath, string target, string face, string direction, int transferPathIndex = 0)
    {
        var result = JsonSerializer.Deserialize<CdMapCalibrationResult>(File.ReadAllText(calibrationResultPath), Json)
            ?? throw new InvalidDataException("Cd calibration result is empty.");
        if (string.IsNullOrWhiteSpace(result.SourceSha256) || string.IsNullOrWhiteSpace(result.DataClass))
            throw new InvalidDataException("Cd calibration result has no source identity or data class.");
        var project = TwoStrokeFiles.Load(baseProjectPath);
        DischargeMap native;
        TwoStrokeConfiguration current = project.Current;
        switch (target)
        {
            case "aggregate-transfer-0d":
                if (current.IndependentTransfers is not null)
                    throw new InvalidDataException("Aggregate 0D Cd maps require the aggregate transfer route; this project activates independent transfer ducts.");
                native = result.Map.ToSolverMap(result, face, direction, "port_open_area", DischargeMap.NozzlePressureConvention,
                    "two-stroke-0d-isentropic-nozzle", "stage16 Cd map calibration");
                current = direction == "forward"
                    ? current with { Transfer = current.Transfer with { DischargeMap = native } }
                    : current with { Transfer = current.Transfer with { ReverseDischargeMap = native } };
                break;
            case "ports-v4-crankcase":
            case "ports-v4-cylinder":
                if (current.IndependentTransfers is null || current.Numerics.Exterior != ExteriorBoundary.PressureReservoir)
                    throw new InvalidDataException("ports-v4 face maps require active independent transfer ducts and the certified pressure-reservoir interface.");
                if (transferPathIndex < 0 || transferPathIndex >= current.IndependentTransfers.Paths.Count)
                    throw new ArgumentOutOfRangeException(nameof(transferPathIndex));
                native = result.Map.ToSolverMap(result, face, direction, "port_open_area", DischargeMap.NozzlePressureConvention,
                    DischargeMap.EquivalentCapacityModel, "stage16 Cd map calibration");
                var paths = current.IndependentTransfers.Paths.ToArray();
                var selected = paths[transferPathIndex];
                if (target == "ports-v4-crankcase")
                {
                    var port = selected.CrankcaseFace ?? throw new InvalidDataException("Selected path has no measured crankcase face geometry.");
                    paths[transferPathIndex] = selected with { CrankcaseFace = direction == "forward"
                        ? port with { PortsV4DischargeMap = native }
                        : port with { PortsV4ReverseDischargeMap = native } };
                }
                else
                {
                    var port = selected.CylinderFace ?? throw new InvalidDataException("Selected path has no measured cylinder face geometry.");
                    paths[transferPathIndex] = selected with { CylinderFace = direction == "forward"
                        ? port with { PortsV4DischargeMap = native }
                        : port with { PortsV4ReverseDischargeMap = native } };
                }
                current = current with { IndependentTransfers = new TransferDuctSet(paths) };
                break;
            default: throw new ArgumentException("Target must be aggregate-transfer-0d, ports-v4-crankcase, or ports-v4-cylinder.", nameof(target));
        }
        if (!native.SupportsPortContract("port_open_area") && target != "aggregate-transfer-0d")
            throw new InvalidDataException("Calibrated map metadata does not satisfy the active solver port-area contract.");
        TwoStrokeFiles.Save(outputProjectPath, project with { Current = current });
        return new(target, face, direction, result.SourceSha256,
            native.Metadata.ObservedCoverageFraction ?? 0, native.Points.Count, native.Metadata.CompatibleModel,
            Path.GetFullPath(outputProjectPath));
    }
}
