using Platform.Testing;

[assembly: AssemblyFixture(typeof(Platform.Identity.Tests.Running.Containers))]

namespace Platform.Identity.Tests.Running;

public sealed class Containers() : ServiceContainers("identity");
