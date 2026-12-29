using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Platform.Application;
using Platform.Live.Application.Dangers;
using Platform.Live.Domain.Dangers;
using Platform.Live.Infrastructure.Persistence;
using Platform.Persistence;

namespace Platform.Live.Infrastructure.Dangers;

internal sealed class DangerStore(LiveContext context) : IDangerStore
{
    public Task<Danger?> FindAsync(DangerId id, CancellationToken cancellationToken) =>
        context.Dangers.SingleOrDefaultAsync(danger => danger.Id == id, cancellationToken);

    public async Task<IReadOnlyList<Danger>> ListAsync(
        DangerFilter filter,
        Guid? after,
        int size,
        CancellationToken cancellationToken)
    {
        var found = context.Dangers.AsNoTracking().Where(danger => danger.State == filter.State);

        if (filter.State == DangerState.Active)
        {
            found = filter.Ended
                ? found.Where(danger => danger.EndsAt <= filter.Now)
                : found.Where(danger => danger.EndsAt == null || danger.EndsAt > filter.Now);
        }

        if (filter.Type is { } type)
        {
            found = found.Where(danger => danger.Type == type);
        }

        if (filter.Box is { } box)
        {
            found = found.Where(danger => danger.Latitude >= box.South && danger.Latitude <= box.North
                && danger.Longitude >= box.West && danger.Longitude <= box.East);
        }

        if (after is not null
            && await context.Dangers.AsNoTracking()
                .SingleOrDefaultAsync(danger => danger.Id == new DangerId(after.Value), cancellationToken) is { } last)
        {
            found = found.Where(danger => danger.Order < last.Order);
        }

        return await found.OrderByDescending(danger => danger.Order).Take(size).ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Danger>> ListActiveAsync(DateTimeOffset now, CancellationToken cancellationToken) =>
        await context.Dangers.AsNoTracking()
            .Where(danger => danger.State == DangerState.Active && (danger.EndsAt == null || danger.EndsAt > now))
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Danger>> ListUnconfirmedAsync(
        UnconfirmedFilter filter,
        int size,
        CancellationToken cancellationToken) =>
        await context.Dangers.AsNoTracking()
            .Where(danger => danger.State == DangerState.Active
                && (danger.EndsAt == null || danger.EndsAt > filter.Now)
                && danger.ConfirmedAt <= filter.Until
                && (filter.Type == null ? danger.Filled : danger.Type == filter.Type))
            .OrderBy(danger => danger.ConfirmedAt)
            .Take(size)
            .ToListAsync(cancellationToken);

    public Task<DangerChange?> FindChangeAsync(DangerId id, int version, CancellationToken cancellationToken) =>
        context.DangerChanges.AsNoTracking()
            .SingleOrDefaultAsync(change => change.DangerId == id && change.Version == version, cancellationToken);

    public async Task<IReadOnlyList<DangerChange>> ListChangesAsync(
        DangerId id,
        int before,
        int size,
        CancellationToken cancellationToken) =>
        await context.DangerChanges.AsNoTracking()
            .Where(change => change.DangerId == id && change.Version < before)
            .OrderByDescending(change => change.Version)
            .Take(size)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<DangerChange>> ListOperationAsync(Guid operation, CancellationToken cancellationToken) =>
        await context.DangerChanges.AsNoTracking()
            .Where(change => change.Operation == operation)
            .ToListAsync(cancellationToken);

    public void Add(Danger danger) => context.Dangers.Add(danger);

    public void Add(DangerChange change) => context.DangerChanges.Add(change);
}

internal sealed class DangerMapping : IEntityTypeConfiguration<Danger>
{
    public void Configure(EntityTypeBuilder<Danger> builder)
    {
        builder.Property(danger => danger.Facts).HasJson();
        builder.Property(danger => danger.State).HasConversion<string>();
        builder.Property(danger => danger.Order).UseIdentityAlwaysColumn();
        builder.HasIndex(danger => new { danger.State, danger.Order });
        builder.HasIndex(danger => new { danger.Type, danger.ConfirmedAt });
        builder.HasIndex(danger => new { danger.Latitude, danger.Longitude });
    }
}

internal sealed class DangerChangeMapping : IEntityTypeConfiguration<DangerChange>
{
    public void Configure(EntityTypeBuilder<DangerChange> builder)
    {
        builder.HasKey(change => new { change.DangerId, change.Version });
        builder.HasIndex(change => change.Operation);
        builder.HasOne<Danger>().WithMany().HasForeignKey(change => change.DangerId);
        builder.Property(change => change.Kind).HasConversion<string>();
        builder.Property(change => change.Facts).HasJson();
        builder.Property(change => change.Reason).HasMaxLength(AuditSubject.MaximumReasonLength);
    }
}
