using Platform.Testing;

[assembly: AssemblyFixture(typeof(Platform.Talk.Tests.Running.Containers))]

namespace Platform.Talk.Tests.Running;

public sealed class Containers() : ServiceContainers("talk");
