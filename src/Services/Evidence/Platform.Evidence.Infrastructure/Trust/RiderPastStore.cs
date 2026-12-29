using System.Reflection;
using Microsoft.EntityFrameworkCore;
using Platform.Dangers.Catalog;
using Platform.Evidence.Application.Trust;
using Platform.Evidence.Domain.Reports;
using Platform.Evidence.Domain.Trust;
using Platform.Evidence.Infrastructure.Persistence;

namespace Platform.Evidence.Infrastructure.Trust;

internal sealed class RiderPastStore(EvidenceContext context) : IRiderPastStore
{
    private const string Company =
        """
        SELECT other.reporter_id AS "Value"
        FROM reports AS mine
        JOIN reports AS other
            ON (other.id = COALESCE(mine.lead_id, mine.id) OR other.lead_id = COALESCE(mine.lead_id, mine.id))
        WHERE mine.reporter_id = {0}
            AND mine.sent_at > {1}
            AND other.reporter_id = ANY({2})
            AND other.seen_at BETWEEN mine.seen_at - {3} AND mine.seen_at + {3}
        GROUP BY other.reporter_id
        HAVING COUNT(DISTINCT COALESCE(mine.lead_id, mine.id)) >= {4}
        """;

    public Task<DateTimeOffset?> FindFirstReportAsync(Guid reporterId, CancellationToken cancellationToken) =>
        context.Reports
            .Where(report => report.ReporterId == reporterId)
            .MinAsync(report => (DateTimeOffset?)report.SentAt, cancellationToken);

    public async Task<IReadOnlyList<PastReport>> ListAsync(
        Guid reporterId, DateTimeOffset since, CancellationToken cancellationToken) =>
        await context.Reports
            .Where(report => report.ReporterId == reporterId && report.SentAt > since)
            .Select(report => new PastReport(report.State, report.Signs))
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Sighting>> ListNeighboursAsync(
        Guid reporterId, DateTimeOffset seenAt, CancellationToken cancellationToken)
    {
        var measured = context.Reports.AsNoTracking()
            .Where(report => report.ReporterId == reporterId
                && report.Sighting.AccuracyMetres != null
                && !report.Sighting.Pretended);
        var before = await measured
            .Where(report => report.Sighting.SeenAt <= seenAt)
            .OrderByDescending(report => report.Sighting.SeenAt)
            .FirstOrDefaultAsync(cancellationToken);
        var after = await measured
            .Where(report => report.Sighting.SeenAt > seenAt)
            .OrderBy(report => report.Sighting.SeenAt)
            .FirstOrDefaultAsync(cancellationToken);
        return [.. new[] { before, after }.OfType<Report>().Select(report => report.Sighting)];
    }

    public Task<bool> HasCompanyAsync(Guid reporterId, CompanyRule rule, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(rule);
        return context.Database
            .SqlQueryRaw<Guid>(Company, reporterId, rule.Since, rule.Riders.ToArray(), rule.Within, rule.Holes)
            .AnyAsync(cancellationToken);
    }
}

internal static class TrustPointFile
{
    private const string Resource = "trust-points.json";

    public static TrustPoints Read() => CatalogFiles.Read<TrustPoints>(Assembly.GetExecutingAssembly(), Resource);
}
