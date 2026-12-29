using FluentValidation;
using Platform.Application;
using Platform.Domain;
using Platform.Evidence.Application.Access;
using Platform.Evidence.Contracts.Events;
using Platform.Evidence.Domain.Misuse;

namespace Platform.Evidence.Application.Misuse;

public sealed record AskStepReview(Guid Id, string? Text) : ICommand<OwnStep>
{
    public static AccessRule Access { get; } = AccessRule.SignedIn;
}

public sealed class AskStepReviewValidator : AbstractValidator<AskStepReview>
{
    public AskStepReviewValidator()
    {
        RuleFor(request => request.Id).NotEmpty().WithErrorCode(RequestErrorCodes.Required);
        RuleFor(request => request.Text).Cascade(CascadeMode.Stop)
            .NotEmpty().WithErrorCode(RequestErrorCodes.Required)
            .MaximumLength(MisuseStep.LongestQuestion).WithErrorCode(RequestErrorCodes.TooLong);
    }
}

public sealed class AskStepReviewHandler(IMisuseStore steps, ICurrentUser user, TimeProvider clock)
    : IRequestHandler<AskStepReview, OwnStep>
{
    public async Task<Result<OwnStep>> HandleAsync(AskStepReview request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (await steps.FindAsync(new StepId(request.Id), cancellationToken) is not { } step
            || step.AccountId != user.AccountId)
        {
            return new Error(MisuseErrorCodes.Unknown, ErrorKind.NotFound, "id");
        }

        var asked = step.Ask(request.Text!.Trim(), clock.GetUtcNow());
        return asked.Succeeded ? OwnStep.Of(step) : Result.Failure<OwnStep>(asked.Errors);
    }
}

public sealed record ListStepReviews : IQuery<IReadOnlyList<StepReview>>
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.ManageRiders);
}

public sealed record StepReview(StepView Step, bool MayDecide);

public sealed class ListStepReviewsHandler(IMisuseStore steps, ICurrentUser user, TimeProvider clock)
    : IRequestHandler<ListStepReviews, IReadOnlyList<StepReview>>
{
    public async Task<Result<IReadOnlyList<StepReview>>> HandleAsync(
        ListStepReviews request, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var asked = await steps.ListAskedAsync(cancellationToken);
        return Result.Success<IReadOnlyList<StepReview>>(
            [.. asked
                .Where(step => step.IsInForce(now))
                .Select(step => new StepReview(StepView.Of(step, now), step.MayBeReviewedBy(user.AccountId!.Value)))]);
    }
}

public sealed record DecideStepReview(Guid Id, bool Lift, string? Reason) : ICommand<StepView>, IAudited
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.ManageRiders);

    public AuditSubject Audit => new(Lift ? "misuse.review_lifted" : "misuse.review_kept", Id.ToString(), Reason);
}

public sealed class DecideStepReviewValidator : AbstractValidator<DecideStepReview>
{
    public DecideStepReviewValidator()
    {
        RuleFor(request => request.Id).NotEmpty().WithErrorCode(RequestErrorCodes.Required);
        RuleFor(request => request.Reason).NotEmpty().WithErrorCode(RequestErrorCodes.Required);
    }
}

public sealed class DecideStepReviewHandler(
    IMisuseStore steps, ICurrentUser user, IIdentifierSource identifiers, TimeProvider clock)
    : IRequestHandler<DecideStepReview, StepView>
{
    public async Task<Result<StepView>> HandleAsync(DecideStepReview request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (await steps.FindAsync(new StepId(request.Id), cancellationToken) is not { } step)
        {
            return new Error(MisuseErrorCodes.Unknown, ErrorKind.NotFound, "id");
        }

        var now = clock.GetUtcNow();
        var answered = step.Answer(
            user.AccountId!.Value, request.Lift, request.Reason!.Trim(), identifiers.Next(), now);
        return answered.Succeeded ? StepView.Of(step, now) : Result.Failure<StepView>(answered.Errors);
    }
}

public sealed class TellAboutBlock(IEventPublisher publisher) : IDomainEventHandler<BlockChanged>
{
    public Task HandleAsync(BlockChanged domainEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);
        return publisher.PublishAsync(
            new RiderBlockChanged(domainEvent.AccountId, domainEvent.Blocked), domainEvent.AccountId.ToString());
    }
}

public sealed class CarryBlock(IMisuseStore steps, IIdentifierSource identifiers, TimeProvider clock)
{
    public async Task<Result<Unit>> CarryAsync(Guid from, Guid to, CancellationToken cancellationToken)
    {
        await steps.WaitForTurnAsync(to, cancellationToken);
        var now = clock.GetUtcNow();
        var known = await steps.ListAsync(from, cancellationToken);

        if (known.FirstOrDefault(step => step.Kind == StepKind.Block && step.IsInForce(now)) is { } block
            && !new Standing(await steps.ListAsync(to, cancellationToken), now).IsBlocked)
        {
            steps.Add(block.CopyTo(new StepId(identifiers.Next()), to, identifiers.Next(), now));
        }

        return Unit.Value;
    }
}
