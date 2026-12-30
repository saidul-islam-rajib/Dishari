using Platform.Testing;

[assembly: AssemblyFixture(typeof(Platform.Rides.Tests.Running.Containers))]

namespace Platform.Rides.Tests.Running;

public sealed class Containers() : ServiceContainers("rides");
