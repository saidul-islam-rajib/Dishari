using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Platform.Accounts.Contracts.Events;
using Platform.Application;
using Platform.Evidence.Application.Misuse;
using Platform.Evidence.Application.Moves;
using Platform.Evidence.Application.Reports;
using Platform.Evidence.Application.Rides;
using Platform.Evidence.Application.Senders;
using Platform.Evidence.Application.Training;
using Platform.Evidence.Application.Uploads;
using Platform.Evidence.Application.Visits;
using Platform.Evidence.Application.Warnings;
using Platform.Evidence.Domain.Senders;
using Platform.Evidence.Infrastructure.Persistence;

namespace Platform.Evidence.Infrastructure.Senders;

public sealed class SenderStore(EvidenceContext context) : ISenderStore
{
    public Task<Sender?> FindAsync(Guid accountId, CancellationToken cancellationToken) =>
        context.Senders.AsNoTracking().SingleOrDefaultAsync(sender => sender.AccountId == accountId, cancellationToken);

    public async Task ChangeAsync(Guid accountId, Action<Sender> change, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(change);
        change(await OpenAsync(accountId, cancellationToken));
        await context.SaveChangesAsync(cancellationToken);
    }

    public Task<bool> TrustsAnyAsync(IReadOnlyCollection<Guid> accountIds, CancellationToken cancellationToken) =>
        context.Senders.AnyAsync(sender => sender.Trusted && accountIds.Contains(sender.AccountId), cancellationToken);

    public async Task<Sender> OpenAsync(Guid accountId, CancellationToken cancellationToken)
    {
        if (await context.Senders.FindAsync([accountId], cancellationToken) is not { } sender)
        {
            sender = new Sender(accountId);
            context.Senders.Add(sender);
        }

        return sender;
    }
}

public sealed class AgeConsumer(ISenderStore senders) : IEventConsumer<AgeChanged>
{
    public Task HandleAsync(AgeChanged integrationEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        return senders.ChangeAsync(
            integrationEvent.AccountId,
            sender => sender.Learn(
                integrationEvent.AdultAt, integrationEvent.HasGuardian, integrationEvent.HasNumber, integrationEvent.Version),
            cancellationToken);
    }
}

public sealed class LeavingConsumer(
    ISenderStore senders, IUploadStore uploads, IReportStore reports, IMisuseStore steps, IWarningStore warnings, IRideStore rides,
    IVisitStore visits, ITrainingStore training, IMoveStore moves)
    : IEventConsumer<AccountDeleted>
{
    public async Task HandleAsync(AccountDeleted integrationEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        await senders.ChangeAsync(
            integrationEvent.AccountId, sender => sender.Leave(integrationEvent.DeletedAt), cancellationToken);
        await uploads.ForgetOwnerAsync(integrationEvent.AccountId, cancellationToken);
        await reports.ForgetReporterAsync(integrationEvent.AccountId, cancellationToken);
        await steps.ForgetAsync(integrationEvent.AccountId, cancellationToken);
        await warnings.ForgetAsync(integrationEvent.AccountId, cancellationToken);
        await rides.ForgetAsync(integrationEvent.AccountId, cancellationToken);
        await visits.ForgetAsync(integrationEvent.AccountId, cancellationToken);
        await training.ForgetAsync(integrationEvent.AccountId, cancellationToken);
        await moves.ForgetAsync(integrationEvent.AccountId, cancellationToken);
    }
}

internal sealed class SenderMapping : IEntityTypeConfiguration<Sender>
{
    public void Configure(EntityTypeBuilder<Sender> builder)
    {
        builder.HasKey(sender => sender.AccountId);
        builder.Property(sender => sender.AccountId).ValueGeneratedNever();
        builder.Property(sender => sender.Version).IsConcurrencyToken();
    }
}
