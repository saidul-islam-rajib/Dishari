using System.Diagnostics.Metrics;
using System.Net;
using System.Security.Cryptography;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.Metrics.Testing;
using Microsoft.Extensions.Options;
using Platform.Application;
using Platform.Gateway.Limits;
using Platform.ServiceDefaults.Http;
using Platform.Testing;

namespace Platform.Gateway.Tests;

public sealed class GatewayTests(RedisFixture redis) : IAsyncLifetime
{
    private const string Hello = "/api/accounts/hello";
    private const string PhoneLimit = "gateway.phone_requests";
    private const string PeopleLimit = "gateway.people_records";
    private const string GuestLimit = "gateway.guest_requests";

    private readonly SampleService _service = new();
    private readonly string _session = Guid.NewGuid().ToString();
    private readonly string _address = GatewayApp.NewAddress();

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => await _service.StartAsync(Token);

    public ValueTask DisposeAsync() => _service.DisposeAsync();

    [Fact]
    public async Task Requests_reach_the_service_and_come_back_unchanged()
    {
        using var gateway = Start();
        using var client = gateway.CreateFrom();

        (await client.GetStringAsync(Hello, Token)).ShouldBe("hello");
        using var content = new StringContent("ঢাকা");
        using var response = await client.PostAsync("/api/accounts/echo", content, Token);
        (await response.Content.ReadAsStringAsync(Token)).ShouldBe("ঢাকা");
        (await client.GetAsync("/api/accounts/refused", Token)).StatusCode.ShouldBe(HttpStatusCode.BadGateway);
        (await client.GetAsync("/api/other/hello", Token)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await client.GetAsync("/api", Token)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Other_addresses_open_the_dashboard_and_are_not_counted()
    {
        _service.Settings[GuestLimit] = "1";
        using var gateway = Start();
        await WaitForSettingAsync(gateway, GuestLimit, "1");
        using var client = gateway.CreateFrom(_address);

        (await client.GetStringAsync("/hello", Token)).ShouldBe("hello");
        (await client.GetStringAsync("/hello", Token)).ShouldBe("hello");
        (await client.GetAsync(Hello, Token)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await client.GetAsync(Hello, Token)).StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
    }

    [Theory]
    [InlineData("/api/accounts/health/ready")]
    [InlineData("/api/accounts/HEALTH/ready")]
    [InlineData("/api/accounts//health/ready")]
    [InlineData("/api/accounts/%68ealth/ready")]
    [InlineData("/api/accounts/version")]
    [InlineData("/api/tracking/inside/riders-nearby")]
    [InlineData("/api/rides/inside/trip-road")]
    [InlineData("/api/accounts/.well-known/jwks")]
    public async Task Pages_for_the_inside_stay_inside(string path)
    {
        using var gateway = Start();
        using var client = gateway.CreateFrom();

        using var response = await client.GetAsync(path, Token);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await response.ReadErrorAsync()).Code.ShouldBe(RequestErrorCodes.Unknown);
    }

    [Fact]
    public async Task The_limit_is_reached_exactly_and_opens_again()
    {
        using var gateway = Start((PhoneLimit, "3"));
        using var client = gateway.CreateFrom(token: _service.CreateToken(_session));
        await WaitForSettingAsync(gateway, PhoneLimit, "3");

        (await SendAsync(client, 3)).ShouldAllBe(status => status == HttpStatusCode.OK);
        using var refused = await client.GetAsync(Hello, Token);

        refused.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        refused.Headers.RetryAfter!.Delta.ShouldBe(TimeSpan.FromSeconds(9));
        var error = await refused.ReadErrorAsync();
        (error.Code, error.Details["seconds"].ToString()).ShouldBe((RequestErrorCodes.TooMany, "9"));

        gateway.Clock.Move(TimeSpan.FromSeconds(9));
        (await SendAsync(client, 1)).ShouldBe([HttpStatusCode.OK]);
    }

    [Fact]
    public async Task One_phone_flooding_does_not_stop_others_at_the_same_address()
    {
        using var gateway = Start((PhoneLimit, "20"), (GuestLimit, "30"));
        await WaitForSettingAsync(gateway, PhoneLimit, "20");
        using var flooding = gateway.CreateFrom(_address, _service.CreateToken(_session));
        using var karim = gateway.CreateFrom(_address, _service.CreateToken($"{_session}-karim"));
        using var guest = gateway.CreateFrom(_address);

        var flood = Task.WhenAll(Enumerable.Range(0, 300).Select(_ => SendAsync(flooding, 1)));
        var calm = await SendAsync(karim, 20);
        var results = (await flood).SelectMany(statuses => statuses).ToArray();

        calm.ShouldAllBe(status => status == HttpStatusCode.OK);
        results.Count(status => status == HttpStatusCode.OK).ShouldBe(20);
        results.Count(status => status == HttpStatusCode.TooManyRequests).ShouldBe(280);
        (await SendAsync(guest, 1)).ShouldBe([HttpStatusCode.OK]);
    }

    [Fact]
    public async Task Forged_and_old_tokens_count_for_the_address()
    {
        using var gateway = Start((GuestLimit, "10"));
        await WaitForSettingAsync(gateway, GuestLimit, "10");
        using var stranger = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        string[] tokens =
        [
            _service.CreateToken("one", stranger),
            _service.CreateToken("two", age: TimeSpan.FromHours(1)),
            _service.CreateToken("three", type: "other"),
            "not a token",
        ];
        var statuses = new List<HttpStatusCode>();

        for (var count = 0; count < 12; count++)
        {
            using var client = gateway.CreateFrom(_address, tokens[count % tokens.Length]);
            statuses.AddRange(await SendAsync(client, 1));
        }

        statuses.Count(status => status == HttpStatusCode.OK).ShouldBe(10);
        using var elsewhere = gateway.CreateFrom();
        (await SendAsync(elsewhere, 1)).ShouldBe([HttpStatusCode.OK]);
    }

    [Fact]
    public async Task Two_gateway_copies_share_one_count()
    {
        using var first = Start((PhoneLimit, "10"));
        using var second = Start((PhoneLimit, "10"));
        await WaitForSettingAsync(first, PhoneLimit, "10");
        await WaitForSettingAsync(second, PhoneLimit, "10");
        var token = _service.CreateToken(_session);
        using var one = first.CreateFrom(token: token);
        using var two = second.CreateFrom(token: token);

        HttpStatusCode[] statuses = [.. await SendAsync(one, 8), .. await SendAsync(two, 8)];

        statuses.Count(status => status == HttpStatusCode.OK).ShouldBe(10);
    }

    [Fact]
    public async Task Limits_still_work_when_the_shared_counter_is_off()
    {
        _service.Settings[PhoneLimit] = "10";
        using var gateway = new GatewayApp(_service, "127.0.0.1:1");
        await WaitForSettingAsync(gateway, PhoneLimit, "10");
        using var client = gateway.CreateFrom(token: _service.CreateToken(_session));

        (await SendAsync(client, 12)).Count(status => status == HttpStatusCode.OK).ShouldBe(10);
    }

    [Fact]
    public async Task Sign_in_keys_that_cannot_be_read_do_not_stop_requests()
    {
        _service.AreKeysOff = true;
        using var gateway = Start();
        using var client = gateway.CreateFrom(token: _service.CreateToken(_session));

        (await SendAsync(client, 1)).ShouldBe([HttpStatusCode.OK]);
    }

    [Theory]
    [InlineData("android", "1.1.9", HttpStatusCode.UpgradeRequired)]
    [InlineData("Android", "1.2.0", HttpStatusCode.OK)]
    [InlineData("android", "1.10.0", HttpStatusCode.OK)]
    [InlineData("android", "1.2.0-beta", HttpStatusCode.OK)]
    [InlineData("ios", "0.1.0", HttpStatusCode.OK)]
    [InlineData("ios", "0.0.9", HttpStatusCode.UpgradeRequired)]
    [InlineData("windows", "1.2.0", HttpStatusCode.BadRequest)]
    [InlineData("android", "new", HttpStatusCode.BadRequest)]
    [InlineData("android", "1.2", HttpStatusCode.BadRequest)]
    [InlineData("android", "-1.2.0", HttpStatusCode.BadRequest)]
    [InlineData("android", "", HttpStatusCode.BadRequest)]
    [InlineData("", "1.2.0", HttpStatusCode.BadRequest)]
    public async Task An_old_app_is_asked_to_update(string system, string version, HttpStatusCode expected)
    {
        using var gateway = Start(("apps.lowest_android", "1.2.0"));
        await WaitForSettingAsync(gateway, "apps.lowest_android", "1.2.0");
        using var client = gateway.CreateFrom();
        client.DefaultRequestHeaders.TryAddWithoutValidation("App-System", system);
        client.DefaultRequestHeaders.TryAddWithoutValidation("App-Version", version);

        using var response = await client.GetAsync(Hello, Token);

        response.StatusCode.ShouldBe(expected);

        if (expected == HttpStatusCode.UpgradeRequired)
        {
            (await response.ReadErrorAsync()).Code.ShouldBe(RequestErrorCodes.UpdateApp);
        }
    }

    [Theory]
    [InlineData("/api/accounts/hello", HttpStatusCode.OK, "1.2.0")]
    [InlineData("/api/accounts/hello/more", HttpStatusCode.NotFound, "1.2.0")]
    [InlineData("/api/accounts/hellos", HttpStatusCode.UpgradeRequired, null)]
    [InlineData("/api/accounts/address", HttpStatusCode.UpgradeRequired, null)]
    public async Task An_old_app_still_reads_what_keeps_a_rider_safe(string path, HttpStatusCode expected, string? lowest)
    {
        _service.Settings["apps.lowest_android"] = "1.2.0";
        using var gateway = new GatewayApp(
            _service, redis.Connection, new() { ["Gateway:PathsForOldApps:0"] = "/api/accounts/hello" });
        await WaitForSettingAsync(gateway, "apps.lowest_android", "1.2.0");
        using var client = gateway.CreateFrom();
        client.DefaultRequestHeaders.Add("App-System", "android");
        client.DefaultRequestHeaders.Add("App-Version", "1.1.9");

        using var response = await client.GetAsync(path, Token);

        response.StatusCode.ShouldBe(expected);
        (response.Headers.TryGetValues("App-Lowest-Version", out var values) ? values.Single() : null).ShouldBe(lowest);
    }

    [Theory]
    [InlineData("/api/accounts/hello", "android", HttpStatusCode.OK, "True")]
    [InlineData("/api/accounts/hellos", "android", HttpStatusCode.ServiceUnavailable, "True")]
    [InlineData("/api/accounts/address", "ios", HttpStatusCode.ServiceUnavailable, "True")]
    [InlineData("/api/accounts/address", null, HttpStatusCode.OK, null)]
    public async Task While_paused_the_apps_reach_only_what_keeps_people_safe(
        string path, string? system, HttpStatusCode expected, string? paused)
    {
        _service.Settings["apps.paused"] = "true";
        using var gateway = new GatewayApp(
            _service, redis.Connection, new() { ["Gateway:PathsInPause:0"] = "/api/accounts/hello" });
        await WaitForSettingAsync(gateway, "apps.paused", "true");
        using var client = gateway.CreateFrom();

        if (system is not null)
        {
            client.DefaultRequestHeaders.Add("App-System", system);
            client.DefaultRequestHeaders.Add("App-Version", "1.0.0");
        }

        using var response = await client.GetAsync(path, Token);

        response.StatusCode.ShouldBe(expected);
        (response.Headers.TryGetValues("App-Paused", out var values) ? values.Single() : null).ShouldBe(paused);

        if (expected == HttpStatusCode.ServiceUnavailable)
        {
            (await response.ReadErrorAsync()).Code.ShouldBe(RequestErrorCodes.Paused);
        }
    }

    [Fact]
    public async Task The_apps_work_again_as_soon_as_the_pause_ends()
    {
        using var gateway = Start(("apps.paused", "true"));
        await WaitForSettingAsync(gateway, "apps.paused", "true");
        using var client = gateway.CreateFrom();
        client.DefaultRequestHeaders.Add("App-System", "ios");
        client.DefaultRequestHeaders.Add("App-Version", "1.0.0");
        (await client.GetAsync(Hello, Token)).StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);

        _service.Settings["apps.paused"] = "false";
        await WaitForSettingAsync(gateway, "apps.paused", "false");
        using var response = await client.GetAsync(Hello, Token);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Headers.Contains("App-Paused").ShouldBeFalse();
    }

