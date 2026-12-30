using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.Extensions.DependencyInjection;
using Platform.Application;
using Platform.Domain;
using Platform.Persistence;
using Platform.Rides.Contracts.Events;
using Platform.Support.Application;
using Platform.Support.Application.Sharing;
using Platform.Support.Contracts.Events;
using Platform.Support.Domain.Sharing;
using Platform.Support.Infrastructure.Persistence;

namespace Platform.Support.Infrastructure.Sharing;

public sealed class ShareChoiceStore(SupportContext context) : IShareChoiceStore
{
    public Task<ShareChoice?> FindAsync(Guid accountId, CancellationToken cancellationToken)
    {
        var id = new ShareChoiceId(accountId);
        return context.ShareChoices.SingleOrDefaultAsync(choice => choice.Id == id, cancellationToken);
    }

    public Task<ShareMessage?> FindMessageAsync(ShareMessageId id, CancellationToken cancellationToken) =>
        context.ShareMessages.SingleOrDefaultAsync(message => message.Id == id, cancellationToken);

    public Task<bool> HasMessagesAsync(Guid tripId, CancellationToken cancellationToken) =>
        context.ShareMessages.AnyAsync(message => message.TripId == tripId, cancellationToken);

    public void Add(ShareChoice choice) => context.ShareChoices.Add(choice);

    public void Add(ShareMessage message) => context.ShareMessages.Add(message);

    public async Task ForgetAccountAsync(Guid accountId, CancellationToken cancellationToken)
    {
        var id = new ShareChoiceId(accountId);
        await context.ShareChoices.Where(choice => choice.Id == id).ExecuteDeleteAsync(cancellationToken);
        await context.ShareMessages.Where(message => message.AccountId == accountId).ExecuteDeleteAsync(cancellationToken);
    }
}

public sealed class RideStartedConsumer(IServiceScopeFactory scopes) : IEventConsumer<TripStarted>
{
    public async Task HandleAsync(TripStarted integrationEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        await using var scope = scopes.CreateAsyncScope();
        var messages = scope.ServiceProvider.GetRequiredService<ShareMessages>();
        var kept = await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().ExecuteAsync(
            async token =>
            {
                await messages.ShareAsync(integrationEvent.TripId, integrationEvent.CustomerId, integrationEvent.At, token);
                return Result.Success(Unit.Value);
            },
            keepChangesOnFailure: false,
            cancellationToken);

        if (!kept.Succeeded)
        {
            throw new InvalidOperationException($"Ride {integrationEvent.TripId} was not shared.");
        }
    }
}

public sealed class ShareMessageConsumer(ShareSender messages) : IEventConsumer<ShareMessageAsked>
{
    public Task HandleAsync(ShareMessageAsked integrationEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        return messages.SendAsync(integrationEvent.MessageId, cancellationToken);
    }
}

internal sealed class ShareCleaner(SupportContext context, ISettings settings, TimeProvider clock) : ICleaner
{
    public async Task CleanAsync(CancellationToken cancellationToken)
    {
        var old = clock.GetUtcNow().AddDays(-(await settings.ReadAsync(cancellationToken)).WholeNumber(SupportSettings.ShareMessageDays));
        await context.ShareMessages.Where(message => message.At < old).ExecuteDeleteAsync(cancellationToken);
    }
}

internal sealed class ShareChoiceMapping : IEntityTypeConfiguration<ShareChoice>
{
    public void Configure(EntityTypeBuilder<ShareChoice> builder)
    {
        builder.Property(choice => choice.Wish).HasJson();
        builder.Property(choice => choice.Version).IsConcurrencyToken();
    }
}

internal sealed class ShareMessageMapping : IEntityTypeConfiguration<ShareMessage>
{
    public void Configure(EntityTypeBuilder<ShareMessage> builder)
    {
        builder.HasIndex(message => new { message.TripId, message.ContactId }).IsUnique();
        builder.HasIndex(message => message.AccountId);
        builder.HasIndex(message => message.At);
    }
}
