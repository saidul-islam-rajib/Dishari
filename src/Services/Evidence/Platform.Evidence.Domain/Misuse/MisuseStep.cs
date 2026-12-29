using Platform.Domain;

namespace Platform.Evidence.Domain.Misuse;

public readonly record struct StepId(Guid Value) : IEntityId<StepId>
{
    public static StepId From(Guid value) => new(value);
}

public enum StepKind
{
    Warning,
    UploadLimit,
    Suspension,
    Block,
}

public enum StepScope
{
    Everything,
    Uploads,
}

public sealed record StepPlan(StepKind Kind, StepScope Scope, TimeSpan? Length, string Reason);

public sealed record BlockChanged(Guid EventId, DateTimeOffset OccurredAt, Guid AccountId, bool Blocked)
    : DomainEvent(EventId, OccurredAt);

public sealed class MisuseStep : AggregateRoot<StepId>
{
    public const int LongestQuestion = 1000;

    public MisuseStep(StepId id, Guid accountId, StepPlan plan, Guid givenBy, Guid eventId, DateTimeOffset now)
        : base(id)
    {
        ArgumentNullException.ThrowIfNull(plan);
        AccountId = accountId;
        Kind = plan.Kind;
        Scope = plan.Scope;
        Reason = plan.Reason;
        GivenBy = givenBy;
        GivenAt = now;
        EndsAt = now + plan.Length;

        if (Kind == StepKind.Block)
        {
            Raise(new BlockChanged(eventId, now, accountId, Blocked: true));
        }
    }

    private MisuseStep()
    {
    }

    public Guid AccountId { get; private set; }

    public StepKind Kind { get; private set; }

    public StepScope Scope { get; private set; }

    public string Reason { get; private set; } = string.Empty;

    public Guid GivenBy { get; private set; }

    public DateTimeOffset GivenAt { get; private set; }

    public DateTimeOffset? EndsAt { get; private set; }

    public DateTimeOffset? LiftedAt { get; private set; }

    public Guid? LiftedBy { get; private set; }

    public string? LiftReason { get; private set; }

    public string? Question { get; private set; }

    public DateTimeOffset? AskedAt { get; private set; }

    public string? Reply { get; private set; }

    public Guid? RepliedBy { get; private set; }

    public DateTimeOffset? RepliedAt { get; private set; }

    public bool IsInForce(DateTimeOffset now) => LiftedAt is null && !(EndsAt <= now);

    public bool MayBeReviewedBy(Guid staff) => staff != GivenBy && staff != AccountId;

    public MisuseStep CopyTo(StepId id, Guid accountId, Guid eventId, DateTimeOffset now) =>
        new(id, accountId, new StepPlan(Kind, Scope, EndsAt - now, Reason), GivenBy, eventId, now);

    public Result<Unit> Ask(string question, DateTimeOffset now)
    {
        if (!IsInForce(now))
        {
            return new Error(MisuseErrorCodes.Over, ErrorKind.Conflict, "id");
        }

        if (AskedAt is not null)
        {
            return new Error(MisuseErrorCodes.AskedBefore, ErrorKind.Conflict, "id");
        }

        Question = question;
        AskedAt = now;
        return Unit.Value;
    }

    public Result<Unit> Answer(Guid by, bool lift, string reply, Guid eventId, DateTimeOffset now)
    {
        if (AskedAt is null || RepliedAt is not null)
        {
            return new Error(MisuseErrorCodes.NotAsked, ErrorKind.Conflict, "id");
        }

        if (!MayBeReviewedBy(by))
        {
            return new Error(MisuseErrorCodes.SamePerson, ErrorKind.Forbidden, "id");
        }

        if (lift)
        {
            var lifted = Lift(by, reply, eventId, now);

            if (!lifted.Succeeded)
            {
                return lifted;
            }
        }

        Reply = reply;
        RepliedBy = by;
        RepliedAt = now;
        return Unit.Value;
    }

    public Result<Unit> Lift(Guid by, string reason, Guid eventId, DateTimeOffset now)
    {
        if (!IsInForce(now))
        {
            return new Error(MisuseErrorCodes.Over, ErrorKind.Conflict, "id");
        }

        LiftedAt = now;
        LiftedBy = by;
        LiftReason = reason;

        if (Kind == StepKind.Block)
        {
            Raise(new BlockChanged(eventId, now, AccountId, Blocked: false));
        }

        return Unit.Value;
    }
}

public static class MisuseErrorCodes
{
    public const string Unknown = "misuse.unknown";
    public const string Over = "misuse.over";
    public const string TooSoon = "misuse.too_soon";
    public const string NotUsed = "misuse.not_used";
    public const string OwnAccount = "misuse.own_account";
    public const string Blocked = "misuse.blocked";
    public const string AlreadyBlocked = "misuse.already_blocked";
    public const string AskedBefore = "misuse.asked_before";
    public const string NotAsked = "misuse.not_asked";
    public const string SamePerson = "misuse.same_person";
    public const string Suspended = "misuse.suspended";
    public const string LengthNotUsed = "misuse.length_not_used";
}
