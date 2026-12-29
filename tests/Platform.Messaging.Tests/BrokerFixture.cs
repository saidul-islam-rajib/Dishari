using Platform.Testing;
using Testcontainers.Kafka;
using Testcontainers.PostgreSql;

namespace Platform.Messaging.Tests;

public sealed class BrokerFixture : IAsyncLifetime
{
    public KafkaContainer Kafka { get; } = new KafkaBuilder(Images.Kafka).Build();

    public PostgreSqlContainer Database { get; } = new PostgreSqlBuilder(Images.Database).Build();

    public async ValueTask InitializeAsync() => await Task.WhenAll(Kafka.StartAsync(), Database.StartAsync());

    public async ValueTask DisposeAsync()
    {
        await Kafka.DisposeAsync();
        await Database.DisposeAsync();
    }
}
