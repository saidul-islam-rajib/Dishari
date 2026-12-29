using Platform.Testing;

[assembly: AssemblyFixture(typeof(Platform.Evidence.Tests.Running.Containers))]

namespace Platform.Evidence.Tests.Running;

public sealed class Containers() : ServiceContainers("evidence");
