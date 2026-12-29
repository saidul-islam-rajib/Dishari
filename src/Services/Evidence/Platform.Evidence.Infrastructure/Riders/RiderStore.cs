using Microsoft.EntityFrameworkCore;
using Platform.Evidence.Application.Riders;
using Platform.Evidence.Domain.Reports;
using Platform.Evidence.Domain.Trust;
using Platform.Evidence.Domain.Uploads;
using Platform.Evidence.Infrastructure.Persistence;

namespace Platform.Evidence.Infrastructure.Riders;

internal sealed class RiderStore(EvidenceContext context) : IRiderStore
{
    private const string Noticed =
        """
        SELECT noticed.id AS "Value"
        FROM (
            SELECT report.reporter_id AS id
            FROM reports AS report
            WHERE report.sent_at > {0}
                AND EXISTS (SELECT 1 FROM unnest(report.signs) AS sign WHERE sign <> {1})
            UNION SELECT upload.owner_id FROM uploads AS upload WHERE upload.state = {2}
            UNION SELECT step.account_id FROM misuse_steps AS step
            UNION SELECT sender.account_id FROM senders AS sender WHERE sender.trusted
        ) AS noticed
        WHERE noticed.id IS NOT NULL AND ({3}::uuid IS NULL OR noticed.id < {3}::uuid)
        ORDER BY noticed.id DESC
        LIMIT {4}
        """;

    public async Task<IReadOnlyList<Guid>> ListNoticedAsync(
        DateTimeOffset since, Guid? before, int size, CancellationToken cancellationToken) =>
        await context.Database
            .SqlQueryRaw<Guid>(
                Noticed,
                since,
                nameof(FraudSign.NewRider),
                nameof(UploadState.Locked),
                (object?)before ?? DBNull.Value,
                size)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Guid>> ListReportersAsync(ReportId id, CancellationToken cancellationToken)
    {
        var lead = await context.Reports
            .Where(report => report.Id == id)
            .Select(report => report.LeadId ?? report.Id)
            .FirstOrDefaultAsync(cancellationToken);
        return await context.Reports
            .Where(report => (report.Id == lead || report.LeadId == lead) && report.ReporterId != null)
            .Select(report => report.ReporterId!.Value)
            .Distinct()
            .OrderBy(reporter => reporter)
            .ToListAsync(cancellationToken);
    }

    public async Task<bool> IsKnownAsync(Guid accountId, CancellationToken cancellationToken) =>
        await context.Senders.AnyAsync(sender => sender.AccountId == accountId && sender.LeftAt == null, cancellationToken)
        || await context.Reports.AnyAsync(report => report.ReporterId == accountId, cancellationToken)
        || await context.MisuseSteps.AnyAsync(step => step.AccountId == accountId, cancellationToken)
        || await context.Uploads.AnyAsync(upload => upload.OwnerId == accountId, cancellationToken);

    public async Task<IReadOnlyList<RiderFacts>> ReadAsync(
        IReadOnlyCollection<Guid> accountIds, DateTimeOffset since, CancellationToken cancellationToken)
    {
        Guid?[] ids = [.. accountIds];
        var trusted = await context.Senders
            .Where(sender => accountIds.Contains(sender.AccountId) && sender.Trusted)
            .Select(sender => sender.AccountId)
            .ToHashSetAsync(cancellationToken);
        var locked = await context.Uploads
            .Where(upload => ids.Contains(upload.OwnerId) && upload.State == UploadState.Locked)
            .GroupBy(upload => upload.OwnerId)
            .ToDictionaryAsync(group => group.Key!.Value, group => group.Count(), cancellationToken);
        var reports = (await context.Reports
            .Where(report => ids.Contains(report.ReporterId) && report.SentAt > since)
            .Select(report => new { report.ReporterId, report.State, report.Signs })
            .ToListAsync(cancellationToken))
            .ToLookup(report => report.ReporterId!.Value, report => new PastReport(report.State, report.Signs));
        var steps = (await context.MisuseSteps.AsNoTracking()
            .Where(step => accountIds.Contains(step.AccountId))
            .ToListAsync(cancellationToken))
            .ToLookup(step => step.AccountId);
        return
        [
            .. accountIds.Select(id => new RiderFacts(
                id, trusted.Contains(id), locked.GetValueOrDefault(id), [.. reports[id]], [.. steps[id]])),
        ];
    }
}
