using Npgsql;
using Platform.Testing;
using Testcontainers.Kafka;
using Testcontainers.PostgreSql;

[assembly: AssemblyFixture(typeof(Platform.Accounts.Tests.Running.Containers))]

namespace Platform.Accounts.Tests.Running;

public sealed class Containers : IAsyncLifetime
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

    public string NewDatabase() => new NpgsqlConnectionStringBuilder(_database.GetConnectionString())
    {
        Database = $"accounts_{Guid.NewGuid():N}",
        MaxPoolSize = 20,
    }.ConnectionString;

    public async ValueTask InitializeAsync() => await Task.WhenAll(_kafka.StartAsync(), _database.StartAsync());

    public async ValueTask DisposeAsync()
    {
        await _kafka.DisposeAsync();
        await _database.DisposeAsync();
    }
}
