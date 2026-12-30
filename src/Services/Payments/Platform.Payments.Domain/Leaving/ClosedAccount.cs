using Platform.Domain;

namespace Platform.Payments.Domain.Leaving;

public readonly record struct ClosedAccountId(Guid Value) : IEntityId<ClosedAccountId>
{
    public static ClosedAccountId From(Guid value) => new(value);
}

public sealed class ClosedAccount : AggregateRoot<ClosedAccountId>
{
    public ClosedAccount(ClosedAccountId id, DateTimeOffset now)
        : base(id) => ClosedAt = now;

    private ClosedAccount()
    {
    }

    public DateTimeOffset ClosedAt { get; private set; }

    public DateTimeOffset? EndedAt { get; private set; }

    public void End(DateTimeOffset now) => EndedAt ??= now;
}
