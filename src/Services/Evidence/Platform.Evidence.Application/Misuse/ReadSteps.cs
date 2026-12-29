using Platform.Application;
using Platform.Domain;
using Platform.Evidence.Application.Access;
using Platform.Evidence.Domain.Misuse;

namespace Platform.Evidence.Application.Misuse;

public sealed record StepList(IReadOnlyList<StepView> Steps, StepKind? Next);

public sealed record ListSteps(Guid Id) : IQuery<StepList>
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.ManageRiders);
}

public sealed class ListStepsHandler(IMisuseStore steps, ISettings settings, TimeProvider clock)
    : IRequestHandler<ListSteps, StepList>
{
    public async Task<Result<StepList>> HandleAsync(ListSteps request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var values = await settings.ReadAsync(cancellationToken);
        var now = clock.GetUtcNow();
        var known = await steps.ListAsync(request.Id, cancellationToken);
        var since = now.AddDays(-values.WholeNumber(EvidenceSettings.MisuseDays));
        return new StepList(
            [.. known.Select(step => StepView.Of(step, now))],
            StepOrder.Parse(values.List(EvidenceSettings.MisuseSteps)).FindNext(known.Where(step => step.GivenAt > since)));
    }
}

public sealed record OwnStep(
    Guid Id, StepKind Kind, StepScope Scope, string Reason, DateTimeOffset GivenAt, DateTimeOffset? EndsAt,
    DateTimeOffset? AskedAt, string? Reply, bool Lifted)
{
    public static OwnStep Of(MisuseStep step)
    {
        ArgumentNullException.ThrowIfNull(step);
        return new OwnStep(step.Id.Value, step.Kind, step.Scope, step.Reason, step.GivenAt, step.EndsAt,
            step.AskedAt, step.Reply ?? step.LiftReason, step.LiftedAt is not null);
    }
}

public sealed record ListOwnSteps : IQuery<IReadOnlyList<OwnStep>>
{
    public static AccessRule Access { get; } = AccessRule.SignedIn;
}

public sealed class ListOwnStepsHandler(IMisuseStore steps, ISettings settings, ICurrentUser user, TimeProvider clock)
    : IRequestHandler<ListOwnSteps, IReadOnlyList<OwnStep>>
{
    public async Task<Result<IReadOnlyList<OwnStep>>> HandleAsync(ListOwnSteps request, CancellationToken cancellationToken)
    {
        var values = await settings.ReadAsync(cancellationToken);
        var now = clock.GetUtcNow();
        var shownAfter = now.AddDays(-values.WholeNumber(EvidenceSettings.WarningDays));
        var own = await steps.ListAsync(user.AccountId!.Value, cancellationToken);
        return Result.Success<IReadOnlyList<OwnStep>>(
            [.. own
                .Where(step => step.LiftedAt is { } lifted
                    ? lifted > shownAfter
                    : step.IsInForce(now) && (step.Kind != StepKind.Warning || step.GivenAt > shownAfter))
                .Select(OwnStep.Of)]);
    }
}
