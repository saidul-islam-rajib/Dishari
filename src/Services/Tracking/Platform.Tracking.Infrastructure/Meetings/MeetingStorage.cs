using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Platform.Application;
using Platform.Persistence;
using Platform.Tracking.Application.Meetings;
using Platform.Tracking.Domain.Meetings;
using Platform.Tracking.Domain.Paths;
using Platform.Tracking.Domain.Shares;
using Platform.Tracking.Infrastructure.Persistence;

namespace Platform.Tracking.Infrastructure.Meetings;

public sealed class MeetingOptions
{
    public const string Section = "Meetings";

    [Required]
    public TimeSpan? KeptFor { get; set; }
}

public sealed class MeetingStore(TrackingContext context) : IMeetingStore
{
    public Task LockAsync(Guid tripId, CancellationToken cancellationToken) => context.LockAsync(tripId, cancellationToken);

    public Task<Meeting?> FindAsync(Guid tripId, CancellationToken cancellationToken)
    {
        var id = new MeetingId(tripId);
        return context.Meetings.SingleOrDefaultAsync(meeting => meeting.Id == id, cancellationToken);
    }

    public void Add(Meeting meeting) => context.Meetings.Add(meeting);

    public Task ForgetAccountAsync(Guid accountId, CancellationToken cancellationToken) =>
        context.Meetings.Where(meeting => meeting.CustomerId == accountId || meeting.RiderId == accountId).ExecuteDeleteAsync(cancellationToken);
}

internal sealed class MeetingCleaner(TrackingContext context, MeetingOptions options, TimeProvider clock) : ICleaner
{
    public Task CleanAsync(CancellationToken cancellationToken)
    {
        var old = clock.GetUtcNow() - options.KeptFor!.Value;
        return context.Meetings.Where(meeting => meeting.LastNewsAt < old).ExecuteDeleteAsync(cancellationToken);
    }
}

internal sealed class MeetingParts(TrackingContext context) : IOwnParts
{
    public IReadOnlyCollection<Type> Entities { get; } = [typeof(Meeting), typeof(PathPart), typeof(TripShare)];

    public async Task<IReadOnlyDictionary<string, object>> ReadAsync(Guid accountId, CancellationToken cancellationToken) =>
        new Dictionary<string, object>
        {
            ["liveRides"] = await context.Meetings.AsNoTracking()
                .Where(meeting => meeting.CustomerId == accountId || meeting.RiderId == accountId)
                .OrderBy(meeting => meeting.LastNewsAt)
                .Select(meeting => new { meeting.State, meeting.LastNewsAt })
                .ToListAsync(cancellationToken),
            ["riddenPaths"] = (await context.PathParts.AsNoTracking()
                    .Where(part => part.CustomerId == accountId || part.RiderId == accountId)
                    .OrderBy(part => part.SavedAt)
                    .ToListAsync(cancellationToken))
                .Select(part => new { part.TripId, part.Points }),
            ["sharedRides"] = await context.TripShares.AsNoTracking()
                .Where(share => share.AccountId == accountId)
                .OrderBy(share => share.CreatedAt)
                .Select(share => new { share.CreatedAt, share.SeenAt })
                .ToListAsync(cancellationToken),
        };
}

internal sealed class MeetingMapping : IEntityTypeConfiguration<Meeting>
{
    public void Configure(EntityTypeBuilder<Meeting> builder)
    {
        builder.Property(meeting => meeting.State).HasConversion<string>();
        builder.HasIndex(meeting => meeting.CustomerId);
        builder.HasIndex(meeting => meeting.RiderId);
        builder.HasIndex(meeting => meeting.LastNewsAt);
        builder.Property(meeting => meeting.Version).IsConcurrencyToken();
    }
}
