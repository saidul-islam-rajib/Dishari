using System.Collections.Concurrent;
using System.ComponentModel.DataAnnotations;
using System.Runtime.CompilerServices;
using System.Threading.Channels;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Npgsql;
using Platform.Application;

namespace Platform.Messaging.Changes;

public sealed class ChangeOptions
{
    public const string Section = "Changes";
    public const string Channel = "person_changes";

    [Required]
    public TimeSpan? SignEvery { get; set; }

    [Required]
    public TimeSpan? OpenFor { get; set; }

    [Required]
    public TimeSpan? TryAgainAfter { get; set; }
}

public sealed class DatabaseSignals<TContext>(TContext context) : IChangeSignals
    where TContext : DbContext
{
    public Task TellAsync(Guid accountId, CancellationToken cancellationToken) =>
        context.Database.ExecuteSqlAsync($"select pg_notify({ChangeOptions.Channel}, {accountId.ToString()})", cancellationToken);
}

internal sealed class ChangeFeed(ChangeOptions options, TimeProvider clock) : IChangeFeed
{
    public const string Changed = "changed";
    public const string Alive = "alive";

    private readonly ConcurrentDictionary<Guid, ConcurrentDictionary<Channel<string>, bool>> _open = new();

    public async IAsyncEnumerable<string> FollowAsync(Guid accountId, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var own = Channel.CreateBounded<string>(new BoundedChannelOptions(1) { FullMode = BoundedChannelFullMode.DropWrite });
        var phones = _open.GetOrAdd(accountId, _ => new());
        phones[own] = true;
        var ends = clock.GetUtcNow() + options.OpenFor!.Value;

        try
        {
            yield return Changed;

            while (clock.GetUtcNow() < ends && !cancellationToken.IsCancellationRequested)
            {
                yield return await WaitAsync(own, cancellationToken) ? Changed : Alive;
            }
        }
        finally
        {
            phones.TryRemove(own, out _);
        }
    }

    public void Tell(Guid accountId)
    {
        foreach (var phone in _open.TryGetValue(accountId, out var phones) ? phones.Keys : [])
        {
            phone.Writer.TryWrite(Changed);
        }
    }

    public void TellEverybody()
    {
        foreach (var account in _open.Keys)
        {
            Tell(account);
        }
    }

    private async Task<bool> WaitAsync(Channel<string> own, CancellationToken cancellationToken)
    {
        using var sign = new CancellationTokenSource(options.SignEvery!.Value, clock);
        using var both = CancellationTokenSource.CreateLinkedTokenSource(sign.Token, cancellationToken);

        try
        {
            await own.Reader.ReadAsync(both.Token);
            return true;
        }
        catch (OperationCanceledException)
        {
            return false;
        }
    }
}

internal sealed partial class SignalListener(
    SignalDatabase database, ChangeFeed feed, ChangeOptions options, TimeProvider clock, ILogger<SignalListener> logger)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ListenAsync(stoppingToken);
            }
            catch (Exception failure) when (failure is NpgsqlException or TimeoutException or IOException)
            {
                LogLost(logger, failure);
                await Task.Delay(options.TryAgainAfter!.Value, clock, stoppingToken);
            }
        }
    }

    private async Task ListenAsync(CancellationToken cancellationToken)
    {
        await using var connection = new NpgsqlConnection(
            new NpgsqlConnectionStringBuilder(database.Connection) { Pooling = false, KeepAlive = (int)options.SignEvery!.Value.TotalSeconds }.ConnectionString);
        connection.Notification += (_, signal) =>
        {
            if (Guid.TryParse(signal.Payload, out var account))
            {
                feed.Tell(account);
            }
        };
        await connection.OpenAsync(cancellationToken);
        await using var listen = new NpgsqlCommand($"listen {ChangeOptions.Channel}", connection);
        await listen.ExecuteNonQueryAsync(cancellationToken);
        feed.TellEverybody();

        while (!cancellationToken.IsCancellationRequested)
        {
            await connection.WaitAsync(cancellationToken);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "The connection for changes was lost and is opened again")]
    private static partial void LogLost(ILogger logger, Exception failure);
}

internal sealed record SignalDatabase(string Connection);
