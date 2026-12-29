using Platform.Live.Domain.Dangers;

namespace Platform.Live.Application.Dangers;

public sealed record DangerFilter(string? Type, DangerState State, bool Ended, DateTimeOffset Now, MapBox? Box);

public sealed record UnconfirmedFilter(string? Type, DateTimeOffset Until, DateTimeOffset Now);

public sealed record MapBox(double South, double West, double North, double East);

public interface IDangerStore
{
    Task<Danger?> FindAsync(DangerId id, CancellationToken cancellationToken);

    Task<IReadOnlyList<Danger>> ListAsync(DangerFilter filter, Guid? after, int size, CancellationToken cancellationToken);

    Task<IReadOnlyList<Danger>> ListActiveAsync(DateTimeOffset now, CancellationToken cancellationToken);

    Task<IReadOnlyList<Danger>> ListUnconfirmedAsync(UnconfirmedFilter filter, int size, CancellationToken cancellationToken);

    Task<DangerChange?> FindChangeAsync(DangerId id, int version, CancellationToken cancellationToken);

    Task<IReadOnlyList<DangerChange>> ListChangesAsync(
        DangerId id,
        int before,
        int size,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<DangerChange>> ListOperationAsync(Guid operation, CancellationToken cancellationToken);

    void Add(Danger danger);

    void Add(DangerChange change);
}