    [Theory]
    [InlineData("/api/support/alerts", false)]
    [InlineData("/api/support/alerts/0197a3f0-0000-7000-8000-000000000001", false)]
    [InlineData("/api/support/contacts", false)]
    [InlineData("/api/support/numbers", false)]
    [InlineData("/api/accounts/connect/token", false)]
    [InlineData("/api/live/hole-map", false)]
    [InlineData("/api/live/danger-types", false)]
    [InlineData("/api/support/offices", true)]
    [InlineData("/api/support/tickets", false)]
    [InlineData("/api/support/safety-line/one", false)]
    [InlineData("/api/talk/chats", false)]
    [InlineData("/api/support/admin/alerts", true)]
    [InlineData("/api/rides/trips/open", false)]
    [InlineData("/api/rides/work/trip/finish", false)]
    [InlineData("/api/tracking/place", false)]
    [InlineData("/api/rides/trips", true)]
    [InlineData("/api/rides/trips/", true)]
    [InlineData("/api/rides/tripsters/open", true)]
    [InlineData("/api/rides/work/offer", true)]
    public async Task An_old_app_still_sends_an_alert_and_warns(string path, bool isRefused)
    {
        using var gateway = Start(("apps.lowest_android", "1.2.0"));
        await WaitForSettingAsync(gateway, "apps.lowest_android", "1.2.0");
        using var client = gateway.CreateFrom();
        client.DefaultRequestHeaders.Add("App-System", "android");
        client.DefaultRequestHeaders.Add("App-Version", "1.1.9");

        using var response = await client.PostAsync(path, null, Token);

        (response.StatusCode == HttpStatusCode.UpgradeRequired).ShouldBe(isRefused);
        response.Headers.Contains("App-Lowest-Version").ShouldBe(!isRefused);
    }

