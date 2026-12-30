using Platform.Testing;

[assembly: AssemblyFixture(typeof(Platform.Payments.Tests.Running.Containers))]

namespace Platform.Payments.Tests.Running;

public sealed class Containers() : ServiceContainers("payments");
