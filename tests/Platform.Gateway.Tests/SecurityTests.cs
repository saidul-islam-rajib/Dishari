using System.Net;
using Microsoft.Extensions.DependencyInjection;
using Platform.Application;
using Platform.Testing;

namespace Platform.Gateway.Tests;

public sealed class SecurityTests(RedisFixture redis) : IAsyncLifetime
{
    private const string SignUpLimit = "gateway.sign_up_requests";
    private const string TokenLimit = "gateway.token_requests";
    private const string RideLimit = "gateway.ride_reports";
    private const string PhoneLimit = "gateway.phone_requests";
    private const string Hello = "/api/accounts/hello";

    private readonly SampleService _service = new();
    private readonly string _address = GatewayApp.NewAddress();

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => await _service.StartAsync(Token);

    public ValueTask DisposeAsync() => _service.DisposeAsync();

    [Theory]
    [InlineData(SignUpLimit, "/api/accounts/codes")]
    [InlineData(SignUpLimit, "/api/accounts/codes/resend")]
    [InlineData(SignUpLimit, "/api/accounts//CODES")]
    [InlineData(SignUpLimit, "/api/accounts/%63odes")]
    [InlineData(SignUpLimit, "/api/accounts/phones")]
    [InlineData(SignUpLimit, "/api/accounts/recoveries")]
    [InlineData(SignUpLimit, "/api/accounts/staff/invitation")]
    [InlineData(TokenLimit, "/api/accounts/connect/token")]
    [InlineData(RideLimit, "/api/live/ride-reports")]
    public async Task Costly_requests_are_counted_for_the_address_over_a_longer_time(string limit, string path)
    {
        _service.Settings[limit] = "3";
        using var gateway = Start();
        using var client = gateway.CreateFrom(_address);
        using var elsewhere = gateway.CreateFrom();
        await WaitForAsync(gateway, limit, "3");

        for (var count = 0; count < 3; count++)
        {
            (await SendAsync(client, path)).ShouldNotBe(HttpStatusCode.TooManyRequests);
        }

        gateway.Clock.Move(TimeSpan.FromMinutes(9));
        using var refused = await client.PostAsync(path, null, Token);
        refused.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        refused.Headers.RetryAfter!.Delta.ShouldBe(TimeSpan.FromSeconds(59));
        (await refused.ReadErrorAsync()).Code.ShouldBe(RequestErrorCodes.TooMany);
        (await client.GetAsync(Hello, Token)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await SendAsync(elsewhere, path)).ShouldNotBe(HttpStatusCode.TooManyRequests);

        gateway.Clock.Move(TimeSpan.FromMinutes(1));
        (await SendAsync(client, path)).ShouldNotBe(HttpStatusCode.TooManyRequests);
    }

    [Fact]
    public async Task Signing_in_does_not_free_an_address_from_its_limit()
    {
        _service.Settings[SignUpLimit] = "1";
        using var gateway = Start();
        await WaitForAsync(gateway, SignUpLimit, "1");
        using var guest = gateway.CreateFrom(_address);
        using var person = gateway.CreateFrom(_address, _service.CreateToken(Guid.NewGuid().ToString()));

        (await SendAsync(guest, "/api/accounts/codes")).ShouldNotBe(HttpStatusCode.TooManyRequests);
        (await SendAsync(person, "/api/accounts/codes")).ShouldBe(HttpStatusCode.TooManyRequests);
    }

    [Fact]
    public async Task An_emergency_alert_is_not_refused_because_of_other_requests_but_has_a_limit()
    {
        const string alerts = "/api/support/alerts";
        _service.Settings[PhoneLimit] = "2";
        using var gateway = Start();
        await WaitForAsync(gateway, PhoneLimit, "2");
        using var person = gateway.CreateFrom(_address, _service.CreateToken(Guid.NewGuid().ToString()));

        await person.GetAsync(Hello, Token);
        await person.GetAsync(Hello, Token);
        (await person.GetAsync(Hello, Token)).StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);