    [Fact]
    public async Task A_service_that_is_off_gives_a_clear_answer_and_keeps_the_settings()
    {
        using var gateway = Start((PhoneLimit, "17"));
        await WaitForSettingAsync(gateway, PhoneLimit, "17");
        using var client = gateway.CreateFrom();
        await _service.StopAsync();

        using var response = await client.GetAsync(Hello, Token);

        response.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        (await response.ReadErrorAsync()).Code.ShouldBe(RequestErrorCodes.ServiceOff);
        (await client.GetAsync("/health/live", Token)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await ReadSettingAsync(gateway, PhoneLimit)).ShouldBe("17");

        await _service.StartAsync(Token);
        (await Eventually.IsTrueAsync(async () => (await SendAsync(client, 1))[0] == HttpStatusCode.OK, Token)).ShouldBeTrue();
    }

    [Fact]
    public async Task A_service_that_is_too_slow_gives_a_clear_answer()
    {
        using var gateway = new GatewayApp(_service, redis.Connection, new() { ["Gateway:AnswerWithin"] = "00:00:00.300" });
        using var client = gateway.CreateFrom();

        using var response = await client.GetAsync("/api/accounts/slow", Token);

        response.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
    }

    [Fact]
    public async Task Changed_settings_arrive_by_themselves_and_unchanged_ones_are_not_sent_again()
    {
        using var gateway = Start();
        (await ReadSettingAsync(gateway, PhoneLimit)).ShouldBe("100");

        _service.Settings[PhoneLimit] = "50";

        await WaitForSettingAsync(gateway, PhoneLimit, "50");
        (await Eventually.IsTrueAsync(() => Task.FromResult(_service.UnchangedReads > 0), Token)).ShouldBeTrue();
        _service.SettingReads.ShouldBeGreaterThan(_service.UnchangedReads);
    }

