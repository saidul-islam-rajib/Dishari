using System.Collections.Concurrent;
using StackExchange.Redis;

namespace Platform.Gateway.Limits;

internal interface IRequestCounter
{
    Task<long> CountAsync(long period, TimeSpan length, string sender, long amount = 1);
}

internal sealed class MemoryCounter : IRequestCounter
{
    private readonly ConcurrentDictionary<TimeSpan, Period> _periods = new();

    public Task<long> CountAsync(long period, TimeSpan length, string sender, long amount = 1)
    {
        var current = _periods.AddOrUpdate(
            length,
            _ => new Period(period, new ConcurrentDictionary<string, long>()),
            (_, known) => known.Number == period ? known : new Period(period, new ConcurrentDictionary<string, long>()));

        return Task.FromResult(current.Senders.AddOrUpdate(sender, amount, (_, count) => count + amount));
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

    public async Task<long> CountAsync(long period, TimeSpan length, string sender, long amount = 1)
    {
        try
        {
            var batch = redis.GetDatabase().CreateTransaction();
            RedisKey key = $"{KeyPrefix}:{length.TotalSeconds}:{period}:{sender}";
            var count = batch.StringIncrementAsync(key, amount);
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

            return await own.CountAsync(period, length, sender, amount);
        }
    }

    [LoggerMessage(LogLevel.Error, "Requests are counted in this copy only, because the shared counter is off")]
    private partial void LogOff(Exception exception);

    [LoggerMessage(LogLevel.Information, "The shared request counter works again")]
    private partial void LogBack();
}
