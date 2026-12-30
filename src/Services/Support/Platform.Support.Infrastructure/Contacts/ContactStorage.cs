using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Platform.Support.Application.Contacts;
using Platform.Support.Domain.Contacts;
using Platform.Support.Infrastructure.Persistence;

namespace Platform.Support.Infrastructure.Contacts;

public sealed class ContactStore(SupportContext context) : IContactStore
{
    public Task LockAsync(Guid accountId, CancellationToken cancellationToken) =>
        context.Database.ExecuteSqlAsync(
            $"select pg_advisory_xact_lock(hashtextextended({accountId.ToString()}, 0))", cancellationToken);

    public async Task<IReadOnlyList<EmergencyContact>> ListAsync(Guid accountId, CancellationToken cancellationToken) =>
        await context.EmergencyContacts
            .Where(contact => contact.AccountId == accountId)
            .OrderBy(contact => contact.Name).ThenBy(contact => contact.Id)
            .ToListAsync(cancellationToken);

    public Task<EmergencyContact?> FindAsync(EmergencyContactId id, CancellationToken cancellationToken) =>
        context.EmergencyContacts.SingleOrDefaultAsync(contact => contact.Id == id, cancellationToken);

    public Task<EmergencyContact?> FindByStopKeyAsync(byte[] index, CancellationToken cancellationToken) =>
        context.EmergencyContacts.SingleOrDefaultAsync(contact => contact.StopIndex == index, cancellationToken);

    public async Task<AskCounts> CountAsksAsync(
        Guid accountId, byte[] numberIndex, DateTimeOffset since, DateTimeOffset stoppedSince, CancellationToken cancellationToken)
    {
        var asks = context.ContactAsks.Where(ask => !ask.IsStop && ask.At > since);
        return new AskCounts(
            await asks.CountAsync(ask => ask.AccountId == accountId, cancellationToken),
            await asks.CountAsync(ask => ask.NumberIndex == numberIndex, cancellationToken),
            await context.ContactAsks.AnyAsync(
                ask => ask.IsStop && ask.AccountId == accountId && ask.NumberIndex == numberIndex && ask.At > stoppedSince,
                cancellationToken));
    }

    public Task ForgetAsksAsync(DateTimeOffset before, CancellationToken cancellationToken) =>
        context.ContactAsks.Where(ask => ask.At <= before).ExecuteDeleteAsync(cancellationToken);

    public async Task ForgetAccountAsync(Guid accountId, CancellationToken cancellationToken)
    {
        await context.EmergencyContacts.Where(contact => contact.AccountId == accountId).ExecuteDeleteAsync(cancellationToken);
        await context.ContactAsks.Where(ask => ask.AccountId == accountId).ExecuteDeleteAsync(cancellationToken);
    }

    public void Add(EmergencyContact contact) => context.EmergencyContacts.Add(contact);

    public void Add(ContactAsk ask) => context.ContactAsks.Add(ask);

    public void Remove(EmergencyContact contact) => context.EmergencyContacts.Remove(contact);
}

internal sealed class EmergencyContactMapping : IEntityTypeConfiguration<EmergencyContact>
{
    public void Configure(EntityTypeBuilder<EmergencyContact> builder)
    {
        builder.Property(contact => contact.State).HasConversion<string>();
        builder.HasIndex(contact => new { contact.AccountId, contact.NumberIndex }).IsUnique();
        builder.HasIndex(contact => contact.StopIndex).IsUnique();
    }
}

internal sealed class ContactAskMapping : IEntityTypeConfiguration<ContactAsk>
{
    public void Configure(EntityTypeBuilder<ContactAsk> builder)
    {
        builder.HasIndex(ask => new { ask.AccountId, ask.At });
        builder.HasIndex(ask => new { ask.NumberIndex, ask.At });
    }
}
