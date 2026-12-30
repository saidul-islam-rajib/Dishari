using Platform.Support.Domain.Contacts;

namespace Platform.Support.Application.Contacts;

public sealed record AskCounts(int ByAccount, int ToNumber, bool WasStopped);

public interface IContactStore
{
    Task LockAsync(Guid accountId, CancellationToken cancellationToken);

    Task<IReadOnlyList<EmergencyContact>> ListAsync(Guid accountId, CancellationToken cancellationToken);

    Task<EmergencyContact?> FindAsync(EmergencyContactId id, CancellationToken cancellationToken);

    Task<EmergencyContact?> FindByStopKeyAsync(byte[] index, CancellationToken cancellationToken);

    Task<AskCounts> CountAsksAsync(
        Guid accountId, byte[] numberIndex, DateTimeOffset since, DateTimeOffset stoppedSince, CancellationToken cancellationToken);

    Task ForgetAsksAsync(DateTimeOffset before, CancellationToken cancellationToken);

    Task ForgetAccountAsync(Guid accountId, CancellationToken cancellationToken);

    void Add(EmergencyContact contact);

    void Add(ContactAsk ask);

    void Remove(EmergencyContact contact);
}
