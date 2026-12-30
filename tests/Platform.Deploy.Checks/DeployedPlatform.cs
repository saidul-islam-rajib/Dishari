using System.Net;
using System.Net.Sockets;
using System.Reflection;
using Platform.Deploy.Checks;
using Platform.Testing;

[assembly: AssemblyFixture(typeof(DeployedPlatform))]

namespace Platform.Deploy.Checks;

public sealed class DeployedPlatform : IAsyncLifetime
{
    private const string StartLimitSeconds = "240";

    private readonly string _secrets = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
    private readonly Dictionary<string, string> _environment = new()
    {
        ["PROJECT_NAME"] = $"check-{Guid.NewGuid():N}",
        ["ENVIRONMENT"] = "Development",
        ["PRETEND_MESSAGES"] = "true",
        ["PRETEND_RIDES"] = "true",
        ["PRETEND_CALLS"] = "true",
        ["PRETEND_NOTICES"] = "true",
        ["PRETEND_PAYMENTS"] = "true",
        ["GATEWAY_ADDRESS"] = $"127.0.0.1:{FindFreePort()}",
        ["CHARTS_ADDRESS"] = $"127.0.0.1:{FindFreePort()}",
    };

    private AlertInbox? _alerts;
    private PlatformClient? _people;
    private Task<StaffPerson>? _owner;

    public static string Root { get; } = typeof(DeployedPlatform).Assembly
        .GetCustomAttributes<AssemblyMetadataAttribute>()
        .Single(attribute => attribute.Key == "RepositoryRoot").Value!;

    public Uri Gateway => new($"http://{_environment["GATEWAY_ADDRESS"]}");

    public Uri Charts => new($"http://{_environment["CHARTS_ADDRESS"]}");

    internal AlertInbox Alerts => _alerts!;

    internal PlatformClient People => _people ??= new PlatformClient(this);

    internal Task<StaffPerson> OpenOwnerAsync() => _owner ??= OpenKnownOwnerAsync();

    public async ValueTask InitializeAsync()
    {
        var bridge = await Shell.RunAsync(
            "docker",
            ["network", "inspect", "bridge", "--format", "{{(index .IPAM.Config 0).Gateway}}"]);
        _alerts = await AlertInbox.OpenAsync(IPAddress.Parse(bridge.Trim()));
        var created = await Shell.RunAsync(
            Path.Combine(Root, "deploy", "new-secrets.sh"),
            [],
            new Dictionary<string, string>
            {
                ["PUBLIC_ADDRESS"] = Gateway.ToString(),
                ["ALERT_ADDRESS"] = $"http://{bridge.Trim()}:{_alerts.Port}/",
            });
        await File.WriteAllTextAsync(_secrets, created);
        await ComposeAsync("up", "--detach", "--wait", "--wait-timeout", StartLimitSeconds);
        using var client = new HttpClient();
        (await Eventually.IsTrueAsync(
            () => AnswersAsync(client),
            CancellationToken.None)).ShouldBeTrue();
    }

    public async ValueTask DisposeAsync()
    {
        _people?.Dispose();
        await ComposeAsync("down", "--volumes", "--timeout", "2");
        File.Delete(_secrets);

        if (_alerts is not null)
        {
            await _alerts.DisposeAsync();
        }
    }

    internal Task<Finished> TryComposeAsync(params string[] arguments) =>
        Shell.TryRunAsync(Path.Combine(Root, "deploy", "platform.sh"), [_secrets, .. arguments], _environment);

    public Task<string> ComposeAsync(params string[] arguments) =>
        Shell.RunAsync(Path.Combine(Root, "deploy", "platform.sh"), [_secrets, .. arguments], _environment);

    public async Task<string> ReadErrorsAsync() => string.Join(
        '\n',
        (await ComposeAsync("logs", "--no-color", "accounts", "gateway")).Split('\n')
            .Where(line => line.Contains("\"Error\"", StringComparison.Ordinal)));

    public string ReadSecret(string name) => ReadSecrets()[name];

    public IReadOnlyDictionary<string, string> ReadSecrets() => File.ReadLines(_secrets)
        .Select(line => line.Split('=', 2))
        .Where(parts => !parts[0].EndsWith("_ADDRESS", StringComparison.Ordinal))
        .ToDictionary(parts => parts[0], parts => parts[1]);

    public async Task<string> AskMetricsAsync(string query) => await ComposeAsync(
        "exec", "--no-TTY", "metrics", "promtool", "query", "instant", "http://localhost:9090", query);

    private async Task<StaffPerson> OpenKnownOwnerAsync()
    {
        var owner = await People.OpenOwnerAsync();
        (await Eventually.IsTrueAsync(
            async () => (await owner.Client.GetAsync(PlatformClient.InLive("admin/dangers"))).IsSuccessStatusCode,
            CancellationToken.None)).ShouldBeTrue();
        await PlatformClient.AllowManyAsync(owner);
        return owner;
    }

    private async Task<bool> AnswersAsync(HttpClient client)
    {
        try
        {
            using var answer = await client.GetAsync(new Uri(Gateway, "/api/accounts/settings"));
            return answer.IsSuccessStatusCode;
        }
        catch (HttpRequestException)
        {
            return false;
        }
    }

    private static int FindFreePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }
}
