using Platform.Accounts.Domain.Accounts;
using Platform.Accounts.Domain.Ages;
using Platform.Application;
using Platform.Domain;

namespace Platform.Accounts.Application.Ages;

public sealed record LocalCalendar(TimeZoneInfo Zone);

public interface IAgeStore
{
    Task<AccountAge?> FindAsync(AccountId id, CancellationToken cancellationToken);

    Task<IReadOnlyList<AccountAge>> ListChildrenAsync(byte[] guardianIndex, CancellationToken cancellationToken);

    void Add(AccountAge age);
}

public static class Birthday
{
    public static DateOnly After(DateOnly birthDate, int years)
    {
        var birthday = birthDate.AddYears(years);
        return birthday.Day == birthDate.Day ? birthday : birthday.AddDays(1);
    }
}

public sealed class GuardianNumbers(IAgeStore ages, IIdentifierSource identifiers, TimeProvider clock)
{
    public async Task MoveAsync(Account account, ProtectedNumber number, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(account);
        ArgumentNullException.ThrowIfNull(number);

        foreach (var child in await ListChildrenAsync(account, cancellationToken))
        {
            child.MoveGuardian(number);
        }

        if (await ages.FindAsync(account.Id, cancellationToken) is { GuardianIndex: { } guardian } own
            && guardian.AsSpan().SequenceEqual(number.Index))
        {
            own.LoseGuardian(identifiers.Next(), clock.GetUtcNow());
        }
    }

    public async Task ReleaseAsync(Account account, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(account);

        foreach (var child in await ListChildrenAsync(account, cancellationToken))
        {
            child.LoseGuardian(identifiers.Next(), clock.GetUtcNow());
        }
    }

    private async Task<IReadOnlyList<AccountAge>> ListChildrenAsync(Account account, CancellationToken cancellationToken) =>
        account.NumberIndex is { } index ? await ages.ListChildrenAsync(index, cancellationToken) : [];
}

public sealed class AnnounceAge(IEventPublisher publisher) : IDomainEventHandler<AccountAgeChanged>
{
    public Task HandleAsync(AccountAgeChanged domainEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);
        var account = domainEvent.AccountId.Value;
        return publisher.PublishAsync(
            new Contracts.Events.AgeChanged(account, domainEvent.AdultAt, domainEvent.HasGuardian, domainEvent.Version),
            account.ToString());
    }
}