        (await SendAsync(person, alerts)).ShouldNotBe(HttpStatusCode.TooManyRequests);
        (await SendAsync(person, "/api/support//ALERTS/")).ShouldNotBe(HttpStatusCode.TooManyRequests);
        (await SendAsync(person, alerts)).ShouldBe(HttpStatusCode.TooManyRequests);
    }

    [Fact]
    public async Task Answers_are_neither_kept_nor_guessed_and_do_not_name_the_server()
    {
        using var gateway = Start();
        using var client = gateway.CreateFrom();

        using var answer = await client.GetAsync(Hello, Token);
        using var settings = await client.GetAsync("/api/accounts/settings", Token);
        using var page = await client.GetAsync("/hello", Token);

        answer.Headers.CacheControl!.NoStore.ShouldBeTrue();
        settings.Headers.CacheControl!.ToString().ShouldBe("no-cache");
        page.Headers.CacheControl.ShouldBeNull();

        foreach (var response in new[] { answer, settings, page })
        {
            response.Headers.GetValues("X-Content-Type-Options").ShouldBe(["nosniff"]);
            response.Headers.Contains("Server").ShouldBeFalse();
        }
    }

    [Theory]
    [InlineData("https", true)]
    [InlineData("http", false)]
    public async Task Browsers_are_told_to_stay_on_the_safe_connection(string scheme, bool expected)
    {
        using var gateway = Start();
        using var client = gateway.CreateFrom();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/hello");
        request.Headers.Host = "platform.test";
        request.Headers.Add("X-Forwarded-Proto", scheme);

        using var response = await client.SendAsync(request, Token);

        response.Headers.Contains("Strict-Transport-Security").ShouldBe(expected);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task The_real_address_behind_a_proxy_is_known_only_when_there_is_one(bool isBehind)
    {
        using var gateway = Start(
            ("Gateway:TrustedProxies:0", "192.0.2.0/24"),
            ("Gateway:TrustedProxies:1", "2001:db8::/32"),
            ("Gateway:BehindProxy", $"{isBehind}"));
        using var client = gateway.CreateFrom("198.51.100.7");

        var seen = await client.GetStringAsync("/api/accounts/address", Token);

        seen.StartsWith("198.51.100.7", StringComparison.Ordinal).ShouldBe(isBehind);
    }

    [Fact]
    public void A_limit_without_paths_stops_the_start() =>
        Should.Throw<Exception>(() => Start(("Gateway:AddressLimits:9:Setting", SignUpLimit)));

    [Theory]
    [InlineData("172.18.5.9", 16, "172.18.0.0/16")]
    [InlineData("10.1.2.3", 8, "10.0.0.0/8")]
    [InlineData("192.0.2.77", 27, "192.0.2.64/27")]
    [InlineData("192.0.2.77", 32, "192.0.2.77/32")]
    [InlineData("192.0.2.77", 0, "0.0.0.0/0")]
    [InlineData("2001:db8:1:2:3::4", 64, "2001:db8:1:2::/64")]
    public void The_network_around_an_address_is_found(string address, int length, string expected) =>
        OwnNetworks.Around(IPAddress.Parse(address), length).ToString().ShouldBe(expected);

    private GatewayApp Start(params (string Key, string Value)[] settings) =>
        new(_service, redis.Connection, settings.ToDictionary(setting => setting.Key, setting => setting.Value));

    private static async Task<HttpStatusCode> SendAsync(HttpClient client, string path)
    {
        using var response = await client.PostAsync(path, null, Token);
        return response.StatusCode;
    }

    private static async Task WaitForAsync(GatewayApp gateway, string key, string value) =>
        (await Eventually.IsTrueAsync(
            async () =>
            {
                var values = await gateway.Services.GetRequiredService<ISettings>().ReadAsync(Token);
                return values.Text(key) == value;
            },
            Token)).ShouldBeTrue();
}
