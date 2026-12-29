using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Platform.Application;
using Platform.Evidence.Application.Reviews;
using Platform.Evidence.Domain.Reports;
using Platform.Evidence.Infrastructure.Persistence;
using Platform.Persistence;

namespace Platform.Evidence.Infrastructure.Reports;

internal sealed class ReviewStore(EvidenceContext context) : IReviewStore
{
    private const string Waiting =
        """
        SELECT report.id AS "Value"
        FROM reports AS report
        WHERE report.lead_id IS NULL
            AND (report.state = 'Waiting' OR report.needs_second_look)
            AND NOT EXISTS (
                SELECT 1
                FROM reports AS own
                WHERE (own.id = report.id OR own.lead_id = report.id) AND own.reporter_id = {0})
            AND NOT EXISTS (
                SELECT 1
                FROM review_decisions AS decision
                WHERE decision.report_id = report.id AND decision.reviewer_id = {0} AND decision.undone_at IS NULL)
            AND (report.held_until IS NULL OR report.held_until <= {1})
            AND (report.sent_at <= {2} OR NOT EXISTS (
                SELECT 1
                FROM unnest(report.files) AS file
                LEFT JOIN uploads AS upload ON upload.id = file AND upload.owner_id = report.reporter_id
                WHERE upload.id IS NULL OR upload.state IN ('Open', 'Received')))
        """;

    public Task<Report?> FindHeldAsync(Guid reviewerId, DateTimeOffset now, CancellationToken cancellationToken) =>
        context.Reports
            .Where(report => (report.State == ReportState.Waiting || report.NeedsSecondLook) && report.HolderId == reviewerId && report.HeldUntil > now)
            .OrderBy(report => report.SentAt)
            .FirstOrDefaultAsync(cancellationToken);

    public async Task<Report?> FindNextAsync(ReviewNeed need, CancellationToken cancellationToken)
    {
        var next = await Read($"{Waiting} ORDER BY report.needs_second_look, report.sent_at LIMIT 1 FOR UPDATE SKIP LOCKED", need)
            .ToListAsync(cancellationToken);
        return next.Count == 0
            ? null
            : await context.Reports.SingleAsync(report => report.Id == new ReportId(next[0]), cancellationToken);
    }

    public Task<int> CountAsync(ReviewNeed need, CancellationToken cancellationToken) =>
        Read(Waiting, need).CountAsync(cancellationToken);

    public Task<ReviewDecision?> FindDecisionAsync(ReportId id, int number, CancellationToken cancellationToken) =>
        context.ReviewDecisions.SingleOrDefaultAsync(
            decision => decision.ReportId == id && decision.Number == number, cancellationToken);

    public async Task<IReadOnlyList<ReviewDecision>> ListDecisionsAsync(ReportId id, CancellationToken cancellationToken) =>
        await context.ReviewDecisions.AsNoTracking()
            .Where(decision => decision.ReportId == id)
            .OrderBy(decision => decision.Number)
            .ToListAsync(cancellationToken);

    public void Add(ReviewDecision decision) => context.ReviewDecisions.Add(decision);

    private IQueryable<Guid> Read(string query, ReviewNeed need) =>
        context.Database.SqlQueryRaw<Guid>(query, need.ReviewerId, need.Now, need.FilesNeededAfter);
}

internal sealed class ReviewDecisionMapping : IEntityTypeConfiguration<ReviewDecision>
{
    public void Configure(EntityTypeBuilder<ReviewDecision> builder)
    {
        builder.HasKey(decision => new { decision.ReportId, decision.Number });
        builder.HasOne<Report>().WithMany().HasForeignKey(decision => decision.ReportId);
        builder.Property(decision => decision.Kind).HasConversion<string>();
        builder.Property(decision => decision.Hole!).HasJson().IsRequired(false);
        builder.Property(decision => decision.Reason).HasMaxLength(AuditSubject.MaximumReasonLength);
    }
}
