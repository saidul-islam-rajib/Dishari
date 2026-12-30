using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Platform.Accounts.Application;
using Platform.Accounts.Application.PersonalParts;
using Platform.Accounts.Application.RideNumbers;
using Platform.Accounts.Domain.Accounts;
using Platform.Accounts.Domain.RideNumbers;
using Platform.Accounts.Infrastructure.Persistence;
using Platform.Application;
using Platform.Persistence;
using Platform.Rides.Contracts.Events;

namespace Platform.Accounts.Infrastructure.RideNumbers;

public sealed class TripAcceptedConsumer(RideMeetingNews news) : IEventConsumer<TripAccepted>
{
    public Task HandleAsync(TripAccepted integrationEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        return news.BeginAsync(
            new MetOnRide(integrationEvent.TripId, integrationEvent.CustomerId, integrationEvent.RiderId), integrationEvent.At, cancellationToken);
    }
}

public sealed class TripRiderLeftConsumer(RideMeetingNews news) : IEventConsumer<TripRiderLeft>
{
    public Task HandleAsync(TripRiderLeft integrationEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        return news.EndAsync(
            new MetOnRide(integrationEvent.TripId, integrationEvent.CustomerId, integrationEvent.RiderId), integrationEvent.At, cancellationToken);
    }
}

public sealed class TripFinishedConsumer(RideMeetingNews news) : IEventConsumer<TripFinished>
{
    public Task HandleAsync(TripFinished integrationEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        return news.EndAsync(
            new MetOnRide(integrationEvent.TripId, integrationEvent.CustomerId, integrationEvent.RiderId), integrationEvent.At, cancellationToken);
    }
}

public sealed class TripCancelledConsumer(RideMeetingNews news) : IEventConsumer<TripCancelled>
{
    public Task HandleAsync(TripCancelled integrationEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        return news.EndAsync(
            new MetOnRide(integrationEvent.TripId, integrationEvent.CustomerId, integrationEvent.RiderId), integrationEvent.At, cancellationToken);
    }
}

public sealed class RideMeetingStore(AccountsContext context) : IRideMeetings
{
    public Task<RideMeeting?> FindAsync(Guid tripId, Guid riderId, CancellationToken cancellationToken) =>
        context.RideMeetings.SingleOrDefaultAsync(meeting => meeting.TripId == tripId && meeting.RiderId == riderId, cancellationToken);

    public void Add(RideMeeting meeting) => context.RideMeetings.Add(meeting);
}

internal sealed class RideMeetingMapping : IEntityTypeConfiguration<RideMeeting>
{
    public void Configure(EntityTypeBuilder<RideMeeting> builder)
    {
        builder.HasIndex(meeting => new { meeting.TripId, meeting.RiderId }).IsUnique();
        builder.HasIndex(meeting => meeting.ChangedAt);
    }
}

internal sealed class RideMeetingCleaner(AccountsContext context, ISettings settings, TimeProvider clock) : ICleaner
{
    public async Task CleanAsync(CancellationToken cancellationToken)
    {
        var hours = (await settings.ReadAsync(cancellationToken)).WholeNumber(AccountSettings.RideMeetingKeepHours);
        var before = clock.GetUtcNow().AddHours(-hours);
        await context.RideMeetings
            .Where(meeting => meeting.EndedAt != null && meeting.ChangedAt < before)
            .ExecuteDeleteAsync(cancellationToken);
    }
}

internal sealed class RideMeetingPart(AccountsContext context) : IPersonalPart
{
    public string Name => "ridesGoingOn";

    public Type Entity => typeof(RideMeeting);

    public async Task<object?> ReadAsync(AccountId accountId, CancellationToken cancellationToken) =>
        await Find(accountId)
            .OrderBy(meeting => meeting.ChangedAt)
            .Select(meeting => new { meeting.BeganAt, meeting.EndedAt, IsRider = meeting.RiderId == accountId.Value })
            .ToListAsync(cancellationToken);

    public Task DeleteAsync(AccountId accountId, CancellationToken cancellationToken) => Find(accountId).ExecuteDeleteAsync(cancellationToken);

    private IQueryable<RideMeeting> Find(AccountId accountId) =>
        context.RideMeetings.Where(meeting => meeting.CustomerId == accountId.Value || meeting.RiderId == accountId.Value);
}
