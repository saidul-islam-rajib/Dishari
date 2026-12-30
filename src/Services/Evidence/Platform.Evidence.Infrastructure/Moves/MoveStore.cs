using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Platform.Evidence.Application.Moves;
using Platform.Evidence.Application.Reports;
using Platform.Evidence.Domain.Moves;
using Platform.Evidence.Infrastructure.Persistence;

namespace Platform.Evidence.Infrastructure.Moves;

public sealed class MoveStore(EvidenceContext context) : IMoveStore
{
    private const string Waiting =
        "SELECT id AS \"Value\" FROM sudden_places WHERE state = 'Waiting' AND id > {0} ORDER BY id LIMIT {1}";

    public Task<bool> IsKnownAsync(SuddenMoveId id, CancellationToken cancellationToken) =>
        context.SuddenMoves.AnyAsync(move => move.Id == id, cancellationToken);

    public Task<int> CountAsync(Guid riderId, DateTimeOffset since, CancellationToken cancellationToken) =>
        context.SuddenMoves.CountAsync(move => move.RiderId == riderId && move.SentAt > since, cancellationToken);

    public async Task<IReadOnlyList<Guid>> ListRidersAsync(SuddenPlaceId id, CancellationToken cancellationToken) =>
        await context.SuddenMoves
            .Where(move => move.PlaceId == id)
            .Select(move => move.RiderId)
            .Distinct()
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<SuddenPlace>> ListPlacesAsync(
        PlaceBox box, DateTimeOffset closedAfter, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(box);
        return await context.SuddenPlaces
            .Where(place => place.Latitude >= box.South && place.Latitude <= box.North)
            .Where(place => place.Longitude >= box.West && place.Longitude <= box.East)
            .Where(place => place.ClosedAt == null || place.ClosedAt > closedAfter)
            .ToListAsync(cancellationToken);
    }

    public Task<SuddenPlace?> FindPlaceAsync(SuddenPlaceId id, CancellationToken cancellationToken) =>
        context.SuddenPlaces.SingleOrDefaultAsync(place => place.Id == id, cancellationToken);

    public async Task<IReadOnlyList<SuddenPlace>> ListWaitingAsync(Guid? after, int size, CancellationToken cancellationToken)
    {
        var found = await context.Database.SqlQueryRaw<Guid>(Waiting, after ?? Guid.Empty, size).ToListAsync(cancellationToken);
        SuddenPlaceId[] ids = [.. found.Select(SuddenPlaceId.From)];
        return await context.SuddenPlaces.AsNoTracking()
            .Where(place => ids.Contains(place.Id))
            .OrderBy(place => place.Id)
            .ToListAsync(cancellationToken);
    }

    public Task ForgetAsync(Guid riderId, CancellationToken cancellationToken) =>
        context.SuddenMoves.Where(move => move.RiderId == riderId).ExecuteDeleteAsync(cancellationToken);

    public async Task ForgetBeforeAsync(DateTimeOffset sentAt, CancellationToken cancellationToken)
    {
        await context.SuddenMoves.Where(move => move.SentAt <= sentAt).ExecuteDeleteAsync(cancellationToken);
        await context.SuddenPlaces.Where(place => place.LastSentAt <= sentAt).ExecuteDeleteAsync(cancellationToken);
    }

    public void Add(SuddenMove move) => context.SuddenMoves.Add(move);

    public void Add(SuddenPlace place) => context.SuddenPlaces.Add(place);
}

internal sealed class SuddenMoveMapping : IEntityTypeConfiguration<SuddenMove>
{
    public void Configure(EntityTypeBuilder<SuddenMove> builder)
    {
        builder.Property(move => move.Kind).HasConversion<string>();
        builder.HasIndex(move => new { move.RiderId, move.SentAt });
        builder.HasIndex(move => move.PlaceId);
        builder.HasIndex(move => move.SentAt);
    }
}

internal sealed class SuddenPlaceMapping : IEntityTypeConfiguration<SuddenPlace>
{
    public void Configure(EntityTypeBuilder<SuddenPlace> builder)
    {
        builder.Property(place => place.State).HasConversion<string>();
        builder.Ignore(place => place.Spot);
        builder.HasIndex(place => new { place.Latitude, place.Longitude });
        builder.HasIndex(place => new { place.State, place.Id });
    }
}
