using System.ComponentModel.DataAnnotations;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Platform.Persistence;

public abstract partial class RepeatedWork(
    IServiceScopeFactory scopes, TimeSpan every, TimeProvider clock, ILogger logger) : BackgroundService
{
    public async Task RunOnceAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        await WorkAsync(scope.ServiceProvider, cancellationToken);
    }

    protected abstract Task WorkAsync(IServiceProvider services, CancellationToken cancellationToken);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(every, clock);

        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await RunOnceAsync(stoppingToken);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                LogFailure(logger, exception, GetType().Name);
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "The repeated work {Work} failed and is tried again later")]
    private static partial void LogFailure(ILogger logger, Exception exception, string work);
}

public interface ICleaner
{
    Task CleanAsync(CancellationToken cancellationToken);
}

public sealed class CleaningOptions
{
    public const string Section = "Cleaning";

    [Required]
    public TimeSpan? Interval { get; set; }
}

public sealed class CleaningService(
    IServiceScopeFactory scopes, CleaningOptions options, TimeProvider clock, ILogger<CleaningService> logger)
    : RepeatedWork(scopes, options.Interval!.Value, clock, logger)
{
    protected override async Task WorkAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        foreach (var cleaner in services.GetServices<ICleaner>())
        {
            await cleaner.CleanAsync(cancellationToken);
        }
    }
}