    [Fact]
    public async Task A_body_that_is_too_large_is_refused()
    {
        using var gateway = Start();
        using var client = gateway.CreateFrom();
        using var content = new ByteArrayContent(new byte[1048577]);

        using var response = await client.PostAsync("/api/accounts/echo", content, Token);

        response.StatusCode.ShouldBe(HttpStatusCode.RequestEntityTooLarge);
    }

    [Theory]
    [InlineData("uploads", true, 8388608, HttpStatusCode.OK)]
    [InlineData("uploads", true, 8388609, HttpStatusCode.RequestEntityTooLarge)]
    [InlineData("uploads", false, 1048577, HttpStatusCode.RequestEntityTooLarge)]
    [InlineData("echo", true, 1048577, HttpStatusCode.RequestEntityTooLarge)]
    public async Task Only_signed_in_people_send_larger_bodies_and_only_as_uploads(
        string path, bool signedIn, int bytes, HttpStatusCode expected)
    {
        using var gateway = Start();
        using var client = gateway.CreateFrom(token: signedIn ? _service.CreateToken(_session) : null);
        client.DefaultRequestHeaders.ExpectContinue = true;
        using var content = new ByteArrayContent(new byte[bytes]);

        (await client.PostAsync($"/api/evidence/{path}", content, Token)).StatusCode.ShouldBe(expected);
    }

