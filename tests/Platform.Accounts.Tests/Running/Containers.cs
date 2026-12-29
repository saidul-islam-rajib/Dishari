using Platform.Testing;

[assembly: AssemblyFixture(typeof(Platform.Accounts.Tests.Running.Containers))]

namespace Platform.Accounts.Tests.Running;

public sealed class Containers() : ServiceContainers("accounts");
