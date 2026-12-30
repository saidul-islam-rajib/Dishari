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
        context.EmergencyAlerts.CountAsync(alert => alert.AccountId == accountId && !alert.IsPractice && alert.ReceivedAt > since, cancellationToken);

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

    public Task LockAsync(EmergencyAlertId id, CancellationToken cancellationToken) =>
        context.LockAsync(id.Value, cancellationToken);

    public async Task<IReadOnlyList<EmergencyAlert>> ListAsync(int mostClosed, CancellationToken cancellationToken) =>
    [
        .. await context.EmergencyAlerts.AsNoTracking()
            .Where(alert => alert.State == AlertState.Open).OrderBy(alert => alert.ReceivedAt).ToListAsync(cancellationToken),
        .. await context.EmergencyAlerts.AsNoTracking()
            .Where(alert => alert.State == AlertState.Closed)
            .OrderByDescending(alert => alert.ClosedAt).Take(mostClosed).ToListAsync(cancellationToken),
    ];

    public async Task<IReadOnlyList<EmergencyAlertId>> ListUnansweredAsync(
        DateTimeOffset before, int mostWarnings, CancellationToken cancellationToken) =>
        await context.EmergencyAlerts
            .Where(alert => alert.State == AlertState.Open && alert.TakenBy == null
                && alert.Warnings < mostWarnings && (alert.WarnedAt ?? alert.ReceivedAt) <= before)
            .OrderBy(alert => alert.ReceivedAt).Select(alert => alert.Id).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<AlertStep>> ListStepsAsync(EmergencyAlertId id, CancellationToken cancellationToken) =>
        await context.AlertSteps.Where(step => step.AlertId == id).ToListAsync(cancellationToken);

    public void Add(AlertStep step) => context.AlertSteps.Add(step);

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

public sealed class DutyWarningConsumer(DutyMessages messages) : IEventConsumer<DutyWarningAsked>
{
    public Task HandleAsync(DutyWarningAsked integrationEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        return messages.SendAsync(integrationEvent.AlertId, integrationEvent.MemberId, cancellationToken);
    }
}

internal sealed class EmergencyAlertMapping : IEntityTypeConfiguration<EmergencyAlert>
{
    public void Configure(EntityTypeBuilder<EmergencyAlert> builder)
    {
        builder.Property(alert => alert.Source).HasConversion<string>();
        builder.Property(alert => alert.State).HasConversion<string>();
        builder.Property(alert => alert.Place!).HasJson().IsRequired(false);
        builder.Property(alert => alert.Result).HasConversion<string>();
        builder.HasIndex(alert => new { alert.AccountId, alert.ReceivedAt });
        builder.HasIndex(alert => new { alert.State, alert.ClosedAt });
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

internal sealed class AlertStepMapping : IEntityTypeConfiguration<AlertStep>
{
    public void Configure(EntityTypeBuilder<AlertStep> builder)
    {
        builder.Property(step => step.Kind).HasConversion<string>();
        builder.HasOne<EmergencyAlert>().WithMany().HasForeignKey(step => step.AlertId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(step => new { step.AlertId, step.At });
    }
}
