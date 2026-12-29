using Microsoft.EntityFrameworkCore;
using Platform.Evidence.Application.Reviews;
using Platform.Evidence.Domain.Reports;
using Platform.Evidence.Infrastructure.Persistence;

namespace Platform.Evidence.Infrastructure.Reports;

internal sealed class ReviewStore(EvidenceContext context) : IReviewStore
{
    private const string Waiting =
        """
        SELECT report.id AS "Value"
        FROM reports AS report
        WHERE report.state = 'Waiting'
            AND report.reporter_id IS DISTINCT FROM {0}
            AND (report.held_until IS NULL OR report.held_until <= {1})
            AND (report.sent_at <= {2} OR NOT EXISTS (
                SELECT 1
                FROM unnest(report.files) AS file
                LEFT JOIN uploads AS upload ON upload.id = file AND upload.owner_id = report.reporter_id
                WHERE upload.id IS NULL OR upload.state IN ('Open', 'Received')))
        """;

    public Task<Report?> FindHeldAsync(Guid reviewerId, DateTimeOffset now, CancellationToken cancellationToken) =>
        context.Reports
            .Where(report => report.State == ReportState.Waiting && report.HolderId == reviewerId && report.HeldUntil > now)
            .OrderBy(report => report.SentAt)
            .FirstOrDefaultAsync(cancellationToken);

    public async Task<Report?> FindNextAsync(ReviewNeed need, CancellationToken cancellationToken)
    {
        var next = await Read($"{Waiting} ORDER BY report.sent_at LIMIT 1 FOR UPDATE SKIP LOCKED", need)
            .ToListAsync(cancellationToken);
        return next.Count == 0
            ? null
            : await context.Reports.SingleAsync(report => report.Id == new ReportId(next[0]), cancellationToken);
    }

    public Task<int> CountAsync(ReviewNeed need, CancellationToken cancellationToken) =>
        Read(Waiting, need).CountAsync(cancellationToken);

    private IQueryable<Guid> Read(string query, ReviewNeed need) =>
        context.Database.SqlQueryRaw<Guid>(query, need.ReviewerId, need.Now, need.FilesNeededAfter);
}
