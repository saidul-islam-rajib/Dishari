using Platform.Domain;

namespace Platform.Support.Domain.Alerts;

public readonly record struct DutyMemberId(Guid Value) : IEntityId<DutyMemberId>
{
    public static DutyMemberId From(Guid value) => new(value);
}

public sealed class DutyMember : AggregateRoot<DutyMemberId>
{
    public DutyMember(DutyMemberId id)
        : base(id)
    {
    }

    private DutyMember()
    {
    }

    public byte[]? NumberContent { get; private set; }

    public string Language { get; private set; } = string.Empty;

    public DateTimeOffset Since { get; private set; }

    public DateTimeOffset Until { get; private set; }

    public void Begin(byte[]? numberContent, string language, DateTimeOffset now, DateTimeOffset until)
    {
        Since = Until > now ? Since : now;
        NumberContent = numberContent;
        Language = language;
        Until = until;
    }
}
