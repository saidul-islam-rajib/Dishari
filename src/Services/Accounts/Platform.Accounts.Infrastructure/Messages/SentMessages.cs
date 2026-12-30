using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Platform.Accounts.Application;
using Platform.Accounts.Application.Messages;
using Platform.Accounts.Application.PersonalParts;
using Platform.Accounts.Domain.Accounts;
using Platform.Accounts.Domain.Messages;
using Platform.Accounts.Infrastructure.Persistence;
using Platform.Application;
using Platform.Persistence;

namespace Platform.Accounts.Infrastructure.Messages;

public sealed class SentMessages(AccountsContext context) : ISentMessages
{
    public void Add(SentMessage message) => context.SentMessages.Add(message);

    public async Task<IReadOnlyList<SentMessage>> ListLatestAsync(
        IReadOnlyCollection<byte[]> contactIndexes, int count, CancellationToken cancellationToken) =>
        await context.SentMessages.AsNoTracking()
            .Where(message => contactIndexes.Contains(message.ContactIndex))
            .OrderByDescending(message => message.SentAt)
            .Take(count)
            .ToListAsync(cancellationToken);
}

internal sealed class SentMessageMapping : IEntityTypeConfiguration<SentMessage>
{
    public void Configure(EntityTypeBuilder<SentMessage> builder)
    {
        builder.Property(message => message.Kind).HasConversion<string>();
        builder.Property(message => message.Channel).HasConversion<string>();
        builder.HasIndex(message => new { message.ContactIndex, message.SentAt });
        builder.HasIndex(message => message.SentAt);
    }
}

internal sealed class SentMessagePart(AccountsContext context) : IPersonalPart
{
    public string Name => "messages";

    public Type Entity => typeof(SentMessage);

    public async Task<object?> ReadAsync(AccountId accountId, CancellationToken cancellationToken) =>
        await Find(accountId)
            .OrderBy(message => message.SentAt)
            .Select(message => new { message.Kind, message.Channel, message.SentAt })
            .ToListAsync(cancellationToken);

    public Task DeleteAsync(AccountId accountId, CancellationToken cancellationToken) =>
        Find(accountId).ExecuteDeleteAsync(cancellationToken);

    private IQueryable<SentMessage> Find(AccountId accountId) => context.SentMessages.Where(message =>
        context.Accounts.Any(account => account.Id == accountId
            && (account.NumberIndex == message.ContactIndex || account.EmailIndex == message.ContactIndex)));
}

internal sealed class SentMessageCleaner(AccountsContext context, ISettings settings, TimeProvider clock) : ICleaner
{
    public async Task CleanAsync(CancellationToken cancellationToken)
    {
        var days = (await settings.ReadAsync(cancellationToken)).WholeNumber(AccountSettings.MessageKeepDays);
        var before = clock.GetUtcNow().AddDays(-days);
        await context.SentMessages.Where(message => message.SentAt < before).ExecuteDeleteAsync(cancellationToken);
    }
}
