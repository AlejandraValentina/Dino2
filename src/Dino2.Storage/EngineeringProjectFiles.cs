using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Dino2.Core;
using Dino2.Core.FourStroke;
using Dino2.Core.GasDynamics;

namespace Dino2.Storage;

public sealed record SharedFourStrokeNumerics(SolverSettings Solver, double? Courant, DuctScheme? Scheme)
{
    public static SharedFourStrokeNumerics From(FourStrokeConfiguration c) => new(c.Solver, c.Ducts?.Courant, c.Ducts?.Scheme);

    public FourStrokeConfiguration Apply(FourStrokeConfiguration c) => c with
    {
        Solver = Solver,
        Ducts = c.Ducts is { } path ? path with { Courant = Courant ?? path.Courant, Scheme = Scheme ?? path.Scheme } : null
    };
}

public sealed record StoredFourStrokeResult(string InputSha256, FourStrokeResult Result)
{
    public static StoredFourStrokeResult From(FourStrokeResult result) => new(EngineeringProjectFiles.Fingerprint(result.Configuration), result);

    public bool Matches(FourStrokeConfiguration configuration)
    {
        string revision = "four-stroke-recovery-v1" + (configuration.Combustion.DurationDeg.HasValue ? "-wiebe-angle" : "");
        return InputSha256 == EngineeringProjectFiles.Fingerprint(configuration) && Result.Model == configuration.ModelIdentifier &&
            ScientificCompatibility.Evaluate(Result.Provenance, configuration.ModelIdentifier, revision, revision,
                Result.Provenance?.ResultSchema ?? 0).IsCompatible;
    }
}

public sealed record EngineeringVariant(Guid Id, string Name, int Color, FourStrokeConfiguration Configuration,
    bool NumericalOverride = false, bool Archived = false, StoredFourStrokeResult? Result = null);

public enum EngineeringAttachmentKind { Study, CalibrationCampaign, PressureField }

public sealed record EngineeringAttachment(string Name, EngineeringAttachmentKind Kind, Guid Variant,
    string InputSha256, string Sha256, byte[] Content)
{
    public static EngineeringAttachment From(string path, EngineeringAttachmentKind kind, Guid variant, string input)
    {
        byte[] data = File.ReadAllBytes(path);
        return new(Path.GetFileName(path), kind, variant, input, Convert.ToHexString(SHA256.HashData(data)), data);
    }
}

public sealed record EngineeringDisplay(string Power = "kW", string Length = "mm", string Pressure = "bar",
    string Temperature = "K", string Torque = "N·m", int? SelectedRpm = null, double? SelectedAngle = null);

public sealed record EngineeringMeshEvidence(string ReferenceSha256, string VariantSha256, DuctResolution Check);

public sealed record EngineeringProject(int Version, Guid Reference, Guid Active, SharedFourStrokeNumerics Numerics,
    IReadOnlyList<EngineeringVariant> Variants, IReadOnlyList<EngineeringAttachment> Attachments, EngineeringDisplay Display,
    IReadOnlyList<EngineeringMeshEvidence>? MeshChecks = null)
{
    public const int CurrentVersion = 1;

    public EngineeringVariant Find(Guid id) => Variants.Single(v => v.Id == id);

    public FourStrokeConfiguration Effective(EngineeringVariant variant) =>
        variant.NumericalOverride ? variant.Configuration : Numerics.Apply(variant.Configuration);

    public FourStrokeResult? CurrentResult(EngineeringVariant variant) =>
        variant.Result is { } saved && saved.Matches(Effective(variant)) ? saved.Result : null;

    public DuctResolution? MeshCheck(EngineeringVariant variant, int? rpm = null)
    {
        string a = EngineeringProjectFiles.Fingerprint(Effective(Find(Reference)));
        string b = EngineeringProjectFiles.Fingerprint(Effective(variant));
        return MeshChecks?.LastOrDefault(item => item.ReferenceSha256 == a && item.VariantSha256 == b &&
            (rpm is null || item.Check.Rpm == rpm))?.Check;
    }

    public EngineeringProject Replace(EngineeringVariant variant) =>
        this with { Variants = Variants.Select(v => v.Id == variant.Id ? variant : v).ToArray() };

    public static EngineeringProject Import(FourStrokeProject source)
    {
        var current = new EngineeringVariant(Guid.NewGuid(), source.Original is null ? "Referencia" : "Variante B", 0, source.Current);
        var numerics = SharedFourStrokeNumerics.From(source.Current);
        var reference = source.Original is null ? current : new EngineeringVariant(Guid.NewGuid(), "Referencia A", 1, source.Original,
            NumericalOverride: numerics.Apply(source.Original) != source.Original);
        return new(CurrentVersion, reference.Id, current.Id, numerics,
            reference.Id == current.Id ? [current] : [reference, current], [], new());
    }
}

