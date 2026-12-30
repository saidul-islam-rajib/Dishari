using Microsoft.Extensions.Logging;
using StackExchange.Redis;

namespace Platform.Tracking.Infrastructure.Places;

internal sealed partial class PlaceDatabase(IConnectionMultiplexer redis, ILogger<PlaceDatabase> logger)
{
    public async Task<T?> TryAsync<T>(Func<IDatabase, Task<T>> work)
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
