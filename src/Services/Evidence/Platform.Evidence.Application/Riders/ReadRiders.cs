using FluentValidation;
using Platform.Application;
using Platform.Domain;
using Platform.Evidence.Application.Access;
using Platform.Evidence.Application.Misuse;
using Platform.Evidence.Application.Reports;
using Platform.Evidence.Domain.Misuse;
using Platform.Evidence.Domain.Reports;
using Platform.Evidence.Domain.Senders;
using Platform.Evidence.Domain.Trust;

namespace Platform.Evidence.Application.Riders;

public sealed record RiderFacts(
    Guid AccountId,
    bool Trusted,
    int LockedFiles,
    IReadOnlyList<PastReport> Reports,
    IReadOnlyList<MisuseStep> Steps);

public interface IRiderStore
{
    Task<IReadOnlyList<Guid>> ListNoticedAsync(
        DateTimeOffset since, Guid? before, int size, CancellationToken cancellationToken);

    Task<IReadOnlyList<Guid>> ListReportersAsync(ReportId id, CancellationToken cancellationToken);

    Task<bool> IsKnownAsync(Guid accountId, CancellationToken cancellationToken);

    Task<IReadOnlyList<RiderFacts>> ReadAsync(
        IReadOnlyCollection<Guid> accountIds, DateTimeOffset since, CancellationToken cancellationToken);
}

public sealed record RiderView(
    Guid AccountId,
    bool Trusted,
    int Trust,
    int Approved,
    int Rejected,
    IReadOnlyList<FraudSign> Signs,
    int LockedFiles,
    StepKind? Step) : IPersonRecord;

public sealed class RiderDesk(IRiderStore riders, TrustPoints points, ISettings settings, TimeProvider clock)
{
    public async Task<DateTimeOffset> ReadSinceAsync(CancellationToken cancellationToken) =>
        clock.GetUtcNow().AddDays(-(await settings.ReadAsync(cancellationToken)).WholeNumber(EvidenceSettings.TrustDays));

    public async Task<IReadOnlyList<RiderView>> ShowAsync(
        IReadOnlyList<Guid> accountIds, CancellationToken cancellationToken)
    {
        var facts = await riders.ReadAsync(accountIds, await ReadSinceAsync(cancellationToken), cancellationToken);
        var known = facts.ToDictionary(rider => rider.AccountId);
        var now = clock.GetUtcNow();
        return [.. accountIds.Select(id => Show(known[id], now))];
    }

    private RiderView Show(RiderFacts rider, DateTimeOffset now) => new(
        rider.AccountId,
        rider.Trusted,
        points.Count(rider.Reports),
        rider.Reports.Count(report => report.State == ReportState.Approved),
        rider.Reports.Count(report => report.State == ReportState.Rejected),
        [.. rider.Reports.SelectMany(report => report.Signs).Distinct().Order()],
        rider.LockedFiles,
        rider.Steps
            .Where(step => step.IsInForce(now))
            .OrderByDescending(step => step.Kind)
            .Select(step => (StepKind?)step.Kind)
            .FirstOrDefault());
}

public sealed record ListRiders(Guid? Before, int? Size) : IQuery<Page<RiderView>>
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.ManageRiders);
}

public sealed class ListRidersValidator : AbstractValidator<ListRiders>
{
    public ListRidersValidator() => RuleFor(request => request.Size).IsPageSize();
}

public sealed class ListRidersHandler(IRiderStore riders, RiderDesk desk) : IRequestHandler<ListRiders, Page<RiderView>>
{
    public async Task<Result<Page<RiderView>>> HandleAsync(ListRiders request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var size = request.Size ?? PageSize.Default;
        var since = await desk.ReadSinceAsync(cancellationToken);
        var noticed = await riders.ListNoticedAsync(since, request.Before, size + 1, cancellationToken);
        return (await desk.ShowAsync(noticed, cancellationToken)).ToPage(size);
    }
}

public sealed record ReadRider(Guid Id) : IQuery<RiderView>
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.ManageRiders);
}

public sealed class ReadRiderHandler(IRiderStore riders, RiderDesk desk) : IRequestHandler<ReadRider, RiderView>
{
    public async Task<Result<RiderView>> HandleAsync(ReadRider request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        return await riders.IsKnownAsync(request.Id, cancellationToken)
            ? (await desk.ShowAsync([request.Id], cancellationToken))[0]
            : new Error(SenderErrorCodes.Unknown, ErrorKind.NotFound, "id");
    }
}

public sealed record ListReporters(Guid Id) : IQuery<IReadOnlyList<RiderView>>
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.ManageRiders);
}

public sealed class ListReportersHandler(IRiderStore riders, RiderDesk desk)
    : IRequestHandler<ListReporters, IReadOnlyList<RiderView>>
{
    public async Task<Result<IReadOnlyList<RiderView>>> HandleAsync(
        ListReporters request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var reporters = await riders.ListReportersAsync(new ReportId(request.Id), cancellationToken);
        return Result.Success(await desk.ShowAsync(reporters, cancellationToken));
    }
}

public sealed record ListRiderReports(Guid Id, Guid? After, int? Size) : IQuery<Page<ReportView>>
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.ManageRiders);
}

public sealed class ListRiderReportsValidator : AbstractValidator<ListRiderReports>
{
    public ListRiderReportsValidator() => RuleFor(request => request.Size).IsPageSize();
}

public sealed class ListRiderReportsHandler(IReportStore reports) : IRequestHandler<ListRiderReports, Page<ReportView>>
{
    public async Task<Result<Page<ReportView>>> HandleAsync(
        ListRiderReports request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var size = request.Size ?? PageSize.Default;
        var sent = await reports.ListOfAsync(request.Id, request.After, size + 1, cancellationToken);
        return (await ReportView.ShowAsync(sent, reports, cancellationToken)).ToPage(size);
    }
}
