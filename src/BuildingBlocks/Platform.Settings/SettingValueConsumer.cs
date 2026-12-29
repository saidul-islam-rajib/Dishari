using Platform.Application;
using Platform.Settings.Contracts.Events;

namespace Platform.Settings;

public sealed class SettingValueConsumer(IKnownSettings settings) : IEventConsumer<SettingValueChanged>
{
    public Task HandleAsync(SettingValueChanged integrationEvent, CancellationToken cancellationToken) =>
        settings.KeepAsync(integrationEvent, cancellationToken);
}
