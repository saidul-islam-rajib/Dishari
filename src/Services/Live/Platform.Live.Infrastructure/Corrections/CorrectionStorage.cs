using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Platform.Live.Application.Corrections;
using Platform.Live.Domain.Corrections;
using Platform.Live.Infrastructure.Persistence;
using Platform.Persistence;

namespace Platform.Live.Infrastructure.Corrections;

internal sealed class CorrectionStore(LiveContext context) : ICorrectionStore
{
    public Task LockAsync(Guid id, CancellationToken cancellationToken) =>
        context.Database.ExecuteSqlAsync(
            $"SELECT pg_advisory_xact_lock(hashtextextended({$"correction {id}"}, 0))", cancellationToken);

    public Task<PlaceCorrection?> FindAsync(PlaceCorrectionId id, CancellationToken cancellationToken) =>
        context.PlaceCorrections.SingleOrDefaultAsync(correction => correction.Id == id, cancellationToken);

    public async Task<IReadOnlyList<PlaceCorrection>> ListWaitingAsync(CancellationToken cancellationToken) =>
        await context.PlaceCorrections.AsNoTracking()
            .Where(correction => correction.State == CorrectionState.Waiting)
            .OrderBy(correction => correction.SentAt).ThenBy(correction => correction.Id)
            .ToListAsync(cancellationToken);

    public Task<int> CountAsync(Guid accountId, DateTimeOffset since, CancellationToken cancellationToken) =>
        context.PlaceCorrections.CountAsync(
            correction => correction.AccountId == accountId && correction.SentAt > since, cancellationToken);

    public Task ForgetAsync(Guid accountId, CancellationToken cancellationToken) =>
        context.PlaceCorrections
            .Where(correction => correction.AccountId == accountId)
            .ExecuteUpdateAsync(
                change => change
                    .SetProperty(correction => correction.AccountId, (Guid?)null)
                    .SetProperty(correction => correction.Note, (string?)null),
                cancellationToken);

    public void Add(PlaceCorrection correction) => context.PlaceCorrections.Add(correction);
}

internal sealed class PlaceCorrectionMapping : IEntityTypeConfiguration<PlaceCorrection>
{
    public void Configure(EntityTypeBuilder<PlaceCorrection> builder)
    {
        builder.Ignore(correction => correction.Position);
        builder.Property(correction => correction.Thing).HasConversion<string>();
        builder.Property(correction => correction.State).HasConversion<string>();
        builder.HasIndex(correction => new { correction.State, correction.SentAt });
        builder.HasIndex(correction => new { correction.AccountId, correction.SentAt });
    }
}
