using System.ComponentModel.DataAnnotations;
using System.Globalization;
using Microsoft.Extensions.Logging;
using Platform.Dangers;
using Platform.Tracking.Application.Places;
using StackExchange.Redis;

namespace Platform.Tracking.Infrastructure.Places;

public sealed class PlaceBookOptions
{
    public const string Section = "PlaceBook";

    [Required]
    public TimeSpan? AnswerWithin { get; set; }
}

internal sealed partial class RedisPlaceBook(IConnectionMultiplexer redis, ILogger<RedisPlaceBook> logger) : IPlaceBook
{
    private const string Map = "places:map";
    private const string OnePlace = "places:one";
    private const string Standing = "standing";
    private const string Moving = "moving";
    private const char Between = '|';

    public Task<bool> KeepAsync(PhonePlace place, TimeSpan freshFor, CancellationToken cancellationToken) => TryAsync(async database =>
    {
        var (latitude, longitude) = (place.Place.Latitude, place.Place.Longitude);
        var text = string.Join(
            Between,
            latitude.ToString("R", CultureInfo.InvariantCulture),
            longitude.ToString("R", CultureInfo.InvariantCulture),
            place.IsStanding ? Standing : Moving);
        var step = database.CreateTransaction();
        _ = step.StringSetAsync(KeyOf(place.AccountId.ToString()), text, freshFor);
        _ = step.GeoAddAsync(Map, longitude, latitude, place.AccountId.ToString());
        return await step.ExecuteAsync();
    });

    public Task<bool> ForgetAsync(Guid accountId, CancellationToken cancellationToken) => TryAsync(async database =>
    {
        var step = database.CreateTransaction();
        _ = step.KeyDeleteAsync(KeyOf(accountId.ToString()));
        _ = step.SortedSetRemoveAsync(Map, accountId.ToString());
        return await step.ExecuteAsync();
    });

    public Task<IReadOnlyList<PhonePlace>?> FindAsync(Place place, int reachMetres, int most, CancellationToken cancellationToken) =>
        TryAsync<IReadOnlyList<PhonePlace>?>(async database =>
        {
            var members = (await database.GeoSearchAsync(
                    Map, place.Longitude, place.Latitude, new GeoSearchCircle(reachMetres, GeoUnit.Meters), most, true, Order.Ascending))
                .Select(one => one.Member.ToString())
                .ToList();

            if (members.Count == 0)
            {
                return [];
            }

            var texts = await database.StringGetAsync([.. members.Select(KeyOf)]);
            var old = members.Where((_, index) => texts[index].IsNull).Select(member => (RedisValue)member).ToArray();

            if (old.Length > 0)
            {
                await database.SortedSetRemoveAsync(Map, old);
            }

            return [.. members.Zip(texts).Where(pair => !pair.Second.IsNull).Select(pair => Read(pair.First, pair.Second.ToString()))];
        });

    private static RedisKey KeyOf(string account) => $"{OnePlace}:{account}";

    private static PhonePlace Read(string account, string text)
    {
        var parts = text.Split(Between);
        return new PhonePlace(
            Guid.Parse(account),
            new Place(double.Parse(parts[0], CultureInfo.InvariantCulture), double.Parse(parts[1], CultureInfo.InvariantCulture)),
            parts[2] == Standing);
    }

    private async Task<T?> TryAsync<T>(Func<IDatabase, Task<T>> work)
    {
        try
        {
            return await work(redis.GetDatabase());
        }
        catch (Exception exception) when (exception is RedisException or TimeoutException or TaskCanceledException)
        {
            LogOff(exception);
            return default;
        }
    }

    [LoggerMessage(LogLevel.Error, "The book of live places doesn't answer")]
    private partial void LogOff(Exception exception);
}
