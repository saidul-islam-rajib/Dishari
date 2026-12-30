using Platform.Domain;

namespace Platform.Rides.Domain.Work;

public readonly record struct StreetCodeId(Guid Value) : IEntityId<StreetCodeId>
{
    public static StreetCodeId From(Guid value) => new(value);
}

public sealed class StreetCode : AggregateRoot<StreetCodeId>
{
    public StreetCode(StreetCodeId id, string code, DateTimeOffset goodUntil)
        : base(id) => (Code, GoodUntil) = (code, goodUntil);

    private StreetCode()
    {
    }

    public string Code { get; private set; } = string.Empty;

    public DateTimeOffset GoodUntil { get; private set; }

    public void Renew(string code, DateTimeOffset goodUntil) => (Code, GoodUntil) = (code, goodUntil);
}
