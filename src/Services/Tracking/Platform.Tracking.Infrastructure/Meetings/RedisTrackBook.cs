using System.Text.Json;
using Platform.Tracking.Application.Meetings;
using Platform.Tracking.Domain.Meetings;
using Platform.Tracking.Infrastructure.Places;
using StackExchange.Redis;

namespace Platform.Tracking.Infrastructure.Meetings;

internal sealed class RedisTrackBook(PlaceDatabase places) : ITrackBook
{
    private const string OneTrack = "places:trip";
    private static readonly FoundTrack _silent = new(false, null);

    public Task<bool> KeepAsync(Guid tripId, Guid accountId, LiveTrack track, TimeSpan keptFor, CancellationToken cancellationToken) =>
        places.TryAsync(database => database.StringSetAsync(KeyOf(tripId, accountId), JsonSerializer.Serialize(track), keptFor));

    public async Task<FoundTrack> FindAsync(Guid tripId, Guid accountId, CancellationToken cancellationToken) =>
        await places.TryAsync(async database =>
        {
            var text = await database.StringGetAsync(KeyOf(tripId, accountId));
            return new FoundTrack(true, text.IsNull ? null : JsonSerializer.Deserialize<LiveTrack>(text.ToString()));
        }) ?? _silent;

    public Task<bool> ForgetAsync(Guid tripId, Guid accountId, CancellationToken cancellationToken) =>
        places.TryAsync(async database =>
        {
            await database.KeyDeleteAsync(KeyOf(tripId, accountId));
            return true;
        });

    private static RedisKey KeyOf(Guid tripId, Guid accountId) => $"{OneTrack}:{tripId}:{accountId}";
}
