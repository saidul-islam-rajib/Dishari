using Platform.Accounts.Domain.Settings;
using Platform.AccountsDecisions.Contracts.Events;
using Platform.Application;

namespace Platform.Accounts.Application.Settings;

public sealed class PublishSettingValue(IEventPublisher publisher) : IDomainEventHandler<SettingChanged>
{
    public Task HandleAsync(SettingChanged domainEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);
        var setting = domainEvent.Setting;

        return publisher.PublishAsync(
            new SettingValueChanged(setting.Service, setting.Key, domainEvent.Value, domainEvent.Version),
            setting.Key);
    }
}
