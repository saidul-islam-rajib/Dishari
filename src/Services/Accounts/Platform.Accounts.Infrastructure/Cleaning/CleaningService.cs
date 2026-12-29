using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Platform.Accounts.Infrastructure.Sessions;

namespace Platform.Accounts.Infrastructure.Cleaning;

public sealed partial class CleaningService(
    IServiceScopeFactory scopes,
    TokenOptions options,
    TimeProvider clock,
    ILogger<CleaningService> logger) : BackgroundService
{
    public async Task CleanAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();

        foreach (var cleaner in scope.ServiceProvider.GetServices<ICleaner>())
        {
            await cleaner.CleanAsync(cancellationToken);
        }
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(options.CleaningInterval!.Value, clock);

        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await CleanAsync(stoppingToken);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                LogFailure(exception);
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Old data could not be cleaned")]
    private partial void LogFailure(Exception exception);
}
