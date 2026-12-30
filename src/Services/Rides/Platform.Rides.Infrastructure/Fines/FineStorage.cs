using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Platform.Application;
using Platform.Payments.Contracts.Events;
using Platform.Persistence;
using Platform.Rides.Application.Fines;
using Platform.Rides.Domain.Fines;
using Platform.Rides.Infrastructure.Persistence;

namespace Platform.Rides.Infrastructure.Fines;

public sealed class FineTakenConsumer(FineNews news) : IEventConsumer<EarnerFineTaken>
{
    public Task HandleAsync(EarnerFineTaken integrationEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        return news.LearnTakenAsync(integrationEvent.FineId, integrationEvent.TakenAt, cancellationToken);
    }
}

public sealed class FineStore(RidesContext context) : IFineStore
{
    public Task LockAsync(Guid id, CancellationToken cancellationToken) => context.LockAsync(id, cancellationToken);

    public Task<Fine?> FindAsync(Guid id, CancellationToken cancellationToken)
    {
        var known = new FineId(id);
        return context.Fines.SingleOrDefaultAsync(fine => fine.Id == known, cancellationToken);
    }

    public async Task<IReadOnlyList<Fine>> ListAsync(Guid accountId, CancellationToken cancellationToken) =>
        await context.Fines.Where(fine => fine.AccountId == accountId).OrderBy(fine => fine.GivenAt).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Fine>> ListCarriedAsync(Guid tripId, CancellationToken cancellationToken) =>
        await context.Fines.Where(fine => fine.CarriedBy == tripId && fine.State == FineState.OnTrip).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Fine>> ListQuestionedAsync(CancellationToken cancellationToken) =>
        [.. (await context.Fines.AsNoTracking().Where(fine => fine.Question != null).ToListAsync(cancellationToken))
            .Where(fine => fine.IsQuestioned())
            .OrderBy(fine => fine.Question!.AnswerBy)];

    public async Task<IReadOnlyList<FineCredit>> ListCreditsAsync(Guid accountId, CancellationToken cancellationToken) =>
        await context.FineCredits.Where(credit => credit.AccountId == accountId).OrderBy(credit => credit.GivenAt).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<FineCredit>> ListCarriedCreditsAsync(Guid tripId, CancellationToken cancellationToken) =>
        await context.FineCredits.Where(credit => credit.CarriedBy == tripId && credit.State == CreditState.OnTrip).ToListAsync(cancellationToken);

    public Task<FineCredit?> FindWaitingAsync(Guid fineId, CancellationToken cancellationToken) =>
        context.FineCredits.SingleOrDefaultAsync(credit => credit.FineId == fineId && credit.State == CreditState.Waiting, cancellationToken);

    public Task<CancelRecord?> FindRecordAsync(Guid id, CancellationToken cancellationToken)
    {
        var known = new CancelRecordId(id);
        return context.CancelRecords.SingleOrDefaultAsync(record => record.Id == known, cancellationToken);
    }

    public async Task<IReadOnlyList<CancelRecord>> ListRecordsToLookAtAsync(CancellationToken cancellationToken) =>
        await context.CancelRecords.AsNoTracking().Where(record => record.NeedsLook).OrderBy(record => record.At).ToListAsync(cancellationToken);

    public Task<int> CountCancelsAsync(Guid accountId, DateTimeOffset since, CancellationToken cancellationToken) =>
        context.CancelRecords.CountAsync(record => record.CountsFor == accountId && record.At > since, cancellationToken);

    public Task<bool> HasPairAsync(Guid customerId, Guid riderId, DateTimeOffset since, CancellationToken cancellationToken) =>
        context.CancelRecords.AnyAsync(
            record => record.CustomerId == customerId && record.RiderId == riderId && record.At > since && record.CountsFor != null, cancellationToken);

