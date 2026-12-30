using Platform.Support.Domain.Numbers;

namespace Platform.Support.Application.Numbers;

public interface INumberStore
{
    Task<IReadOnlyList<CheckedNumber>> ListAsync(CancellationToken cancellationToken);

    Task<CheckedNumber?> FindAsync(CheckedNumberId id, CancellationToken cancellationToken);

    Task<bool> IsKnownAsync(CheckedNumberId except, NumberKind kind, string number, CancellationToken cancellationToken);

    void Add(CheckedNumber number);

    void Remove(CheckedNumber number);
}
