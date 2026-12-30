using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Platform.Application;
using Platform.Support.Contracts.Events;
using Platform.Tracking.Application.Shares;
using Platform.Tracking.Domain.Shares;
using Platform.Tracking.Infrastructure.Persistence;

namespace Platform.Tracking.Infrastructure.Shares;

public sealed class ShareOptions
{
    public const string Section = "Shares";

    [Required]
    [Url]
    public string Page { get; set; } = string.Empty;
}

public sealed class ShareStore(TrackingContext context) : IShareStore
{
    public async Task<IReadOnlyList<TripShare>> ListAsync(Guid tripId, Guid accountId, CancellationToken cancellationToken) =>
        await context.TripShares
            .Where(share => share.TripId == tripId && share.AccountId == accountId)
            .OrderBy(share => share.CreatedAt)
            .ToListAsync(cancellationToken);

    public Task<TripShare?> FindAsync(TripShareId id, CancellationToken cancellationToken) =>
        context.TripShares.SingleOrDefaultAsync(share => share.Id == id, cancellationToken);

    public Task<TripShare?> FindAsync(byte[] codeHash, CancellationToken cancellationToken) =>
        context.TripShares.SingleOrDefaultAsync(share => share.CodeHash == codeHash, cancellationToken);

    public void Add(TripShare share) => context.TripShares.Add(share);

    public void Remove(TripShare share) => context.TripShares.Remove(share);

    public Task ForgetTripAsync(Guid tripId, CancellationToken cancellationToken) =>
        context.TripShares.Where(share => share.TripId == tripId).ExecuteDeleteAsync(cancellationToken);

    public Task ForgetAccountAsync(Guid accountId, CancellationToken cancellationToken) =>
        context.TripShares.Where(share => share.AccountId == accountId).ExecuteDeleteAsync(cancellationToken);
}

public sealed class TripShareWantedConsumer(ShareNews news) : IEventConsumer<TripShareWanted>
{
    public Task HandleAsync(TripShareWanted integrationEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        return news.LearnAsync(
            new TripShareId(integrationEvent.ShareId),
            integrationEvent.TripId,
            integrationEvent.AccountId,
            Convert.FromBase64String(integrationEvent.CodeHash),
            integrationEvent.At,
            cancellationToken);
    }
}

internal sealed class TripShareMapping : IEntityTypeConfiguration<TripShare>
{
    public void Configure(EntityTypeBuilder<TripShare> builder)
    {
        builder.HasIndex(share => share.CodeHash).IsUnique();
        builder.HasIndex(share => new { share.TripId, share.AccountId });
        builder.HasIndex(share => share.AccountId);
        builder.Property(share => share.Version).IsConcurrencyToken();
    }
}
