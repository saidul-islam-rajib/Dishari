using System.Security.Cryptography;
using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Configurations;
using DotNet.Testcontainers.Containers;
using Xunit;

namespace Platform.Testing;

public sealed class StorageServer : IAsyncLifetime
{
    private const int Port = 8333;
    private const string Script = "/opt/storage/start.sh";

    private readonly IContainer _server;

    public StorageServer()
    {
        _server = new ContainerBuilder(Images.Storage)
            .WithResourceMapping(
                Images.ReadStorageScript(), FilePath.Of(Script), fileMode: UnixFileModes.UserRead | UnixFileModes.UserExecute)
            .WithEntrypoint(Script)
            .WithEnvironment("EVIDENCE_STORAGE_KEY", EvidenceKey)
            .WithEnvironment("VISION_STORAGE_KEY", VisionKey)
            .WithPortBinding(Port, assignRandomHostPort: true)
            .WithWaitStrategy(Wait.ForUnixContainer().UntilCommandIsCompleted("test", "-f", "/tmp/ready"))
            .Build();
    }

    public string EvidenceKey { get; } = RandomNumberGenerator.GetHexString(32);

    public string VisionKey { get; } = RandomNumberGenerator.GetHexString(32);

    public string Address => new UriBuilder(Uri.UriSchemeHttp, _server.Hostname, _server.GetMappedPublicPort(Port)).ToString();

    public Task StopAsync() => _server.StopAsync();

    public async ValueTask InitializeAsync() => await _server.StartAsync();

    public ValueTask DisposeAsync() => _server.DisposeAsync();
}
