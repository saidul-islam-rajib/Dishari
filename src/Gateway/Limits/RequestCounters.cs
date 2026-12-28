using System.Collections.Concurrent;
using StackExchange.Redis;

namespace Platform.Gateway.Limits;

internal interface IRequestCounter
{
    Task<long> CountAsync(long period, TimeSpan length, string sender);
}

internal sealed class MemoryCounter : IRequestCounter
{
    private Period _current = new(0, new ConcurrentDictionary<string, long>());

    public Task<long> CountAsync(long period, TimeSpan length, string sender)
    {
        var current = Volatile.Read(ref _current);

        if (current.Number != period)
        {
            var next = new Period(period, new ConcurrentDictionary<string, long>());
            var seen = Interlocked.CompareExchange(ref _current, next, current);
            current = seen == current ? next : seen;
        }

        return Task.FromResult(current.Senders.AddOrUpdate(sender, 1, (_, count) => count + 1));
    }

    private sealed record Period(long Number, ConcurrentDictionary<string, long> Senders);
}

internal sealed partial class SharedCounter(
    IConnectionMultiplexer redis,
    MemoryCounter own,
    ILogger<SharedCounter> logger) : IRequestCounter
{
    private const string KeyPrefix = "gateway:requests";
    private const int KeptPeriods = 2;

    private int _isOff;

    public async Task<long> CountAsync(long period, TimeSpan length, string sender)
    {
        try
        {
            var batch = redis.GetDatabase().CreateTransaction();
            RedisKey key = $"{KeyPrefix}:{length.TotalSeconds}:{period}:{sender}";
            var count = batch.StringIncrementAsync(key);
            _ = batch.KeyExpireAsync(key, length * KeptPeriods);
            await batch.ExecuteAsync();

            if (Interlocked.Exchange(ref _isOff, 0) == 1)
            {
                LogBack();
            }

            return await count;
        }
        catch (Exception exception) when (exception is RedisException or TimeoutException or TaskCanceledException)
        {
            if (Interlocked.Exchange(ref _isOff, 1) == 0)
            {
                LogOff(exception);
            }

            return await own.CountAsync(period, length, sender);
        }
    }

    [LoggerMessage(LogLevel.Error, "Requests are counted in this copy only, because the shared counter is off")]
    private partial void LogOff(Exception exception);

    [LoggerMessage(LogLevel.Information, "The shared request counter works again")]
    private partial void LogBack();
}
