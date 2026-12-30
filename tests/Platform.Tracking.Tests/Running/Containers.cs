using Platform.Testing;
using Testcontainers.Redis;

[assembly: AssemblyFixture(typeof(Platform.Tracking.Tests.Running.Containers))]

namespace Platform.Tracking.Tests.Running;

public sealed class Containers() : ServiceContainers("tracking")
{
    private readonly RedisContainer _places = new RedisBuilder(Images.Redis).Build();

    public string Places => _places.GetConnectionString();

    public override async ValueTask InitializeAsync()
    {
        await Task.WhenAll(_places.StartAsync(), base.InitializeAsync().AsTask());
    }

    public override async ValueTask DisposeAsync()
    {
        await _places.DisposeAsync();
        await base.DisposeAsync();
        GC.SuppressFinalize(this);
    }
}
