using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Platform.ServiceDefaults.Http;
using Platform.Testing;
using Testcontainers.Redis;

[assembly: AssemblyFixture(typeof(Platform.Gateway.Tests.RedisFixture))]

namespace Platform.Gateway.Tests;

public sealed class RedisFixture : IAsyncLifetime
{
    private readonly RedisContainer _redis = new RedisBuilder(Images.Redis).Build();

    public string Connection => _redis.GetConnectionString();

    public async ValueTask InitializeAsync() => await _redis.StartAsync();

    public ValueTask DisposeAsync() => _redis.DisposeAsync();
}

internal sealed class FixedClock : TimeProvider
{
    private DateTimeOffset _now = new(2027, 1, 1, 0, 0, 1, TimeSpan.Zero);

    public void Move(TimeSpan by) => _now += by;

    public override DateTimeOffset GetUtcNow() => _now;
}

internal sealed class GatewayApp : WebApplicationFactory<Program>
{
    private static int _addresses;

    private readonly Dictionary<string, string> _settings;

    public GatewayApp(SampleService service, string redis, Dictionary<string, string>? settings = null)
    {
        _settings = new Dictionary<string, string>
        {
            ["services:accounts:http:0"] = service.Address,
            ["services:live:http:0"] = service.Address,
            ["services:evidence:http:0"] = service.Address,
            ["services:support:http:0"] = service.Address,
            ["services:identity:http:0"] = service.Address,
            ["services:rides:http:0"] = service.Address,
            ["services:tracking:http:0"] = service.Address,
            ["services:payments:http:0"] = service.Address,
            ["services:talk:http:0"] = service.Address,
            ["services:dashboard:http:0"] = service.Address,
            ["ConnectionStrings:redis"] = redis,
            ["Gateway:TrustedProxies:0"] = "127.0.0.0/8",
            ["Gateway:TrustedProxies:1"] = "::1/128",
            ["Gateway:RefreshSettingsAfter"] = "00:00:00.100",
        };

        foreach (var (key, value) in settings ?? [])
        {
            _settings[key] = value;
        }

        UseKestrel(0);
        StartServer();
    }

    public FixedClock Clock { get; } = new();

    public static string NewAddress()
    {
        var number = Interlocked.Increment(ref _addresses);
        return $"10.0.{number / 256}.{number % 256}";
    }

    public HttpClient CreateFrom(string? address = null, string? token = null)
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Add("X-Forwarded-For", address ?? NewAddress());

        if (token is not null)
        {
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        return client;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        foreach (var (key, value) in _settings)
        {
            builder.UseSetting(key, value);
        }

        builder.ConfigureTestServices(services => services.AddSingleton<TimeProvider>(Clock));
    }
}

internal static class GatewayResponses
{
    public static async Task<ErrorItem> ReadErrorAsync(this HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<ErrorResponse>(TestContext.Current.CancellationToken))!
            .Errors.ShouldHaveSingleItem();
}
