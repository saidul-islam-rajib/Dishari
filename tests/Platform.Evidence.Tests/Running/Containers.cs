using Platform.Testing;

[assembly: AssemblyFixture(typeof(Platform.Evidence.Tests.Running.Containers))]

namespace Platform.Evidence.Tests.Running;

public sealed class Containers() : ServiceContainers("evidence")
{
    public StorageServer Storage { get; } = new();

    public override async ValueTask InitializeAsync() =>
        await Task.WhenAll(base.InitializeAsync().AsTask(), Storage.InitializeAsync().AsTask());

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        await Storage.DisposeAsync();
    }
}
