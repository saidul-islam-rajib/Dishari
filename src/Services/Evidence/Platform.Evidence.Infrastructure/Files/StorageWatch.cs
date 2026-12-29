using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Platform.Evidence.Application.Files;

namespace Platform.Evidence.Infrastructure.Files;

internal sealed partial class StorageWatch(
    IServiceScopeFactory scopes, StorageOptions options, TimeProvider clock, ILogger<StorageWatch> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(options.MeasureEvery!.Value, clock);

        do
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<StorageRoom>().MeasureAsync(stoppingToken);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                LogOff(exception);
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    [LoggerMessage(LogLevel.Warning, "The used storage could not be measured")]
    private partial void LogOff(Exception exception);
}
