using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Platform.Evidence.Application.Warnings;
using Platform.Evidence.Domain.Warnings;
using Platform.Evidence.Infrastructure.Persistence;

namespace Platform.Evidence.Infrastructure.Warnings;

public sealed class WarningStore(EvidenceContext context) : IWarningStore
{
    public Task WaitForTurnAsync(Guid riderId, CancellationToken cancellationToken) =>
        context.Database.ExecuteSqlAsync(
            $"SELECT pg_advisory_xact_lock(hashtextextended({$"warning {riderId}"}, 0))", cancellationToken);

    public Task<WrongWarning?> FindAsync(Guid riderId, Guid holeId, CancellationToken cancellationToken) =>
        context.WrongWarnings.SingleOrDefaultAsync(
            warning => warning.RiderId == riderId && warning.HoleId == holeId, cancellationToken);

    public Task<int> CountAsync(Guid riderId, DateTimeOffset since, CancellationToken cancellationToken) =>
        context.WrongWarnings.CountAsync(
            warning => warning.RiderId == riderId && warning.SentAt > since, cancellationToken);

    public Task ForgetAsync(Guid riderId, CancellationToken cancellationToken) =>
        context.WrongWarnings.Where(warning => warning.RiderId == riderId).ExecuteDeleteAsync(cancellationToken);

    public void Add(WrongWarning warning) => context.WrongWarnings.Add(warning);
}

internal sealed class WrongWarningMapping : IEntityTypeConfiguration<WrongWarning>
{
    public void Configure(EntityTypeBuilder<WrongWarning> builder)
    {
        builder.HasIndex(warning => new { warning.RiderId, warning.HoleId }).IsUnique();
        builder.HasIndex(warning => new { warning.RiderId, warning.SentAt });
    }
}
