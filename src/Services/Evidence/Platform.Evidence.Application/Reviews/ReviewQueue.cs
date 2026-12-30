using Platform.Application;
using Platform.Domain;
using Platform.Evidence.Application.Access;
using Platform.Evidence.Application.Reports;
using Platform.Evidence.Domain.Reports;
using Platform.Evidence.Domain.Trust;

namespace Platform.Evidence.Application.Reviews;

public sealed record ReviewNeed(Guid ReviewerId, DateTimeOffset Now, DateTimeOffset FilesNeededAfter);

public interface IReviewStore
{
    Task<Report?> FindHeldAsync(Guid reviewerId, DateTimeOffset now, CancellationToken cancellationToken);

    Task<Report?> FindNextAsync(ReviewNeed need, CancellationToken cancellationToken);

    Task<int> CountAsync(ReviewNeed need, CancellationToken cancellationToken);

    Task<ReviewDecision?> FindDecisionAsync(ReportId id, int number, CancellationToken cancellationToken);

    Task<IReadOnlyList<ReviewDecision>> ListDecisionsAsync(ReportId id, CancellationToken cancellationToken);

    void Add(ReviewDecision decision);
}

public sealed record ReviewItem(ReportView Report, IReadOnlyList<ReportView> Joined, Support Support, IReadOnlyList<FraudSign> Signs, DateTimeOffset HeldUntil, int SurePercent);

public sealed record ReviewTurn(ReviewItem? Item, int Waiting);

public sealed class ReviewDesk(
    IReviewStore reviews, IReportStore reports, ISettings settings, ICurrentUser user, TimeProvider clock)
{
    public Guid ReviewerId => user.AccountId!.Value;

    public async Task<ReviewNeed> ReadNeedAsync(CancellationToken cancellationToken)
    {
        var values = await settings.ReadAsync(cancellationToken);
        var now = clock.GetUtcNow();
        return new ReviewNeed(ReviewerId, now, now.AddMinutes(-values.WholeNumber(EvidenceSettings.FileWaitMinutes)));
    }

    public async Task<ReviewItem> HoldAsync(Report report, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(report);
        var values = await settings.ReadAsync(cancellationToken);
        var minutes = values.WholeNumber(EvidenceSettings.HoldMinutes);
        var until = clock.GetUtcNow().AddMinutes(minutes);
        report.Hold(ReviewerId, until);
        var view = ReportView.Of(report, await reports.ListFilesAsync(report.Files, cancellationToken));
        var trip = TimeSpan.FromMinutes(values.WholeNumber(EvidenceSettings.TripMinutes));
        var others = await reports.ListJoinedAsync(report.Id, cancellationToken);
        var joined = await ReportView.ShowAsync(others, reports, cancellationToken);
        Report[] all = [report, .. others];
        return new ReviewItem(
            view with { State = ReportState.Waiting },
            [.. joined.Select(other => other with { State = ReportState.Waiting })],
            Support.Of(all, trip),
            [.. all.SelectMany(other => other.Signs).Distinct().Order()],
            until,
            values.WholeNumber(EvidenceSettings.SurePercent));
    }

    public async Task<Result<Report>> FindHeldAsync(Guid id, CancellationToken cancellationToken)
    {
        if (await reports.FindAsync(new ReportId(id), cancellationToken) is not { } report)
        {
            return new Error(ReportErrorCodes.Unknown, ErrorKind.NotFound, "id");
        }

        var held = report.CheckHold(ReviewerId, clock.GetUtcNow());
        return held.Succeeded ? report : Result.Failure<Report>(held.Errors);
    }

    public async Task<ReviewTurn> TakeAsync(CancellationToken cancellationToken)
    {
        await reports.WaitForTurnAsync(ReviewerId, cancellationToken);
        var need = await ReadNeedAsync(cancellationToken);
        var report = await reviews.FindHeldAsync(ReviewerId, need.Now, cancellationToken)
            ?? await reviews.FindNextAsync(need, cancellationToken);
        var waiting = await reviews.CountAsync(need, cancellationToken);
        return new ReviewTurn(report is null ? null : await HoldAsync(report, cancellationToken), waiting);
    }
}

public sealed record TakeReview : ICommand<ReviewTurn>, IReservesWork
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.ReviewReports);
}

public sealed class TakeReviewHandler(ReviewDesk desk) : IRequestHandler<TakeReview, ReviewTurn>
{
    public async Task<Result<ReviewTurn>> HandleAsync(TakeReview request, CancellationToken cancellationToken) =>
        await desk.TakeAsync(cancellationToken);
}

public sealed record KeepReview(Guid Id) : ICommand<ReviewItem>, IReservesWork
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.ReviewReports);
}

public sealed class KeepReviewHandler(ReviewDesk desk) : IRequestHandler<KeepReview, ReviewItem>
{
    public async Task<Result<ReviewItem>> HandleAsync(KeepReview request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var found = await desk.FindHeldAsync(request.Id, cancellationToken);
        return found.Succeeded
            ? await desk.HoldAsync(found.Value, cancellationToken)
            : Result.Failure<ReviewItem>(found.Errors);
    }
}

public sealed record GiveReviewBack(Guid Id) : ICommand<Unit>, IReservesWork
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.ReviewReports);
}

public sealed class GiveReviewBackHandler(ReviewDesk desk) : IRequestHandler<GiveReviewBack, Unit>
{
    public async Task<Result<Unit>> HandleAsync(GiveReviewBack request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var found = await desk.FindHeldAsync(request.Id, cancellationToken);

        if (!found.Succeeded)
        {
            return Result.Failure<Unit>(found.Errors);
        }

        found.Value.LetGo();
        return Unit.Value;
    }
}
