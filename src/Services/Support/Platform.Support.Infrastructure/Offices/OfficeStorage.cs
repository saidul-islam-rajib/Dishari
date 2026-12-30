using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Platform.Application;
using Platform.Persistence;
using Platform.Support.Application;
using Platform.Support.Application.Offices;
using Platform.Support.Domain.Offices;
using Platform.Support.Infrastructure.Persistence;

namespace Platform.Support.Infrastructure.Offices;

public sealed class OfficeStore(SupportContext context) : IOfficeStore
{
    public Task LockAsync(Guid id, CancellationToken cancellationToken) => context.LockAsync(id, cancellationToken);

    public async Task<long> NextNumberAsync(CancellationToken cancellationToken) =>
        (await context.Database.SqlQuery<long>($"""select nextval('visit_numbers') as "Value" """)
            .ToListAsync(cancellationToken))[0];

    public async Task<IReadOnlyList<SupportOffice>> ListAsync(CancellationToken cancellationToken) =>
        await context.SupportOffices.AsNoTracking()
            .OrderBy(office => office.Name).ThenBy(office => office.Id)
            .ToListAsync(cancellationToken);

    public Task<SupportOffice?> FindAsync(SupportOfficeId id, CancellationToken cancellationToken) =>
        context.SupportOffices.SingleOrDefaultAsync(office => office.Id == id, cancellationToken);

    public Task<OfficeVisit?> FindVisitAsync(OfficeVisitId id, CancellationToken cancellationToken) =>
        context.OfficeVisits.SingleOrDefaultAsync(visit => visit.Id == id, cancellationToken);

    public async Task<IReadOnlyList<OfficeVisit>> ListBookedAsync(
        SupportOfficeId id, DateTimeOffset after, CancellationToken cancellationToken) =>
        await context.OfficeVisits.AsNoTracking()
            .Where(visit => visit.OfficeId == id && visit.State == VisitState.Booked && visit.StartsAt > after)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<OfficeVisit>> ListOfDayAsync(
        DateTimeOffset from, DateTimeOffset to, CancellationToken cancellationToken) =>
        await context.OfficeVisits.AsNoTracking()
            .Where(visit => visit.StartsAt >= from && visit.StartsAt < to)
            .OrderBy(visit => visit.StartsAt).ThenBy(visit => visit.Number)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<OfficeVisit>> ListOwnAsync(Guid accountId, int most, CancellationToken cancellationToken) =>
        await context.OfficeVisits.AsNoTracking()
            .Where(visit => visit.AccountId == accountId)
            .OrderByDescending(visit => visit.StartsAt)
            .Take(most)
            .ToListAsync(cancellationToken);

    public Task<int> CountAheadAsync(Guid accountId, DateTimeOffset now, CancellationToken cancellationToken) =>
        context.OfficeVisits.CountAsync(
            visit => visit.AccountId == accountId && visit.State == VisitState.Booked && visit.StartsAt > now, cancellationToken);

    public Task ForgetAccountAsync(Guid accountId, CancellationToken cancellationToken) =>
        context.OfficeVisits.Where(visit => visit.AccountId == accountId).ExecuteDeleteAsync(cancellationToken);

    public void Add(SupportOffice office) => context.SupportOffices.Add(office);

    public void Add(OfficeVisit visit) => context.OfficeVisits.Add(visit);
}

internal sealed class VisitCleaner(SupportContext context, ISettings settings, TimeProvider clock) : ICleaner
{
    public async Task CleanAsync(CancellationToken cancellationToken)
    {
        var days = (await settings.ReadAsync(cancellationToken)).WholeNumber(SupportSettings.VisitDays);
        var old = clock.GetUtcNow().AddDays(-days);
        await context.OfficeVisits.Where(visit => visit.StartsAt < old).ExecuteDeleteAsync(cancellationToken);
    }
}

internal sealed class SupportOfficeMapping : IEntityTypeConfiguration<SupportOffice>
{
    public void Configure(EntityTypeBuilder<SupportOffice> builder)
    {
        builder.Property(office => office.Hours).HasJson();
        builder.Property(office => office.Version).IsConcurrencyToken();
    }
}

internal sealed class OfficeVisitMapping : IEntityTypeConfiguration<OfficeVisit>
{
    public void Configure(EntityTypeBuilder<OfficeVisit> builder)
    {
        builder.Property(visit => visit.State).HasConversion<string>();
        builder.HasOne<SupportOffice>().WithMany().HasForeignKey(visit => visit.OfficeId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(visit => visit.Number).IsUnique();
        builder.HasIndex(visit => new { visit.OfficeId, visit.StartsAt });
        builder.HasIndex(visit => new { visit.AccountId, visit.StartsAt });
    }
}
