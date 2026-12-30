using System.Security.Cryptography;
using FluentValidation;
using Platform.Application;
using Platform.Dangers;
using Platform.Dangers.Catalog;
using Platform.Domain;
using Platform.Evidence.Application.Access;
using Platform.Evidence.Application.Reports;
using Platform.Evidence.Application.Training;
using Platform.Evidence.Contracts.Events;
using Platform.Evidence.Domain.Reports;

namespace Platform.Evidence.Application.Reviews;

public sealed record DecisionView(
    int Number,
    ReviewKind Kind,
    DangerDetails? Hole,
    string? Reason,
    Guid? ReviewerId,
    bool SecondLook,
    DateTimeOffset DecidedAt,
    DateTimeOffset? UndoneAt,
    Guid? UndoneBy)
{
    public static DecisionView Of(ReviewDecision decision)
    {
        ArgumentNullException.ThrowIfNull(decision);
        return new DecisionView(
            decision.Number,
            decision.Kind,
            decision.Hole,
            decision.Reason,
            decision.ReviewerId,
            decision.IsSecondLook,
            decision.DecidedAt,
            decision.UndoneAt,
            decision.UndoneBy);
    }
}

public sealed record DecideReview(Guid Id, ReviewKind Kind, DangerInput? Hole, string? Reason) : ICommand<DecisionView>, IAudited
{
    private static readonly Dictionary<ReviewKind, string> _actions = new()
    {
        [ReviewKind.Approve] = "reviews.approve",
        [ReviewKind.Reject] = "reviews.reject",
        [ReviewKind.CantTell] = "reviews.cant_tell",
    };

    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.ReviewReports);

    public AuditSubject Audit => new(
        _actions.GetValueOrDefault(Kind, "reviews.reject"),
        Id.ToString(),
        Kind == ReviewKind.Approve && string.IsNullOrWhiteSpace(Reason) ? Hole?.Type : Reason);
}

public sealed class DecideReviewValidator : AbstractValidator<DecideReview>
{
    public DecideReviewValidator()
    {
        RuleFor(request => request.Kind).IsInEnum().WithErrorCode(RequestErrorCodes.WrongFormat);
        RuleFor(request => request.Hole).NotNull().WithErrorCode(RequestErrorCodes.Required)
            .When(request => request.Kind == ReviewKind.Approve);
        RuleFor(request => request.Hole).Null().WithErrorCode(ReviewErrorCodes.NoHole)
            .When(request => request.Kind != ReviewKind.Approve);
        RuleFor(request => request.Hole!).SetValidator(new DangerInputValidator())
            .When(request => request is { Kind: ReviewKind.Approve, Hole: not null });
    }
}

public sealed class DecideReviewHandler(
    ReviewDesk desk,
    IReportStore reports,
    IReviewStore reviews,
    ReportRules rules,
    HoleProof proof,
    SameHole holes,
    ReviewLessons lessons,
    ISettings settings,
    IIdentifierSource identifiers,
    TimeProvider clock) : IRequestHandler<DecideReview, DecisionView>
{
    private const int Whole = 100;

    public async Task<Result<DecisionView>> HandleAsync(DecideReview request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var id = new ReportId(request.Id);
        var hole = request.Hole is { } input ? input.ToDetails() with { Source = DangerSource.Rider } : null;
        var judgement = new Judgement(request.Kind, hole, request.Reason?.Trim());

        if (await reports.FindAsync(id, cancellationToken) is { Decisions: > 0 } decided
            && await reviews.FindDecisionAsync(id, decided.Decisions, cancellationToken) is { } last
            && last.IsSameAs(judgement, desk.ReviewerId))
        {
            return DecisionView.Of(last);
        }

        var found = await desk.FindHeldAsync(request.Id, cancellationToken);
        var allowed = found.Succeeded && hole is not null ? rules.Check(hole) : Unit.Value;

        if (!found.Succeeded || !allowed.Succeeded)
        {
            return Result.Failure<DecisionView>([.. found.Errors, .. allowed.Errors]);
        }

        var values = await settings.ReadAsync(cancellationToken);
        var report = found.Value;
        var policy = new ReviewPolicy(
            values.WholeNumber(EvidenceSettings.UnsureReviewers),
            RandomNumberGenerator.GetInt32(Whole) < values.WholeNumber(EvidenceSettings.SecondLookPercent));
        var decision = report.Decide(judgement, desk.ReviewerId, policy, identifiers.Next(), clock.GetUtcNow());
        reviews.Add(decision);
        await holes.FollowAsync(report, cancellationToken);
        await proof.PointAsync(id.Value, report.State == ReportState.Approved ? id.Value : null, cancellationToken);
        await lessons.AddAsync(report, cancellationToken);

        return DecisionView.Of(decision);
    }
}

public sealed record UndoReview(Guid Id, int Number, string? Reason) : ICommand<DecisionView>, IAudited
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.ReviewReports);

    public AuditSubject Audit => new("reviews.undo", Id.ToString(), Reason);
}

public sealed class UndoReviewHandler(
    ReviewDesk desk,
    IReportStore reports,
    IReviewStore reviews,
    HoleProof proof,
    SameHole holes,
    IIdentifierSource identifiers,
    TimeProvider clock) : IRequestHandler<UndoReview, DecisionView>
{
    public async Task<Result<DecisionView>> HandleAsync(UndoReview request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var id = new ReportId(request.Id);

        if (await reports.FindAsync(id, cancellationToken) is not { } report
            || await reviews.FindDecisionAsync(id, request.Number, cancellationToken) is not { } decision)
        {
            return new Error(ReportErrorCodes.Unknown, ErrorKind.NotFound, "id");
        }

        var undone = report.Undo(decision, desk.ReviewerId, request.Reason?.Trim(), identifiers.Next(), clock.GetUtcNow());

        if (!undone.Succeeded)
        {
            return Result.Failure<DecisionView>(undone.Errors);
        }

        await holes.FollowAsync(report, cancellationToken);
        await proof.PointAsync(id.Value, null, cancellationToken);
        return DecisionView.Of(decision);
    }
}

public sealed class TellAboutHole(IEventPublisher publisher) : IDomainEventHandler<HoleJudged>
{
    public Task HandleAsync(HoleJudged domainEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);
        var id = domainEvent.ReportId.Value;
        return publisher.PublishAsync(
            new HoleDecided(
                id,
                domainEvent.Number,
                domainEvent.Approved,
                Describe(domainEvent.Hole),
                domainEvent.SeenAt,
                domainEvent.By,
                domainEvent.OccurredAt,
                domainEvent.Reason),
            id.ToString());
    }

    private static HoleDetails Describe(DangerDetails hole) => new()
    {
        Type = hole.Type,
        Latitude = hole.Place.Latitude,
        Longitude = hole.Place.Longitude,
        Direction = hole.Direction,
        Lane = hole.Lane?.ToString(),
        Road = hole.Road.ToString(),
        Height = hole.Height.ToString(),
        NearOtherRoad = hole.NearOtherRoad,
        Size = hole.Size is { } size ? new HoleSize(size.DepthCm, size.WidthCm, size.LengthCm, size.SharpEdge) : null,
        ChosenLevel = hole.ChosenLevel?.ToString(),
        Source = hole.Source.ToString(),
        Note = hole.Note,
    };
}