    [Fact]
    public async Task The_real_address_is_passed_on_and_cannot_be_invented()
    {
        using var trusting = Start();
        using var known = trusting.CreateFrom("198.51.100.7");
        (await known.GetStringAsync("/api/accounts/address", Token)).ShouldBe("198.51.100.7");

        using var careful = new GatewayApp(
            _service,
            redis.Connection,
            new() { ["Gateway:TrustedProxies:0"] = "192.0.2.0/24", ["Gateway:TrustedProxies:1"] = "192.0.2.0/24" });
        using var pretending = careful.CreateFrom("198.51.100.7");
        (await pretending.GetStringAsync("/api/accounts/address", Token)).ShouldNotContain("198.51.100.7");
    }

    [Fact]
    public async Task A_large_copy_of_people_is_stopped_for_every_phone_of_that_person()
    {
        using var gateway = Start((PeopleLimit, "20"));
        await WaitForSettingAsync(gateway, PeopleLimit, "20");
        using var thief = gateway.CreateFrom(token: _service.CreateToken(_session, account: _session));
        using var again = gateway.CreateFrom(token: _service.CreateToken($"{_session}-two", account: _session));
        using var other = gateway.CreateFrom(token: _service.CreateToken($"{_session}-other"));

        using var allowed = await thief.GetAsync("/api/accounts/people/20", Token);
        allowed.StatusCode.ShouldBe(HttpStatusCode.OK);
        allowed.Headers.Contains(ResultResponses.PeopleHeader).ShouldBeFalse();
        (await thief.GetAsync(Hello, Token)).StatusCode.ShouldBe(HttpStatusCode.OK);

        using var stopped = await thief.GetAsync("/api/accounts/people/1", Token);
        stopped.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        var error = await stopped.ReadErrorAsync();
        (error.Code, error.Details["minutes"].ToString()).ShouldBe((RequestErrorCodes.TooManyPeople, "60"));

        (await again.GetAsync("/api/accounts/people/1", Token)).StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        (await again.GetAsync(Hello, Token)).StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        _service.PeopleSent.ShouldBe(21);
        (await other.GetAsync("/api/accounts/people/20", Token)).StatusCode.ShouldBe(HttpStatusCode.OK);

        gateway.Clock.Move(TimeSpan.FromHours(1));
        (await thief.GetAsync("/api/accounts/people/1", Token)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task One_stopped_copy_is_counted_once_for_the_alert()
    {
        using var gateway = Start((PeopleLimit, "20"));
        await WaitForSettingAsync(gateway, PeopleLimit, "20");
        using var counted = new MetricCollector<long>(
            gateway.Services.GetRequiredService<IMeterFactory>(), "Platform.Gateway", "platform.people_copies_stopped");
        using var thief = gateway.CreateFrom(token: _service.CreateToken(_session));
        counted.RecordObservableInstruments();
        counted.LastMeasurement!.Value.ShouldBe(0);

        for (var request = 0; request < 4; request++)
        {
            await thief.GetAsync("/api/accounts/people/15", Token);
        }

        counted.RecordObservableInstruments();
        counted.LastMeasurement!.Value.ShouldBe(1);
    }

    [Fact]
    public async Task Guests_without_a_name_are_not_counted_as_readers()
    {
        using var gateway = Start((PeopleLimit, "20"));
        await WaitForSettingAsync(gateway, PeopleLimit, "20");
        using var guest = gateway.CreateFrom();
        using var response = await guest.GetAsync("/api/accounts/people/30", Token);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Headers.Contains(ResultResponses.PeopleHeader).ShouldBeFalse();
    }

    [Theory]
    [InlineData("203.0.113.9", "203.0.113.9")]
    [InlineData("::ffff:203.0.113.9", "203.0.113.9")]
    [InlineData("2001:db8:1:2:3:4:5:6", "20010db800010002")]
    [InlineData("2001:db8:1:2:ffff::1", "20010db800010002")]
    [InlineData(null, "")]
    public void One_home_counts_as_one_address(string? address, string expected) =>
        RequestLimit.ReadAddress(address is null ? null : IPAddress.Parse(address)).ShouldBe(expected);

    [Fact]
    public async Task Counts_start_again_in_each_period()
    {
        var counter = new MemoryCounter();
        var length = TimeSpan.FromSeconds(1);

        (await counter.CountAsync(1, length, "a")).ShouldBe(1);
        (await counter.CountAsync(1, length, "a")).ShouldBe(2);
        (await counter.CountAsync(1, length, "b")).ShouldBe(1);
        (await counter.CountAsync(2, length, "a")).ShouldBe(1);
        (await counter.CountAsync(2, length, "a", 5)).ShouldBe(6);
        (await counter.CountAsync(9, length * 2, "a")).ShouldBe(1);
        (await counter.CountAsync(2, length, "a", 0)).ShouldBe(6);
    }

    [Fact]
    public void Wrong_options_stop_the_start()
    {
        Should.Throw<OptionsValidationException>(() => new GatewayApp(
            _service, redis.Connection, new() { ["Gateway:TrustedProxies:0"] = "home" }));
        Should.Throw<InvalidOperationException>(() => new GatewayApp(
            _service, redis.Connection, new() { ["services:accounts:http:0"] = string.Empty }));
    }

    private static async Task<HttpStatusCode[]> SendAsync(HttpClient client, int count)
    {
        var statuses = new HttpStatusCode[count];

        for (var index = 0; index < count; index++)
        {
            using var response = await client.GetAsync(Hello, Token);
            statuses[index] = response.StatusCode;
        }

        return statuses;
    }

    private static async Task<string> ReadSettingAsync(GatewayApp gateway, string key) =>
        (await ((ISettings)gateway.Services.GetService(typeof(ISettings))!).ReadAsync(Token)).Text(key);

    private static async Task WaitForSettingAsync(GatewayApp gateway, string key, string value) =>
        (await Eventually.IsTrueAsync(async () => await ReadSettingAsync(gateway, key) == value, Token)).ShouldBeTrue();

    private GatewayApp Start(params (string Key, string Value)[] settings)
    {
        foreach (var (key, value) in settings)
        {
            _service.Settings[key] = value;
        }

        return new GatewayApp(_service, redis.Connection);
    }
}