public static class EngineeringProjectFiles
{
    internal static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        RespectRequiredConstructorParameters = true, UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        IgnoreReadOnlyProperties = true, NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals,
        Converters = { new JsonStringEnumConverter() }
    };

    public static string Fingerprint<T>(T configuration) =>
        Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(configuration, Options)));

    public static JsonElement Inputs(FourStrokeConfiguration configuration) =>
        JsonSerializer.SerializeToElement(configuration, Options);

    public static void Save(string path, EngineeringProject project)
    {
        Validate(project);
        WriteArchive(path, project);
    }

    internal static void WriteArchive<T>(string path, T project)
    {
        string destination = Path.GetFullPath(path);
        string temporary = destination + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None))
            {
                using (var archive = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
                {
                    byte[] payload = JsonSerializer.SerializeToUtf8Bytes(project, Options);
                    using (var entry = archive.CreateEntry("project.json", CompressionLevel.Fastest).Open())
                        entry.Write(payload);
                    using var digest = new StreamWriter(archive.CreateEntry("project.sha256").Open(), Encoding.ASCII);
                    digest.Write(Convert.ToHexString(SHA256.HashData(payload)));
                }
                stream.Flush(flushToDisk: true);
            }
            File.Move(temporary, destination, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporary)) File.Delete(temporary);
        }
    }

    public static EngineeringProject Load(string path)
    {
        var project = ReadArchive<EngineeringProject>(path);
        Validate(project);
        return project;
    }

    internal static T ReadArchive<T>(string path)
    {
        using var file = File.OpenRead(path);
        using var archive = new ZipArchive(file, ZipArchiveMode.Read);
        var payloadEntry = archive.GetEntry("project.json");
        var digestEntry = archive.GetEntry("project.sha256");
        if (archive.Entries.Count != 2 || payloadEntry is null || digestEntry?.Length != 64)
            throw new InvalidDataException("Proyecto integrado incompleto.");
        using var payload = new MemoryStream();
        using (var source = payloadEntry.Open()) source.CopyTo(payload);
        using var expected = new StreamReader(digestEntry.Open(), Encoding.ASCII);
        if (Convert.ToHexString(SHA256.HashData(payload.GetBuffer().AsSpan(0, checked((int)payload.Length)))) != expected.ReadToEnd())
            throw new InvalidDataException("La huella SHA-256 del proyecto integrado no coincide.");
        payload.Position = 0;
        return JsonSerializer.Deserialize<T>(payload, Options) ??
            throw new InvalidDataException("Proyecto integrado vacío.");
    }

    public static void Validate(EngineeringProject project)
    {
        if (project.Version != EngineeringProject.CurrentVersion || project.Variants is not { Count: > 0 } ||
            project.Attachments is null || project.Numerics?.Solver is null || project.Display is null)
            throw new InvalidDataException("La versión del proyecto integrado o su estructura no es compatible.");
        if (project.Variants.Any(v => v is null || v.Id == Guid.Empty || string.IsNullOrWhiteSpace(v.Name) || v.Color < 0 ||
                v.Configuration is null) || project.Variants.Select(v => v.Id).Distinct().Count() != project.Variants.Count ||
            project.Variants.Select(v => v.Name.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).Count() != project.Variants.Count ||
            !project.Variants.Any(v => v.Id == project.Reference && !v.Archived) ||
            !project.Variants.Any(v => v.Id == project.Active && !v.Archived))
            throw new InvalidDataException("La referencia, la variante activa o los identificadores del proyecto son inválidos.");
        foreach (var variant in project.Variants)
        {
            variant.Configuration.Validate(false);
            project.Effective(variant).Validate(false);
            if (variant.Result is { } saved && (saved.Result?.Configuration is null || saved.Result.Points is null ||
                saved.Result.Failures is null || Fingerprint(saved.Result.Configuration) != saved.InputSha256))
                throw new InvalidDataException($"Resultado de {variant.Name} con huella de configuración inválida.");
        }
        if (project.MeshChecks?.Any(v => v is null || v.Check is null || v.Check.Rpm <= 0 ||
            v.ReferenceSha256 is not { Length: 64 } || v.VariantSha256 is not { Length: 64 }) == true)
            throw new InvalidDataException("Contraste de malla sin vínculo válido.");
        ValidateDisplay(project.Display);
        ValidateAttachments(project.Attachments, project.Variants.Select(v => v.Id).ToHashSet());
    }

    internal static void ValidateDisplay(EngineeringDisplay display)
    {
        if (display.Power is not ("kW" or "HP") || display.Length is not ("mm" or "in") ||
            display.Pressure is not ("bar" or "kPa" or "psi") || display.Temperature is not ("K" or "°C") ||
            display.Torque is not ("N·m" or "lbf·ft"))
            throw new InvalidDataException("Unidades del proyecto incompatibles.");
    }

    internal static void ValidateAttachments(IEnumerable<EngineeringAttachment> attachments, HashSet<Guid> ids)
    {
        foreach (var item in attachments)
        {
            if (item?.Content is null || string.IsNullOrWhiteSpace(item.Name) || item.Name != Path.GetFileName(item.Name) ||
                !Enum.IsDefined(item.Kind) || !ids.Contains(item.Variant) ||
                item.InputSha256 is not { Length: 64 } || Convert.ToHexString(SHA256.HashData(item.Content)) != item.Sha256)
                throw new InvalidDataException("Un archivo adjunto perdió su vínculo o no coincide con la huella guardada.");
        }
    }
}
