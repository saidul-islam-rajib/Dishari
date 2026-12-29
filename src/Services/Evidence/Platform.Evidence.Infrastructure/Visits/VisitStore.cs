using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Platform.Evidence.Application.Visits;
using Platform.Evidence.Domain.Visits;
using Platform.Evidence.Infrastructure.Persistence;

namespace Platform.Evidence.Infrastructure.Visits;

public sealed class VisitStore(EvidenceContext context) : IVisitStore
{
    public Task WaitForTurnAsync(Guid visitorId, CancellationToken cancellationToken) =>
        context.Database.ExecuteSqlAsync(
            $"SELECT pg_advisory_xact_lock(hashtextextended({$"visit {visitorId}"}, 0))", cancellationToken);

    public Task<Visit?> FindAsync(VisitId id, CancellationToken cancellationToken) =>
        context.Visits.FirstOrDefaultAsync(visit => visit.Id == id, cancellationToken);

    public Task<Visit?> FindOfFileAsync(Guid visitorId, Guid fileId, CancellationToken cancellationToken) =>
        context.Visits.FirstOrDefaultAsync(visit => visit.VisitorId == visitorId && visit.FileId == fileId, cancellationToken);

    public async Task<IReadOnlyList<Visit>> ListProvenAsync(
        Guid holeId, Guid? after, int size, CancellationToken cancellationToken)
    {
        var proven = context.Visits.AsNoTracking().Where(visit => visit.HoleId == holeId && visit.ProvenAt != null);
        var last = after is { } id ? new VisitId(id) : default;
        return await proven
            .Where(visit => after == null || proven.Any(other => other.Id == last && other.SeenAt > visit.SeenAt))
            .OrderByDescending(visit => visit.SeenAt)
            .Take(size)
            .ToListAsync(cancellationToken);
    }

    public Task ForgetAsync(Guid visitorId, CancellationToken cancellationToken) =>
        context.Visits.Where(visit => visit.VisitorId == visitorId).ExecuteDeleteAsync(cancellationToken);

    public void Add(Visit visit) => context.Visits.Add(visit);
}

internal sealed class VisitMapping : IEntityTypeConfiguration<Visit>
{
    public void Configure(EntityTypeBuilder<Visit> builder)
    {
        builder.Property(visit => visit.Result).HasConversion<string>();
        builder.Ignore(visit => visit.Sight);
        builder.HasIndex(visit => new { visit.VisitorId, visit.FileId }).IsUnique();
        builder.HasIndex(visit => new { visit.HoleId, visit.SeenAt });
    }
}