    public Task<Pause?> FindPauseAsync(Guid accountId, CancellationToken cancellationToken)
    {
        var id = new PauseId(accountId);
        return context.Pauses.SingleOrDefaultAsync(pause => pause.Id == id, cancellationToken);
    }

    public async Task<IReadOnlyList<Pause>> ListPausesAsync(DateTimeOffset now, CancellationToken cancellationToken) =>
        await context.Pauses.AsNoTracking().Where(pause => pause.Until > now).OrderBy(pause => pause.Until).ToListAsync(cancellationToken);

    public void Add(Fine fine) => context.Fines.Add(fine);

    public void Add(FineCredit credit) => context.FineCredits.Add(credit);

    public void Add(CancelRecord record) => context.CancelRecords.Add(record);

    public void Add(Pause pause) => context.Pauses.Add(pause);

    public async Task ForgetAccountAsync(Guid accountId, CancellationToken cancellationToken)
    {
        await context.Fines.Where(fine => fine.AccountId == accountId).ExecuteDeleteAsync(cancellationToken);
        await context.FineCredits.Where(credit => credit.AccountId == accountId).ExecuteDeleteAsync(cancellationToken);
        await context.CancelRecords.Where(record => record.CustomerId == accountId || record.RiderId == accountId).ExecuteDeleteAsync(cancellationToken);
        var pause = new PauseId(accountId);
        await context.Pauses.Where(one => one.Id == pause).ExecuteDeleteAsync(cancellationToken);

        foreach (var fine in (await context.Fines.Where(fine => fine.Gift != null && fine.EndedAt == null).ToListAsync(cancellationToken))
            .Where(fine => fine.Gift!.AccountId == accountId))
        {
            fine.ForgetGift();
        }
    }
}

internal sealed class FineMapping : IEntityTypeConfiguration<Fine>
{
    public void Configure(EntityTypeBuilder<Fine> builder)
    {
        builder.Property(fine => fine.Person).HasConversion<string>();
        builder.Property(fine => fine.State).HasConversion<string>();
        builder.Property(fine => fine.Gift!).HasJson().IsRequired(false);
        builder.Property(fine => fine.Question!).HasJson().IsRequired(false);
        builder.HasIndex(fine => fine.AccountId);
        builder.HasIndex(fine => fine.CarriedBy);
        builder.Property(fine => fine.Version).IsConcurrencyToken();
    }
}

internal sealed class FineCreditMapping : IEntityTypeConfiguration<FineCredit>
{
    public void Configure(EntityTypeBuilder<FineCredit> builder)
    {
        builder.Property(credit => credit.Reason).HasConversion<string>();
        builder.Property(credit => credit.State).HasConversion<string>();
        builder.HasIndex(credit => credit.AccountId);
        builder.HasIndex(credit => credit.CarriedBy);
        builder.HasIndex(credit => new { credit.FineId, credit.Reason }).IsUnique();
        builder.Property(credit => credit.Version).IsConcurrencyToken();
    }
}

internal sealed class CancelRecordMapping : IEntityTypeConfiguration<CancelRecord>
{
    public void Configure(EntityTypeBuilder<CancelRecord> builder)
    {
        builder.Property(record => record.By).HasConversion<string>();
        builder.Property(record => record.Reason).HasConversion<string>();
        builder.Property(record => record.Cause).HasConversion<string>();
        builder.Property(record => record.Decision!).HasJson().IsRequired(false);
        builder.HasIndex(record => new { record.CountsFor, record.At });
        builder.HasIndex(record => new { record.CustomerId, record.RiderId });
        builder.HasIndex(record => record.At, "to_look_at").HasFilter("needs_look");
        builder.Property(record => record.Version).IsConcurrencyToken();
    }
}

internal sealed class PauseMapping : IEntityTypeConfiguration<Pause>
{
    public void Configure(EntityTypeBuilder<Pause> builder)
    {
        builder.HasIndex(pause => pause.Until);
        builder.Property(pause => pause.Version).IsConcurrencyToken();
    }
}
