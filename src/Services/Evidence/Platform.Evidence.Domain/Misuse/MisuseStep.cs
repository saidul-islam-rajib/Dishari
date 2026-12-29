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

public sealed class MisuseStep : AggregateRoot<StepId>
{
    public MisuseStep(StepId id, Guid accountId, StepPlan plan, Guid givenBy, DateTimeOffset now)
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

    public bool IsInForce(DateTimeOffset now) => LiftedAt is null && !(EndsAt <= now);

    public Result<Unit> Lift(Guid by, string reason, DateTimeOffset now)
    {
        if (!IsInForce(now))
        {
            return new Error(MisuseErrorCodes.Over, ErrorKind.Conflict, "id");
        }

        LiftedAt = now;
        LiftedBy = by;
        LiftReason = reason;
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
    public const string Suspended = "misuse.suspended";
    public const string LengthNotUsed = "misuse.length_not_used";
}
