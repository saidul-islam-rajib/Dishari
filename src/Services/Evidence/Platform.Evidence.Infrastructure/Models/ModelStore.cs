using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Platform.Evidence.Application.Models;
using Platform.Evidence.Domain.Models;
using Platform.Evidence.Infrastructure.Persistence;
using Platform.Persistence;

namespace Platform.Evidence.Infrastructure.Models;

public sealed class ModelStore(EvidenceContext context) : IModelStore
{
    public Task WaitForTurnAsync(CancellationToken cancellationToken) =>
        context.Database.ExecuteSqlAsync(
            $"SELECT pg_advisory_xact_lock(hashtextextended({"pothole models"}, 0))", cancellationToken);

    public async Task<int> FindLastNumberAsync(CancellationToken cancellationToken) =>
        await context.PotholeModels.MaxAsync(model => (int?)model.Number, cancellationToken) ?? 0;

    public Task<int?> FindSameAsync(string fingerprint, CancellationToken cancellationToken) =>
        context.PotholeModels
            .Where(model => model.Fingerprint == fingerprint)
            .Select(model => (int?)model.Number)
            .FirstOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyList<PotholeModel>> ListAsync(int? before, int size, CancellationToken cancellationToken) =>
        await context.PotholeModels.AsNoTracking()
            .Where(model => before == null || model.Number < before)
            .OrderByDescending(model => model.Number)
            .Take(size)
            .ToListAsync(cancellationToken);

    public Task<PotholeModel?> FindAsync(int number, CancellationToken cancellationToken) =>
        context.PotholeModels.AsNoTracking().FirstOrDefaultAsync(model => model.Number == number, cancellationToken);

    public async Task<IReadOnlyList<LiveChange>> ListChangesAsync(CancellationToken cancellationToken) =>
        await context.LiveChanges.AsNoTracking().OrderBy(change => change.Order).ToListAsync(cancellationToken);

    public void Add(PotholeModel model) => context.PotholeModels.Add(model);

    public void Add(LiveChange change) => context.LiveChanges.Add(change);
}

internal sealed class LiveChangeMapping : IEntityTypeConfiguration<LiveChange>
{
    public void Configure(EntityTypeBuilder<LiveChange> builder)
    {
        builder.Property(change => change.Id).ValueGeneratedNever();
        builder.Property(change => change.Step).HasConversion<string>();
        builder.HasIndex(change => change.Order).IsUnique();
    }
}

internal sealed class PotholeModelMapping : IEntityTypeConfiguration<PotholeModel>
{
    public void Configure(EntityTypeBuilder<PotholeModel> builder)
    {
        builder.Property(model => model.Facts).HasJson();
        builder.Ignore(model => model.FileKey);
        builder.HasIndex(model => model.Number).IsUnique();
        builder.HasIndex(model => model.Fingerprint).IsUnique();
    }
}
