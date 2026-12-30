using Platform.Support.Domain.Alerts;

namespace Platform.Support.Application.Alerts;

public interface IAlertStore
{
    Task<EmergencyAlert?> FindAsync(EmergencyAlertId id, CancellationToken cancellationToken);

    Task<AlertMessage?> FindMessageAsync(AlertMessageId id, CancellationToken cancellationToken);

    Task<IReadOnlyList<AlertMessage>> ListMessagesAsync(EmergencyAlertId id, CancellationToken cancellationToken);

    Task<int> CountAsync(Guid accountId, DateTimeOffset since, CancellationToken cancellationToken);

    Task ForgetAccountAsync(Guid accountId, CancellationToken cancellationToken);

    void Add(EmergencyAlert alert);

    void Add(AlertMessage message);
}
