using Microsoft.EntityFrameworkCore;
using Platform.Evidence.Application.Reviews;
using Platform.Evidence.Domain.Reports;
using Platform.Evidence.Infrastructure.Persistence;

namespace Platform.Evidence.Infrastructure.Reports;

public sealed class DoubtStore(EvidenceContext context) : IDoubtStore
{
    private const string Doubted =
        """
        SELECT report.id AS "Value"
        FROM reports AS report
        WHERE report.doubted_at IS NOT NULL
            AND NOT EXISTS (SELECT 1 FROM known_holes AS hole WHERE hole.hole_id = report.id AND hole.gone)
            AND ({0}::uuid IS NULL OR (report.doubted_at, report.id) >
                (SELECT last.doubted_at, last.id FROM reports AS last WHERE last.id = {0}::uuid))
        ORDER BY report.doubted_at, report.id
        LIMIT {1}
        """;

    public async Task<IReadOnlyList<Report>> ListOfAsync(Guid reporterId, CancellationToken cancellationToken) =>
        await context.Reports.Where(report => report.ReporterId == reporterId).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Report>> ListGroupsAsync(
        IReadOnlyCollection<ReportId> leads, CancellationToken cancellationToken)
    {
        ReportId?[] ids = [.. leads];
        return ids.Length == 0
            ? []
            : await context.Reports
                .Where(report => ids.Contains(report.Id) || ids.Contains(report.LeadId))
                .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Report>> ListDoubtedAsync(Guid? after, int size, CancellationToken cancellationToken)
    {
        var found = await context.Database.SqlQueryRaw<Guid>(Doubted, (object?)after ?? DBNull.Value, size)
            .ToListAsync(cancellationToken);
        ReportId[] ids = [.. found.Select(ReportId.From)];
        return await context.Reports.AsNoTracking()
            .Where(report => ids.Contains(report.Id))
            .OrderBy(report => report.DoubtedAt).ThenBy(report => report.Id)
            .ToListAsync(cancellationToken);
    }
}
