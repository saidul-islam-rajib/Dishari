using System.Data.Common;
using Testcontainers.Kafka;
using Testcontainers.PostgreSql;
using Xunit;

namespace Platform.Testing;

public abstract class ServiceContainers(string service) : IAsyncLifetime
{
    private readonly KafkaContainer _kafka = new KafkaBuilder(Images.Kafka).Build();
    private readonly PostgreSqlContainer _database = new PostgreSqlBuilder(Images.Database)
        .WithCommand("-c", "max_connections=1000")
        .Build();

    public string Kafka => _kafka.GetBootstrapAddress();

    public static async Task<KafkaContainer> StartKafkaAsync(CancellationToken cancellationToken)
    {
        var kafka = new KafkaBuilder(Images.Kafka).Build();
        await kafka.StartAsync(cancellationToken);
        return kafka;
    }

    public string NewDatabase() => new DbConnectionStringBuilder
    {
        ConnectionString = _database.GetConnectionString(),
        ["Database"] = $"{service}_{Guid.NewGuid():N}",
        ["Maximum Pool Size"] = 20,
    }.ConnectionString;

    public virtual async ValueTask InitializeAsync() => await Task.WhenAll(_kafka.StartAsync(), _database.StartAsync());

    public virtual async ValueTask DisposeAsync()
    {
        GC.SuppressFinalize(this);
        await _kafka.DisposeAsync();
        await _database.DisposeAsync();
    }
}
