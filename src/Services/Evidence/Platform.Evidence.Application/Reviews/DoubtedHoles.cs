using FluentValidation;
using Platform.Application;
using Platform.Dangers;
using Platform.Domain;
using Platform.Evidence.Application.Access;
using Platform.Evidence.Application.Reports;
using Platform.Evidence.Domain.Misuse;
using Platform.Evidence.Domain.Reports;
using Platform.Evidence.Domain.Trust;

namespace Platform.Evidence.Application.Reviews;

public interface IDoubtStore
{
    Task<IReadOnlyList<Report>> ListOfAsync(Guid reporterId, CancellationToken cancellationToken);

    Task<IReadOnlyList<Report>> ListGroupsAsync(IReadOnlyCollection<ReportId> leads, CancellationToken cancellationToken);

    Task<IReadOnlyList<Report>> ListDoubtedAsync(Guid? after, int size, CancellationToken cancellationToken);
}

public sealed class DoubtReports(IDoubtStore doubts) : IDomainEventHandler<BlockChanged>
{
    public async Task HandleAsync(BlockChanged domainEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);
        var own = await doubts.ListOfAsync(domainEvent.AccountId, cancellationToken);

        foreach (var report in own)
        {
            report.SetSign(FraudSign.BlockedRider, domainEvent.Blocked);
        }

        var groups = await doubts.ListGroupsAsync(
            [.. own.Select(report => report.HoleId).Distinct()], cancellationToken);

        foreach (var group in groups.GroupBy(report => report.HoleId))
        {
            var isDoubtful = group.Any(report => report.Signs.Contains(FraudSign.BlockedRider));
            group.Single(report => report.LeadId is null).Doubt(isDoubtful ? domainEvent.OccurredAt : null);
        }
    }
}

public sealed record DoubtedHole(
    Guid Id,
    int Number,
    string Type,
    Place Place,
    int Riders,
    int OtherRiders,
    DateTimeOffset DoubtedAt,
    bool MayDecide);

public sealed record ListDoubtedHoles(Guid? After, int? Size) : IQuery<Page<DoubtedHole>>
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.ReviewReports);
}

public sealed class ListDoubtedHolesValidator : AbstractValidator<ListDoubtedHoles>
{
    public ListDoubtedHolesValidator() => RuleFor(request => request.Size).IsPageSize();
}

public sealed class ListDoubtedHolesHandler(IDoubtStore doubts, ICurrentUser user)
    : IRequestHandler<ListDoubtedHoles, Page<DoubtedHole>>
{
    public async Task<Result<Page<DoubtedHole>>> HandleAsync(ListDoubtedHoles request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var size = request.Size ?? PageSize.Default;
        var leads = await doubts.ListDoubtedAsync(request.After, size + 1, cancellationToken);
        var groups = (await doubts.ListGroupsAsync([.. leads.Select(lead => lead.Id)], cancellationToken))
            .ToLookup(report => report.HoleId);
        return leads.Select(lead => Show(lead, [.. groups[lead.Id]])).ToPage(size);
    }

    private DoubtedHole Show(Report lead, Report[] group) => new(
        lead.Id.Value,
        lead.Decisions,
        lead.Hole!.Type,
        lead.Hole.Place,
        CountRiders(group),
        CountRiders(group.Where(report => !report.Signs.Contains(FraudSign.BlockedRider))),
        lead.DoubtedAt!.Value,
        group.All(report => report.ReporterId != user.AccountId));

    private static int CountRiders(IEnumerable<Report> reports) =>
        reports.Select(report => report.ReporterId).OfType<Guid>().Distinct().Count();
}

public sealed record KeepHole(Guid Id, string? Reason) : ICommand<Unit>, IAudited
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.ReviewReports);

    public AuditSubject Audit => new("reviews.keep_hole", Id.ToString(), Reason);
}

public sealed class KeepHoleValidator : AbstractValidator<KeepHole>
{
    public KeepHoleValidator() =>
        RuleFor(request => request.Reason).NotEmpty().WithErrorCode(RequestErrorCodes.Required);
}

public sealed class KeepHoleHandler(IReportStore reports, IDoubtStore doubts, ICurrentUser user)
    : IRequestHandler<KeepHole, Unit>
{
    public async Task<Result<Unit>> HandleAsync(KeepHole request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var id = new ReportId(request.Id);

        if (await reports.FindAsync(id, cancellationToken) is not { LeadId: null } lead)
        {
            return new Error(ReportErrorCodes.Unknown, ErrorKind.NotFound, "id");
        }

        if (lead.DoubtedAt is null)
        {
            return new Error(ReviewErrorCodes.NotDoubted, ErrorKind.Conflict, "id");
        }

        var group = await doubts.ListGroupsAsync([id], cancellationToken);

        if (group.Any(report => report.ReporterId == user.AccountId))
        {
            return new Error(ReviewErrorCodes.OwnReport, ErrorKind.Forbidden, "id");
        }

        lead.Doubt(null);
        return Unit.Value;
    }
}
