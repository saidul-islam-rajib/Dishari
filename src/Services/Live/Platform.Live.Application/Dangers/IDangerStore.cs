using Platform.Live.Domain.Dangers;

namespace Platform.Live.Application.Dangers;

public sealed record DangerFilter(string? Type, DangerState State, MapBox? Box);

public sealed record MapBox(double South, double West, double North, double East);

public interface IDangerStore
{
    Task<Danger?> FindAsync(DangerId id, CancellationToken cancellationToken);

    Task<IReadOnlyList<Danger>> ListAsync(DangerFilter filter, Guid? after, int size, CancellationToken cancellationToken);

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
