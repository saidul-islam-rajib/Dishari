using Platform.Domain;
using Platform.Talk.Domain.Chats;

namespace Platform.Talk.Domain.Calls;

public readonly record struct CallId(Guid Value) : IEntityId<CallId>
{
    public static CallId From(Guid value) => new(value);
}

public enum CallState
{
    Ringing,
    Talking,
    Ended,
    Missed,
    Declined,
    Cancelled,
}

public static class CallErrorCodes
{
    public const string Unknown = "calls.unknown";
    public const string Off = "calls.off";
    public const string Busy = "calls.busy";
    public const string AlreadyTalking = "calls.already_talking";
    public const string TooLate = "calls.too_late";
}

public sealed record CallLimits(TimeSpan RingFor, TimeSpan QuietFor, TimeSpan LongestTalk);

public sealed class Call : AggregateRoot<CallId>
{
    public Call(CallId id, ChatId chatId, int number, Guid by, Guid to, DateTimeOffset now)
        : base(id) => (ChatId, Number, By, To, StartedAt) = (chatId, number, by, to, now);

    private Call()
    {
    }

    public ChatId ChatId { get; private set; }

    public int Number { get; private set; }

    public Guid By { get; private set; }

    public Guid To { get; private set; }

    public CallState State { get; private set; }

    public DateTimeOffset StartedAt { get; private set; }

    public DateTimeOffset? AnsweredAt { get; private set; }

    public DateTimeOffset? EndedAt { get; private set; }

    public DateTimeOffset? CallerSeenAt { get; private set; }

    public DateTimeOffset? OtherSeenAt { get; private set; }

    public bool Has(Guid accountId) => accountId == By || accountId == To;

    public bool IsOpen() => State is CallState.Ringing or CallState.Talking;

    public int Seconds() => AnsweredAt is { } from && EndedAt is { } until ? (int)(until - from).TotalSeconds : 0;

    public bool Answer(Guid accountId, DateTimeOffset now)
    {
        if (State != CallState.Ringing || accountId != To)
        {
            return false;
        }

        (State, AnsweredAt, CallerSeenAt, OtherSeenAt) = (CallState.Talking, now, now, now);
        return true;
    }

    public void Keep(Guid accountId, DateTimeOffset now)
    {
        if (State != CallState.Talking)
        {
            return;
        }

        if (accountId == By)
        {
            CallerSeenAt = now;
        }
        else
        {
            OtherSeenAt = now;
        }
    }

    public void End(Guid accountId, DateTimeOffset now) => Close(
        State == CallState.Talking ? CallState.Ended : accountId == By ? CallState.Cancelled : CallState.Declined,
        now);

    public bool Settle(DateTimeOffset now, CallLimits limits)
    {
        ArgumentNullException.ThrowIfNull(limits);

        if (State == CallState.Ringing && now - StartedAt >= limits.RingFor)
        {
            Close(CallState.Missed, StartedAt + limits.RingFor);
            return true;
        }

        if (State != CallState.Talking)
        {
            return false;
        }

        var lastSeen = CallerSeenAt < OtherSeenAt ? CallerSeenAt!.Value : OtherSeenAt!.Value;
        var longest = AnsweredAt!.Value + limits.LongestTalk;

        if (now - lastSeen < limits.QuietFor && now < longest)
        {
            return false;
        }

        Close(CallState.Ended, now - lastSeen < limits.QuietFor || longest < lastSeen ? longest : lastSeen);
        return true;
    }

    private void Close(CallState state, DateTimeOffset at) => (State, EndedAt) = (state, at);
}
