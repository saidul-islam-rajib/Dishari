using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Platform.Application;
using Platform.Domain;
using Platform.Messaging;
using Platform.Settings.Contracts;
using Platform.Settings.Contracts.Events;

namespace Platform.Settings;

internal sealed class SettingAnnouncer(
    IReadOnlyList<DeclaredSetting> declared,
    IServiceScopeFactory scopes,
    MessagingOptions messaging) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var publisher = scope.ServiceProvider.GetRequiredService<IEventPublisher>();
        await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().ExecuteAsync(
            async _ =>
            {
                await publisher.PublishAsync(new SettingsDeclared(messaging.Service, declared), messaging.Service);
                return Result.Success(Unit.Value);
            },
            keepChangesOnFailure: false,
            cancellationToken);
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
