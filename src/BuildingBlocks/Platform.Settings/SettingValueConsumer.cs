using Platform.AccountsDecisions.Contracts.Events;
using Platform.Application;

namespace Platform.Settings;

public sealed class SettingValueConsumer(IKnownSettings settings) : IEventConsumer<SettingValueChanged>
{
    public Task HandleAsync(SettingValueChanged integrationEvent, CancellationToken cancellationToken) =>
        settings.KeepAsync(integrationEvent, cancellationToken);
}
