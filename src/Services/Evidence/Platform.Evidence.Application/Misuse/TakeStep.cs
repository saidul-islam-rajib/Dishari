using FluentValidation;
using Platform.Application;
using Platform.Domain;
using Platform.Evidence.Application.Access;
using Platform.Evidence.Domain.Misuse;

namespace Platform.Evidence.Application.Misuse;

public sealed record StepView(
    Guid Id,
    Guid AccountId,
    StepKind Kind,
    StepScope Scope,
    string Reason,
    Guid GivenBy,
    DateTimeOffset GivenAt,
    DateTimeOffset? EndsAt,
    DateTimeOffset? LiftedAt,
    Guid? LiftedBy,
    string? LiftReason,
    string? Question,
    DateTimeOffset? AskedAt,
    string? Reply,
    Guid? RepliedBy,
    DateTimeOffset? RepliedAt,
    bool InForce)
{
    public static StepView Of(MisuseStep step, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(step);
        return new StepView(
            step.Id.Value,
            step.AccountId,
            step.Kind,
            step.Scope,
            step.Reason,
            step.GivenBy,
            step.GivenAt,
            step.EndsAt,
            step.LiftedAt,
            step.LiftedBy,
            step.LiftReason,
            step.Question,
            step.AskedAt,
            step.Reply,
            step.RepliedBy,
            step.RepliedAt,
            step.IsInForce(now));
    }
}

public sealed record TakeStep(Guid AccountId, StepKind Kind, StepScope Scope, int? Hours, bool VerySerious, string? Reason)
    : ICommand<StepView>, IAudited
{
    private static readonly Dictionary<StepKind, string> _actions = new()
    {
        [StepKind.Warning] = "misuse.warning",
        [StepKind.UploadLimit] = "misuse.upload_limit",
        [StepKind.Suspension] = "misuse.suspension",
        [StepKind.Block] = "misuse.block",
    };

    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.ManageRiders);

    public AuditSubject Audit => new(
        _actions.GetValueOrDefault(Kind, "misuse.warning"), AccountId.ToString(), Reason);
}

public sealed class TakeStepValidator : AbstractValidator<TakeStep>
{
    public const int MostHours = 24 * 365;

    public TakeStepValidator()
    {
        RuleFor(request => request.AccountId).NotEmpty().WithErrorCode(RequestErrorCodes.Required);
        RuleFor(request => request.Kind).IsInEnum().WithErrorCode(RequestErrorCodes.WrongFormat);
        RuleFor(request => request.Scope).IsInEnum().WithErrorCode(RequestErrorCodes.WrongFormat);
        RuleFor(request => request.Reason).NotEmpty().WithErrorCode(RequestErrorCodes.Required);
        RuleFor(request => request.Hours).InclusiveBetween(1, MostHours).WithErrorCode(RequestErrorCodes.OutOfRange);
        RuleFor(request => request.Hours).Null().WithErrorCode(MisuseErrorCodes.LengthNotUsed)
            .When(request => request.Kind is StepKind.Warning or StepKind.Block);
    }
}

public sealed class TakeStepHandler(
    IMisuseStore steps,
    ISettings settings,
    ICurrentUser user,
    IIdentifierSource identifiers,
    TimeProvider clock) : IRequestHandler<TakeStep, StepView>
{
    public async Task<Result<StepView>> HandleAsync(TakeStep request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var by = user.AccountId!.Value;

        if (request.AccountId == by)
        {
            return new Error(MisuseErrorCodes.OwnAccount, ErrorKind.Forbidden, "accountId");
        }

        await steps.WaitForTurnAsync(request.AccountId, cancellationToken);
        var values = await settings.ReadAsync(cancellationToken);
        var now = clock.GetUtcNow();
        var known = await steps.ListAsync(request.AccountId, cancellationToken);

        if (new Standing(known, now).IsBlocked)
        {
            return new Error(MisuseErrorCodes.AlreadyBlocked, ErrorKind.Conflict, "accountId");
        }

        var since = now.AddDays(-values.WholeNumber(EvidenceSettings.MisuseDays));
        var allowed = StepOrder.Parse(values.List(EvidenceSettings.MisuseSteps))
            .Check(request.Kind, request.VerySerious, [.. known.Where(step => step.GivenAt > since)]);

        if (!allowed.Succeeded)
        {
            return Result.Failure<StepView>(allowed.Errors);
        }

        var plan = new StepPlan(
            request.Kind,
            request.Kind == StepKind.Suspension ? request.Scope : StepScope.Everything,
            FindLength(request, values),
            request.Reason!.Trim());
        var step = new MisuseStep(new StepId(identifiers.Next()), request.AccountId, plan, by, identifiers.Next(), now);
        steps.Add(step);
        return StepView.Of(step, now);
    }

    private static TimeSpan? FindLength(TakeStep request, SettingValues values) => request switch
    {
        { Hours: { } hours } => TimeSpan.FromHours(hours),
        { Kind: StepKind.UploadLimit } => TimeSpan.FromDays(values.WholeNumber(EvidenceSettings.UploadLimitDays)),
        { Kind: StepKind.Suspension } => TimeSpan.FromDays(values.WholeNumber(EvidenceSettings.SuspensionDays)),
        _ => null,
    };
}

public sealed record LiftStep(Guid Id, string? Reason) : ICommand<StepView>, IAudited
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.ManageRiders);

    public AuditSubject Audit => new("misuse.lift", Id.ToString(), Reason);
}

public sealed class LiftStepValidator : AbstractValidator<LiftStep>
{
    public LiftStepValidator()
    {
        RuleFor(request => request.Id).NotEmpty().WithErrorCode(RequestErrorCodes.Required);
        RuleFor(request => request.Reason).NotEmpty().WithErrorCode(RequestErrorCodes.Required);
    }
}

public sealed class LiftStepHandler(
    IMisuseStore steps, ICurrentUser user, IIdentifierSource identifiers, TimeProvider clock)
    : IRequestHandler<LiftStep, StepView>
{
    public async Task<Result<StepView>> HandleAsync(LiftStep request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (await steps.FindAsync(new StepId(request.Id), cancellationToken) is not { } step)
        {
            return new Error(MisuseErrorCodes.Unknown, ErrorKind.NotFound, "id");
        }

        if (step.AccountId == user.AccountId)
        {
            return new Error(MisuseErrorCodes.OwnAccount, ErrorKind.Forbidden, "id");
        }

        var now = clock.GetUtcNow();
        var lifted = step.Lift(user.AccountId!.Value, request.Reason!.Trim(), identifiers.Next(), now);
        return lifted.Succeeded ? StepView.Of(step, now) : Result.Failure<StepView>(lifted.Errors);
    }
}
