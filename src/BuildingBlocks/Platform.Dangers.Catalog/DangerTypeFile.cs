namespace Platform.Dangers.Catalog;

public interface IDangerTypeCatalog
{
    IReadOnlyList<DangerTypeDefinition> All { get; }
}

public sealed class DangerTypeFile : IDangerTypeCatalog
{
    public DangerTypeFile()
        : this(CatalogFiles.Read<DangerTypeDefinition[]>(CatalogFiles.DangerTypes), ReadWords())
    {
    }

    public DangerTypeFile(IReadOnlyList<DangerTypeDefinition> types, WarningWords words)
    {
        ArgumentNullException.ThrowIfNull(types);
        var wrong = types
            .SelectMany(type => type.Check(words) is { Succeeded: false, Errors: var errors }
                ? errors.Select(error => $"{type.Key} {error.Code} {string.Join(' ', error.Details.Values)}")
                : [])
            .Concat(types.CountBy(type => type.Key).Where(count => count.Value > 1).Select(count => $"{count.Key} is there twice"))
            .Concat(types
                .Where(type => type.OverHole is { } key && !types.Any(other => other.Key == key && !other.Placed))
                .Select(type => $"{type.Key} {DangerTypeErrorCodes.WrongOverHole}"))
            .ToArray();

        All = wrong.Length == 0
            ? types
            : throw new InvalidOperationException($"The danger types were refused: {string.Join(", ", wrong)}");
    }

    public IReadOnlyList<DangerTypeDefinition> All { get; }

    public static WarningWords ReadWords() => new(CatalogFiles.Read<Dictionary<string, WordingRules>>(CatalogFiles.WarningWording));
}
