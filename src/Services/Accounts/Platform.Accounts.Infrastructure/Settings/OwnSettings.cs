using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Platform.Accounts.Application.Settings;
using Platform.Application;
using Platform.Domain;
using Platform.Messaging;
using Platform.Settings.Contracts;
using Platform.Settings.Contracts.Events;

namespace Platform.Accounts.Infrastructure.Settings;

public sealed class SettingIntake(IServiceScopeFactory scopes)
{
    public async Task StoreAsync(
        string service,
        IReadOnlyList<DeclaredSetting> declared,
        CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var defined = await scope.ServiceProvider.GetRequiredService<SettingDefiner>()
            .DefineAsync(service, declared, cancellationToken);

        if (!defined.Succeeded)
        {
            throw new InvalidOperationException(
                $"The settings of {service} were refused: {string.Join(", ", defined.Errors.Select(Describe))}");
        }
    }

    private static string Describe(Error error) =>
        error.Details.TryGetValue(SettingDefiner.KeyDetail, out var key) ? $"{key} {error.Code}" : error.Code;
}

public sealed class OwnSettings(SettingIntake intake, IReadOnlyList<DeclaredSetting> declared, MessagingOptions messaging)
    : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        await intake.StoreAsync(messaging.Service, declared, cancellationToken);

        foreach (var (owner, settings) in SettingDeclarations.ReadSharedFrom(typeof(OwnSettings).Assembly))
        {
            await intake.StoreAsync(owner, settings, cancellationToken);
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}

public sealed class DeclaredSettingsConsumer(SettingIntake intake) : IEventConsumer<SettingsDeclared>
{
    public Task HandleAsync(SettingsDeclared integrationEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        return intake.StoreAsync(integrationEvent.Service, integrationEvent.Settings, cancellationToken);
    }
}
