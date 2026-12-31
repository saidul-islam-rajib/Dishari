using Platform.Domain;

namespace Platform.Support.Domain.Tickets;

public readonly record struct TicketMessageId(Guid Value) : IEntityId<TicketMessageId>
{
    public static TicketMessageId From(Guid value) => new(value);
}

public readonly record struct TicketStepId(Guid Value) : IEntityId<TicketStepId>
{
    public static TicketStepId From(Guid value) => new(value);
}

public readonly record struct SupportMemberId(Guid Value) : IEntityId<SupportMemberId>
{
    public static SupportMemberId From(Guid value) => new(value);
}

public enum TicketStepKind
{
    Given,
    PassedOnLate,
    Called,
    Closed,
    OpenedAgain,
    LookedAgain,
}

public sealed class TicketMessage : AggregateRoot<TicketMessageId>
{
    public TicketMessage(
        TicketMessageId id, SupportTicketId ticketId, Guid by, bool isFromTeam, byte[] textContent, DateTimeOffset at)
        : base(id)
    {
        TicketId = ticketId;
        By = by;
        IsFromTeam = isFromTeam;
        TextContent = textContent;
        At = at;
    }

    private TicketMessage()
    {
    }

    public SupportTicketId TicketId { get; private set; }

    public Guid By { get; private set; }

    public bool IsFromTeam { get; private set; }

    public byte[] TextContent { get; private set; } = [];

    public DateTimeOffset At { get; private set; }
}

public sealed class TicketStep : AggregateRoot<TicketStepId>
{
    public TicketStep(TicketStepId id, SupportTicketId ticketId, TicketStepKind kind, Guid? by, Guid? to, DateTimeOffset at)
        : base(id)
    {
        TicketId = ticketId;
        Kind = kind;
        By = by;
        To = to;
        At = at;
    }

    private TicketStep()
    {
    }

    public SupportTicketId TicketId { get; private set; }

    public TicketStepKind Kind { get; private set; }

    public Guid? By { get; private set; }

    public Guid? To { get; private set; }

    public DateTimeOffset At { get; private set; }
}

public sealed class SupportMember : AggregateRoot<SupportMemberId>
{
    public SupportMember(SupportMemberId id, string name)
        : base(id) => Name = name;

    private SupportMember()
    {
    }

    public string Name { get; private set; } = string.Empty;

    public void Rename(string name) => Name = name;
}
