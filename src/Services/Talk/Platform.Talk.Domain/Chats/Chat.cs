using Platform.Domain;

namespace Platform.Talk.Domain.Chats;

public readonly record struct ChatId(Guid Value) : IEntityId<ChatId>
{
    public static ChatId From(Guid value) => new(value);
}

public static class ChatErrorCodes
{
    public const string Unknown = "chats.unknown";
    public const string Closed = "chats.closed";
    public const string StoppedByYou = "chats.stopped_by_you";
    public const string WaitForAnswer = "chats.wait_for_answer";
    public const string TooMany = "chats.too_many";
    public const string UnknownQuick = "chats.unknown_quick_message";
}

public sealed record ChatSide(DateTimeOffset? StoppedAt = null, DateTimeOffset? LeftAt = null, int ReadUpTo = 0);

public sealed class Chat : AggregateRoot<ChatId>
{
    public Chat(ChatId id, Guid customerId, Guid riderId, DateTimeOffset now)
        : base(id) => (CustomerId, RiderId, OpenedAt, LastAt) = (customerId, riderId, now, now);

    private Chat()
    {
    }

    public Guid CustomerId { get; private set; }

    public Guid RiderId { get; private set; }

    public ChatSide Customer { get; private set; } = new();

    public ChatSide Rider { get; private set; } = new();

    public Guid? ActiveSubjectId { get; private set; }

    public DateTimeOffset OpenedAt { get; private set; }

    public DateTimeOffset? RideEndedAt { get; private set; }

    public DateTimeOffset LastAt { get; private set; }

    public int LastNumber { get; private set; }

    public Guid? WaitingBy { get; private set; }

    public int Waiting { get; private set; }

    public int Version { get; private set; } = 1;

    public bool Has(Guid accountId) => accountId == CustomerId || accountId == RiderId;

    public Guid OtherOf(Guid accountId) => accountId == CustomerId ? RiderId : CustomerId;

    public ChatSide SideOf(Guid accountId) => accountId == CustomerId ? Customer : Rider;

    public bool IsEmpty() => Customer.LeftAt is not null && Rider.LeftAt is not null;

    public void Begin(Guid subjectId)
    {
        ActiveSubjectId = subjectId;
        Answered();
        Version++;
    }

    public bool End(Guid subjectId, DateTimeOffset at)
    {
        RideEndedAt = RideEndedAt > at ? RideEndedAt : at;

        if (ActiveSubjectId != subjectId)
        {
            return false;
        }

        ActiveSubjectId = null;
        Answered();
        Version++;
        return true;
    }

    public Error? WhyClosed(Guid accountId, bool otherStopsAll)
    {
        if (SideOf(OtherOf(accountId)).LeftAt is not null)
        {
            return new Error(ChatErrorCodes.Closed, ErrorKind.Conflict);
        }

        if (ActiveSubjectId is not null)
        {
            return null;
        }

        if (SideOf(accountId).StoppedAt is not null)
        {
            return new Error(ChatErrorCodes.StoppedByYou, ErrorKind.Conflict);
        }

        return otherStopsAll || SideOf(OtherOf(accountId)).StoppedAt is not null ? new Error(ChatErrorCodes.Closed, ErrorKind.Conflict) : null;
    }

    public bool IsLate(DateTimeOffset endedBefore) => ActiveSubjectId is null && !(RideEndedAt >= endedBefore);

    public Error? WhyWait(Guid accountId, int mostWaiting) =>
        ActiveSubjectId is null && WaitingBy == accountId && Waiting >= mostWaiting ? new Error(ChatErrorCodes.WaitForAnswer, ErrorKind.Conflict) : null;

    public int Take(Guid accountId, DateTimeOffset now)
    {
        Waiting = WaitingBy == accountId ? Waiting + 1 : 1;
        WaitingBy = accountId;
        LastNumber++;
        LastAt = now;
        Read(accountId, LastNumber);
        Version++;
        return LastNumber;
    }

    public void Answer(Guid accountId, int number)
    {
        Answered();

        if (SideOf(accountId).ReadUpTo == number - 1)
        {
            Read(accountId, number);
        }

        Version++;
    }

    public void Read(Guid accountId, int number)
    {
        var side = SideOf(accountId);
        Set(accountId, side with { ReadUpTo = Math.Max(side.ReadUpTo, Math.Min(number, LastNumber)) });
    }

    public void Stop(Guid accountId, bool isStopped, DateTimeOffset now) =>
        Set(accountId, SideOf(accountId) with { StoppedAt = isStopped ? SideOf(accountId).StoppedAt ?? now : null });

    public void Leave(Guid accountId, DateTimeOffset now) => Set(accountId, SideOf(accountId) with { LeftAt = now });

    private void Answered() => (WaitingBy, Waiting) = (null, 0);

    private void Set(Guid accountId, ChatSide side)
    {
        if (accountId == CustomerId)
        {
            Customer = side;
        }
        else
        {
            Rider = side;
        }

        Version++;
    }
}
