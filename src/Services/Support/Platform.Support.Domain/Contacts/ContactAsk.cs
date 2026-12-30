using Platform.Domain;

namespace Platform.Support.Domain.Contacts;

public readonly record struct ContactAskId(Guid Value) : IEntityId<ContactAskId>
{
    public static ContactAskId From(Guid value) => new(value);
}

public sealed class ContactAsk : AggregateRoot<ContactAskId>
{
    public ContactAsk(ContactAskId id, Guid accountId, byte[] numberIndex, DateTimeOffset at, bool isStop = false)
        : base(id)
    {
        AccountId = accountId;
        NumberIndex = numberIndex;
        At = at;
        IsStop = isStop;
    }

    private ContactAsk()
    {
    }

    public Guid AccountId { get; private set; }

    public byte[] NumberIndex { get; private set; } = [];

    public DateTimeOffset At { get; private set; }

    public bool IsStop { get; private set; }
}
