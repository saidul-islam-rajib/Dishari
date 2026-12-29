using Platform.Testing;

[assembly: AssemblyFixture(typeof(Platform.Live.Tests.Running.Containers))]

namespace Platform.Live.Tests.Running;

public sealed class Containers() : ServiceContainers("live");
