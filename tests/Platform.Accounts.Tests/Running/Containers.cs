using Platform.Testing;
using Testcontainers.Kafka;

[assembly: AssemblyFixture(typeof(Platform.Accounts.Tests.Running.Containers))]

namespace Platform.Accounts.Tests.Running;

public sealed class Containers() : ServiceContainers("accounts")
{
    public static async Task<KafkaContainer> StartKafkaAsync(CancellationToken cancellationToken)
    {
        var kafka = new KafkaBuilder(Images.Kafka).Build();
        await kafka.StartAsync(cancellationToken);
        return kafka;
    }
}
