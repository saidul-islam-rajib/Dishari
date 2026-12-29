using FluentValidation;
using Platform.Application;
using Platform.Dangers;
using Platform.Domain;
using Platform.Evidence.Application.Access;
using Platform.Evidence.Application.Reports;
using Platform.Evidence.Domain.Visits;

namespace Platform.Evidence.Application.Visits;

public sealed record VisitView(
    Guid Id, Guid VisitorId, VisitResult Result, Place Place, double AccuracyMetres, DateTimeOffset SeenAt, ReportFileView File)
    : IPersonRecord;

public sealed record ListVisits(Guid HoleId, Guid? After, int? Size) : IQuery<Page<VisitView>>
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.ReviewReports);
}

public sealed class ListVisitsValidator : AbstractValidator<ListVisits>
{
    public ListVisitsValidator() => RuleFor(request => request.Size).IsPageSize();
}

public sealed class ListVisitsHandler(IVisitStore visits, IReportStore reports) : IRequestHandler<ListVisits, Page<VisitView>>
{
    public async Task<Result<Page<VisitView>>> HandleAsync(ListVisits request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var size = request.Size ?? PageSize.Default;
        var found = await visits.ListProvenAsync(request.HoleId, request.After, size + 1, cancellationToken);
        var files = await reports.ListFilesAsync([.. found.Select(visit => visit.FileId)], cancellationToken);
        return found.Select(visit => new VisitView(
            visit.Id.Value,
            visit.VisitorId,
            visit.Result,
            visit.Sight.Place,
            visit.AccuracyMetres,
            visit.SeenAt,
            ReportFileView.Of(visit.FileId, files.SingleOrDefault(file => file.Id.Value == visit.FileId)))).ToPage(size);
    }
}
