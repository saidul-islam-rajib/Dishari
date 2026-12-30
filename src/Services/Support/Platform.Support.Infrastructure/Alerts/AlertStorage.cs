using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Platform.Application;
using Platform.Persistence;
using Platform.Support.Application.Alerts;
using Platform.Support.Contracts.Events;
using Platform.Support.Domain.Alerts;
using Platform.Support.Infrastructure.Persistence;

namespace Platform.Support.Infrastructure.Alerts;

public sealed class AlertStore(SupportContext context) : IAlertStore
{
    public async Task<EmergencyAlert?> FindAsync(EmergencyAlertId id, CancellationToken cancellationToken) =>
        await context.EmergencyAlerts.FindAsync([id], cancellationToken);

    public async Task<AlertMessage?> FindMessageAsync(AlertMessageId id, CancellationToken cancellationToken) =>
        await context.AlertMessages.FindAsync([id], cancellationToken);

    public async Task<IReadOnlyList<AlertMessage>> ListMessagesAsync(EmergencyAlertId id, CancellationToken cancellationToken) =>
        await context.AlertMessages.Where(message => message.AlertId == id).ToListAsync(cancellationToken);

    public Task<int> CountAsync(Guid accountId, DateTimeOffset since, CancellationToken cancellationToken) =>
        context.EmergencyAlerts.CountAsync(alert => alert.AccountId == accountId && alert.ReceivedAt > since, cancellationToken);

    public async Task ForgetAccountAsync(Guid accountId, CancellationToken cancellationToken)
    {
        await context.EmergencyAlerts
            .Where(alert => alert.AccountId == accountId && alert.State == AlertState.Closed)
            .ExecuteDeleteAsync(cancellationToken);

        foreach (var alert in await context.EmergencyAlerts
            .Where(alert => alert.AccountId == accountId).ToListAsync(cancellationToken))
        {
            alert.Leave();
        }
    }

    public void Add(EmergencyAlert alert) => context.EmergencyAlerts.Add(alert);

    public void Add(AlertMessage message) => context.AlertMessages.Add(message);
}

public sealed class AlertMessageConsumer(AlertMessages messages) : IEventConsumer<AlertMessageAsked>
{
    public Task HandleAsync(AlertMessageAsked integrationEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        return messages.SendAsync(integrationEvent.MessageId, cancellationToken);
    }
}

internal sealed class EmergencyAlertMapping : IEntityTypeConfiguration<EmergencyAlert>
{
    public void Configure(EntityTypeBuilder<EmergencyAlert> builder)
    {
        builder.Property(alert => alert.Source).HasConversion<string>();
        builder.Property(alert => alert.State).HasConversion<string>();
        builder.Property(alert => alert.Place!).HasJson().IsRequired(false);
        builder.HasIndex(alert => new { alert.AccountId, alert.ReceivedAt });
    }
}

internal sealed class AlertMessageMapping : IEntityTypeConfiguration<AlertMessage>
{
    public void Configure(EntityTypeBuilder<AlertMessage> builder)
    {
        builder.Property(message => message.State).HasConversion<string>();
        builder.HasOne<EmergencyAlert>().WithMany().HasForeignKey(message => message.AlertId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(message => new { message.AlertId, message.ContactId }).IsUnique();
    }
}
