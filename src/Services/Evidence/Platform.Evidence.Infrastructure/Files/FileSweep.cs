using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Platform.Application;
using Platform.Evidence.Application;
using Platform.Evidence.Application.Files;
using Platform.Evidence.Application.Moves;
using Platform.Evidence.Application.Rides;
using Platform.Evidence.Domain.Uploads;

namespace Platform.Evidence.Infrastructure.Files;

public sealed partial class FileSweep(
    IServiceScopeFactory scopes, StorageOptions options, StorageMeter meter, TimeProvider clock, ILogger<FileSweep> logger)
    : BackgroundService
{
    private const int AtOnce = 100;
    private const int MostFailures = 3;

    public async Task SweepAsync(CancellationToken cancellationToken)
    {
        var goesOn = true;

        while (goesOn)
        {
            var due = await UseAsync(remover => remover.FindDueAsync(AtOnce, cancellationToken));
            goesOn = await RemoveAllAsync(due, cancellationToken) && due.Count == AtOnce;
        }

        await ForgetViewsAsync(cancellationToken);
        await ForgetPlacesAsync(cancellationToken);
        meter.Note(await UseAsync(remover => remover.CountWaitingAsync(options.CheckedWithin!.Value, cancellationToken)));
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(options.DeleteEvery!.Value, clock);

        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await SweepAsync(stoppingToken);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                LogStopped(exception);
            }
        }
    }

    private async Task<bool> RemoveAllAsync(IReadOnlyList<UploadId> due, CancellationToken cancellationToken)
    {
        var failures = 0;

        foreach (var id in due)
        {
            try
            {
                await UseAsync(remover => remover.RemoveAsync(id, cancellationToken));
            }
            catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
            {
                LogKept(id.Value, exception);

                if (++failures == MostFailures)
                {
                    return false;
                }
            }
        }

        return failures == 0;
    }

    private async Task ForgetViewsAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<ViewWatch>().ForgetOldAsync(cancellationToken);
    }

    private async Task ForgetPlacesAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var values = await scope.ServiceProvider.GetRequiredService<ISettings>().ReadAsync(cancellationToken);
        await scope.ServiceProvider.GetRequiredService<IRideStore>().ForgetBeforeAsync(
            clock.GetUtcNow().AddDays(-values.WholeNumber(EvidenceSettings.RideDays)), cancellationToken);
        await scope.ServiceProvider.GetRequiredService<IMoveStore>().ForgetBeforeAsync(
            clock.GetUtcNow().AddDays(-values.WholeNumber(EvidenceSettings.MoveDays)), cancellationToken);
    }

    private async Task<T> UseAsync<T>(Func<FileRemover, Task<T>> work)
    {
        await using var scope = scopes.CreateAsyncScope();
        return await work(scope.ServiceProvider.GetRequiredService<FileRemover>());
    }

    [LoggerMessage(LogLevel.Error, "Old files could not be found")]
    private partial void LogStopped(Exception exception);

    [LoggerMessage(LogLevel.Warning, "The file {Upload} could not be deleted yet")]
    private partial void LogKept(Guid upload, Exception exception);
}
