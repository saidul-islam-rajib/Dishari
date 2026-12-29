using Platform.Application;
using Platform.Domain;
using Platform.Evidence.Application.Access;
using Platform.Evidence.Application.Reports;
using Platform.Evidence.Domain.Reports;

namespace Platform.Evidence.Application.Reviews;

public sealed record ReviewedReport(ReportView Report, IReadOnlyList<ReportView> Joined, IReadOnlyList<DecisionView> Decisions);

public sealed record ReadReport(Guid Id) : IQuery<ReviewedReport>
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.ReviewReports);
}

public sealed class ReadReportHandler(IReportStore reports, IReviewStore reviews) : IRequestHandler<ReadReport, ReviewedReport>
{
    public async Task<Result<ReviewedReport>> HandleAsync(ReadReport request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var id = new ReportId(request.Id);

        if (await reports.FindAsync(id, cancellationToken) is not { } report)
        {
            return new Error(ReportErrorCodes.Unknown, ErrorKind.NotFound, "id");
        }

        var files = await reports.ListFilesAsync(report.Files, cancellationToken);
        var decisions = await reviews.ListDecisionsAsync(id, cancellationToken);
        var joined = await ReportView.ShowAsync(
            await reports.ListJoinedAsync(id, cancellationToken), reports, cancellationToken);
        return new ReviewedReport(ReportView.Of(report, files), joined, [.. decisions.Select(DecisionView.Of)]);
    }
}
