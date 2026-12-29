namespace Platform.Application;

public interface IEventPublisher
{
    Task PublishAsync<TEvent>(TEvent integrationEvent, string orderingKey)
        where TEvent : class;
}
