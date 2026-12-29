using Platform.Domain;
using Platform.Live.Domain.DangerTypes;

namespace Platform.Live.Application.DangerTypes;

public interface IDangerTypeCatalog
{
    IReadOnlyList<DangerTypeDefinition> All { get; }
}

public interface IDangerTypeStore
{
    Task<IReadOnlyDictionary<string, DangerType>> ReadAsync(CancellationToken cancellationToken);

    Task<DangerType?> FindAsync(string key, CancellationToken cancellationToken);

    void Add(DangerType type);
}

public sealed record KnownDangerType(DangerTypeDefinition Definition, DangerType State);

public sealed class DangerTypeReader(IDangerTypeCatalog catalog, IDangerTypeStore store, IIdentifierSource identifiers)
{
    public async Task<IReadOnlyList<KnownDangerType>> ListAsync(CancellationToken cancellationToken)
    {
        var changed = await store.ReadAsync(cancellationToken);
        return
        [
            .. catalog.All.Select(definition => new KnownDangerType(
                definition,
                changed.GetValueOrDefault(definition.Key) ?? Create(definition))),
        ];
    }

    public async Task<Result<KnownDangerType>> FindAsync(string? key, CancellationToken cancellationToken) =>
        catalog.All.SingleOrDefault(definition => definition.Key == key) is { } definition
            ? new KnownDangerType(definition, await store.FindAsync(definition.Key, cancellationToken) ?? Create(definition))
            : new Error(DangerTypeErrorCodes.Unknown, ErrorKind.NotFound, "type");

    private DangerType Create(DangerTypeDefinition definition) =>
        DangerType.Create(new DangerTypeId(identifiers.Next()), definition);
}
