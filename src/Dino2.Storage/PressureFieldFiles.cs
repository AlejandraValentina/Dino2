using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Dino2.Core;
using Dino2.Core.FourStroke;
using Dino2.Core.GasDynamics;
using Dino2.Core.TwoStroke;

namespace Dino2.Storage;

/// <summary>Standalone observation archive; not a restart state or a validated engine result.</summary>
public sealed record PressureFieldData(int PeriodDeg, int Rpm, string Model,
    ResultProvenance? Provenance, JsonElement Configuration, IReadOnlyList<DuctPressureFrame> Frames)
{
    public const string CoordinateConvention = "cell centres; intake reservoir to engine; exhaust engine to outlet; transfers crankcase to cylinder";
}

public static class PressureFieldFiles
{
    private sealed record Envelope(int SchemaVersion, string Sha256, string CoordinateConvention, string Units, string Payload);
    private static readonly JsonSerializerOptions Options = new()
    {
        RespectRequiredConstructorParameters = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        IgnoreReadOnlyProperties = true
    };

    public static PressureFieldData Create(FourStrokeConfiguration config, FourStrokePoint point, ResultProvenance? provenance) =>
        new(720, point.Rpm, config.ModelIdentifier, provenance, JsonSerializer.SerializeToElement(config, Options),
            point.DuctPressure ?? throw new ArgumentException("No pressure field recorded."));

    public static PressureFieldData Create(TwoStrokeConfiguration config, TwoStrokePoint point, ResultProvenance? provenance) =>
        new(360, point.Rpm, TwoStrokeConfiguration.ModelId, provenance, JsonSerializer.SerializeToElement(config, Options),
            point.DuctPressure ?? throw new ArgumentException("No pressure field recorded."));

    public static void Save(string path, PressureFieldData data)
    {
        Validate(data);
        string payload = JsonSerializer.Serialize(data, Options);
        string digest = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(payload)));
        string destination = Path.GetFullPath(path);
        string temporary = destination + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write))
            {
                JsonSerializer.Serialize(stream, new Envelope(1, digest, PressureFieldData.CoordinateConvention, "Pa absolute; m; crank angle deg; RPM", payload), Options);
                stream.Flush(true);
            }
            File.Move(temporary, destination, true);
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }

    public static PressureFieldData Load(string path)
    {
        using var stream = File.OpenRead(path);
        var document = JsonSerializer.Deserialize<Envelope>(stream, Options)
            ?? throw new InvalidDataException("Empty pressure field archive.");
        if (document.SchemaVersion != 1 || document.Payload is null ||
            document.CoordinateConvention != PressureFieldData.CoordinateConvention || document.Units != "Pa absolute; m; crank angle deg; RPM" ||
            !StringComparer.Ordinal.Equals(document.Sha256, Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(document.Payload)))))
            throw new InvalidDataException("Incompatible or corrupted pressure field archive.");
        var data = JsonSerializer.Deserialize<PressureFieldData>(document.Payload, Options)
            ?? throw new InvalidDataException("Missing pressure field data.");
        Validate(data);
        return data;
    }

    private static void Validate(PressureFieldData data)
    {
        if (data.Rpm <= 0 || data.Frames is not { Count: >= 2 } || string.IsNullOrWhiteSpace(data.Model))
            throw new InvalidDataException("Missing pressure field metadata or observations.");
        DuctGeometry intake;
        int exhaustCells;
        double exhaustLength;
        IReadOnlyList<TransferDuctPath> transfers = [];
        if (data.PeriodDeg == 720)
        {
            var config = data.Configuration.Deserialize<FourStrokeConfiguration>(Options)
                ?? throw new InvalidDataException("Missing 4T configuration.");
            config.Validate(false);
            if (config.Ducts is not { } ducts || config.ModelIdentifier != data.Model || !config.Speeds.Values().Contains(data.Rpm))
                throw new InvalidDataException("Incompatible 4T pressure field configuration.");
            intake = ducts.Intake;
            exhaustCells = ducts.Exhaust.Cells;
            exhaustLength = ducts.Exhaust.LengthM;
        }
        else if (data.PeriodDeg == 360)
        {
            var config = data.Configuration.Deserialize<TwoStrokeConfiguration>(Options)
                ?? throw new InvalidDataException("Missing 2T configuration.");
            config.Validate();
            if (data.Model != TwoStrokeConfiguration.ModelId || !config.Speeds.Values().Contains(data.Rpm))
                throw new InvalidDataException("Incompatible 2T pressure field configuration.");
            intake = config.IntakeDuct;
            exhaustCells = config.Expansion.Cells;
            exhaustLength = config.Expansion.LengthM;
            transfers = config.IndependentTransfers?.Paths ?? [];
        }
        else throw new InvalidDataException("Unknown cycle period.");
        if (data.Provenance is { } stamp && stamp.PhysicsModel != data.Model)
            throw new InvalidDataException("Inconsistent result provenance.");
        void Field(float[] values, double step, int cells, double length)
        {
            if (values is null || values.Length != cells || !double.IsFinite(step) ||
                Math.Abs(step - length/cells) > 1e-12 || values.Any(p => !float.IsFinite(p) || p <= 0))
                throw new InvalidDataException("Invalid pressure field geometry or values.");
        }
        double previous = double.NegativeInfinity;
        foreach (var frame in data.Frames)
        {
            if (frame is null || !double.IsFinite(frame.AngleDeg) || frame.AngleDeg <= previous)
                throw new InvalidDataException("Invalid angular ordering.");
            previous = frame.AngleDeg;
            Field(frame.IntakePa, frame.IntakeStepM, intake.Cells, intake.LengthM);
            Field(frame.ExhaustPa, frame.ExhaustStepM, exhaustCells, exhaustLength);
            if ((frame.Transfers?.Count ?? 0) != transfers.Count)
                throw new InvalidDataException("Transfer topology mismatch.");
            for (int i = 0; i < transfers.Count; i++)
            {
                var p = frame.Transfers![i];
                var geometry = transfers[i].Geometry;
                if (p is null || p.Branch != i+1) throw new InvalidDataException("Invalid transfer identity.");
                Field(p.PressurePa, p.StepM, geometry.Cells, geometry.LengthM);
            }
        }
        if (Math.Abs(data.Frames[^1].AngleDeg - data.Frames[0].AngleDeg - data.PeriodDeg) > 1e-6)
            throw new InvalidDataException("Pressure field does not span a complete cycle.");
    }
}
