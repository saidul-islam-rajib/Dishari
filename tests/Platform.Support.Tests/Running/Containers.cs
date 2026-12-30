using Platform.Testing;

[assembly: AssemblyFixture(typeof(Platform.Support.Tests.Running.Containers))]

namespace Platform.Support.Tests.Running;

public sealed class Containers() : ServiceContainers("support");
