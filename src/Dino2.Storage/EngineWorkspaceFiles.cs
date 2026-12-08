using Dino2.Core.TwoStroke;

namespace Dino2.Storage;

public sealed record EngineVariant<T>(Guid Id, string Name, int Color, T Snapshot, bool Archived = false, bool NumericalOverride = false)
{
    public string DisplayName => Name + (Archived ? " · archivada" : "") + (NumericalOverride ? " · ajustes propios" : "");
}
public sealed record EngineWorkspace<T>(int Version, string Model, Guid Reference, Guid Active,
    IReadOnlyList<EngineVariant<T>> Variants, IReadOnlyList<EngineeringAttachment> Attachments, EngineeringDisplay Display)
    where T : class
{
    public EngineVariant<T> Find(Guid id) => Variants.Single(v => v.Id == id);
    public EngineWorkspace<T> Replace(EngineVariant<T> variant) =>
        this with { Variants = Variants.Select(v => v.Id == variant.Id ? variant : v).ToArray() };
}

public static class EngineWorkspaceFiles
{
    public const int Version = 2;

    public static void Save<T>(string path, EngineWorkspace<T> project) where T : class
    {
        Validate(project);
        EngineeringProjectFiles.WriteArchive(path, project);
    }

    public static EngineWorkspace<T> Load<T>(string path) where T : class
    {
        var project = EngineeringProjectFiles.ReadArchive<EngineWorkspace<T>>(path);
        Validate(project);
        return project;
    }

    public static string Model<T>() where T : class => typeof(T) switch
    {
        var t when t == typeof(TwoStrokeProject) => TwoStrokeConfiguration.ModelId,
        var t when t == typeof(MultiProject) => Dino2.Core.Multicylinder.MultiConfiguration.ModelId,
        var t when t == typeof(MultiTwoStrokeProject) => MultiTwoStrokeConfiguration.ModelId,
        _ => throw new NotSupportedException(typeof(T).Name)
    };

    public static void Validate<T>(EngineWorkspace<T> project) where T : class
    {
        if (project.Version != Version || project.Model != Model<T>() || project.Variants is not { Count: > 0 } ||
            project.Attachments is null || project.Display is null ||
            project.Variants.Any(v => v is null || v.Id == Guid.Empty || v.Snapshot is null || v.Color < 0 || string.IsNullOrWhiteSpace(v.Name)) ||
            project.Variants.Select(v => v.Id).Distinct().Count() != project.Variants.Count ||
            project.Variants.Select(v => v.Name.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).Count() != project.Variants.Count ||
            !project.Variants.Any(v => v.Id == project.Reference && !v.Archived) ||
            !project.Variants.Any(v => v.Id == project.Active && !v.Archived))
            throw new InvalidDataException("Versión, modelo o variantes del proyecto incompatibles.");

        EngineeringProjectFiles.ValidateDisplay(project.Display);
        EngineeringProjectFiles.ValidateAttachments(project.Attachments, project.Variants.Select(v => v.Id).ToHashSet());
        foreach (var variant in project.Variants)
            switch (variant.Snapshot)
            {
                case TwoStrokeProject two: TwoStrokeFiles.Validate(two); break;
                case MultiProject multi: MultiFiles.Validate(multi); break;
                case MultiTwoStrokeProject multiTwo: TwoStrokeFiles.ValidateMulti(multiTwo); break;
            }
    }
}
