using System.Buffers.Text;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Platform.Deploy.Checks;

public sealed class SecurityChecks(DeployedPlatform platform)
{
    private const int Readers = 40;
    private static readonly TimeSpan _loadTime = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan _slowest = TimeSpan.FromSeconds(1);

    private static readonly string[] _services =
        [Services.Accounts, Services.Live, Services.Evidence, Services.Support, Services.Identity, Services.Rides, Services.Tracking, Services.Payments, Services.Talk, "gateway", "vision"];

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public static TheoryData<string> TeamPages { get; } =
    [
        "admin/staff",
        "admin/roles",
        "admin/settings",
        "admin/audit",
        "admin/recoveries",
        PlatformClient.InLive("admin/dangers"),
        PlatformClient.InLive("admin/corrections"),
        PlatformClient.InLive("admin/ride-speeds"),
        PlatformClient.InLive("admin/ride-weeks"),
        PlatformClient.InLive("admin/road-letters"),
        PlatformClient.InEvidence("admin/riders"),
        PlatformClient.InEvidence("admin/sudden-places"),
        PlatformClient.InEvidence("admin/training/guide"),
        PlatformClient.InEvidence("admin/training/sets"),
        PlatformClient.InSupport("admin/alerts"),
        PlatformClient.InSupport("admin/office-visits"),
        PlatformClient.InSupport("admin/offices"),
        PlatformClient.InSupport("admin/tickets"),
        PlatformClient.InIdentity("admin/papers"),
        PlatformClient.InIdentity("admin/work-photos"),
        PlatformClient.InIdentity("admin/riders"),
        PlatformClient.InRides("admin/ride-areas"),
        PlatformClient.InRides("admin/ride-checks"),
        PlatformClient.InRides("admin/fines"),
        PlatformClient.InRides("admin/ratings"),
        PlatformClient.InRides("admin/ride-cancels"),
        PlatformClient.InRides("admin/ride-pauses"),
        PlatformClient.InRides("admin/ride-notices"),
        PlatformClient.InRides("admin/ride-prices"),
    ];

    [Theory]
    [MemberData(nameof(TeamPages))]
    public async Task A_page_of_the_team_opens_for_no_guest_no_user_and_no_invented_token(string page)
    {
        using var guest = platform.People.Open();
        var owner = await platform.OpenOwnerAsync();
        var person = await platform.People.SignUpAsync(PlatformClient.NewNumber(), "Karim");
        var token = await ReadTokenAsync(person);

        (await guest.GetAsync(page, Token)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await person.GetAsync(page, Token)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        foreach (var forged in Forge(token, owner.Account))
        {
            (await AskAsync(guest, page, forged)).ShouldBe(HttpStatusCode.Unauthorized);
        }
    }

    public static TheoryData<string> HiddenFromOutside { get; } =
    [
        PlatformClient.InTracking("inside/riders-nearby"),
        PlatformClient.InRides("inside/anything"),
        PlatformClient.InLive("health"),
        PlatformClient.InTracking("version"),
        PlatformClient.InEvidence(".well-known/openid-configuration"),
    ];

    [Theory]
    [MemberData(nameof(HiddenFromOutside))]
    public async Task A_hidden_path_is_never_reached_through_the_gateway(string path)
    {
        using var guest = platform.People.Open();

        using var got = await guest.GetAsync(path, Token);
        got.StatusCode.ShouldBe(HttpStatusCode.NotFound);

        using var sent = await guest.PostAsync(path, JsonContent.Create(new { }), Token);
        sent.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task An_invented_token_never_opens_an_account_and_the_real_one_does()
    {
        using var guest = platform.People.Open();
        var owner = await platform.OpenOwnerAsync();
        var person = await platform.People.SignUpAsync(PlatformClient.NewNumber(), "Karim");
        var token = await ReadTokenAsync(person);

        (await AskAsync(guest, "account", token)).ShouldBe(HttpStatusCode.OK);

        foreach (var forged in Forge(token, owner.Account))
        {
            (await AskAsync(guest, "account", forged)).ShouldBe(HttpStatusCode.Unauthorized);
        }
    }

    [Fact]
    public async Task What_one_person_keeps_is_not_found_by_another()
    {
        await platform.OpenOwnerAsync();
        var person = await platform.People.SignUpAsync(PlatformClient.NewNumber(), "Salma");
        var thief = await platform.People.SignUpAsync(PlatformClient.NewNumber(), "Rana");
        await PlatformClient.StateAgeAsync(person);
        await PlatformClient.StateAgeAsync(thief);
        var upload = await PlatformClient.UploadAsync(person, RandomNumberGenerator.GetBytes(100));
        var path = PlatformClient.InEvidence($"uploads/{upload}");

        (await person.GetAsync(path, Token)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await thief.GetAsync(path, Token)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await thief.DeleteAsync(path, Token)).IsSuccessStatusCode.ShouldBeFalse();
        (await person.GetAsync(path, Token)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Text_that_no_database_can_keep_is_refused_and_raises_no_alarm()
    {
        using var guest = platform.People.Open();
        var phone = new { installId = Guid.NewGuid(), secret = "a\0b", system = "Android", appVersion = "1.0.0" };

        using var written = await guest.PostAsJsonAsync("phones", phone, Token);
        using var asked = await guest.GetAsync(PlatformClient.InLive("hole-map/cells?keys=a%00b"), Token);

        written.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        asked.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await asked.Content.ReadAsStringAsync(Token)).ShouldContain("malformed");
    }

    [Fact]
    public async Task Private_answers_are_not_kept_and_the_server_does_not_name_itself()
    {
        await platform.OpenOwnerAsync();
        var person = await platform.People.SignUpAsync(PlatformClient.NewNumber(), "Karim");

        using var answer = await person.GetAsync("account", Token);

        answer.Headers.CacheControl!.NoStore.ShouldBeTrue();
        answer.Headers.GetValues("X-Content-Type-Options").ShouldBe(["nosniff"]);
        answer.Headers.Server.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(Services.Accounts, Services.Live)]
    [InlineData(Services.Live, Services.Accounts)]
    [InlineData(Services.Evidence, Services.Support)]
    [InlineData(Services.Support, Services.Evidence)]
    [InlineData(Services.Identity, Services.Accounts)]
    [InlineData(Services.Support, Services.Identity)]
    [InlineData(Services.Rides, Services.Identity)]
    [InlineData(Services.Identity, Services.Payments)]
    [InlineData(Services.Payments, Services.Identity)]
    [InlineData(Services.Live, "platform")]
    [InlineData(Services.Live, "postgres")]
    public async Task A_service_opens_only_its_own_database(string service, string other)
    {
        (await QueryAsync(service, service, "select 1")).ExitCode.ShouldBe(0);

        var refused = await QueryAsync(service, other, "select 1");

        refused.ExitCode.ShouldNotBe(0);
        refused.Problems.ShouldContain("permission denied for database");
    }

    [Theory]
    [InlineData("select pg_read_file('/etc/passwd')")]
    [InlineData("copy (select 1) to program 'id'")]
    [InlineData("create role other")]
    [InlineData("create database other")]
    [InlineData("alter role live superuser")]
    public async Task A_service_has_no_right_over_the_database_server(string statement)
    {
        var refused = await QueryAsync(Services.Live, Services.Live, statement);

        refused.ExitCode.ShouldNotBe(0);
        refused.Problems.ShouldContain("permission denied");
    }

    [Theory]
    [InlineData("database", 5432)]
    [InlineData("redis", 6379)]
    [InlineData("places", 6379)]
    [InlineData("accounts", 8080)]
    [InlineData("alerts", 9093)]
    [InlineData("1.1.1.1", 443)]
    public async Task The_service_that_opens_pictures_reaches_nothing_it_does_not_need(string host, int port)
    {
        (await ReachAsync("kafka", 9092)).ExitCode.ShouldBe(0);
        (await ReachAsync(host, port)).ExitCode.ShouldNotBe(0);
    }

    [Fact]
    public async Task Every_program_runs_without_the_rights_of_the_computer()
    {
        var containers = (await platform.ComposeAsync("ps", "--quiet")).Split('\n', StringSplitOptions.RemoveEmptyEntries);
        var described = JsonElement.Parse(await Shell.RunAsync("docker", ["inspect", .. containers]));
        containers.Length.ShouldBeGreaterThan(_services.Length);

        foreach (var container in described.EnumerateArray())
        {
            var name = container.GetProperty("Name").GetString();
            var host = container.GetProperty("HostConfig");
            host.GetProperty("Privileged").GetBoolean().ShouldBeFalse(name);
            host.GetProperty("CapDrop").EnumerateArray().Select(right => right.GetString()).ShouldBe(["ALL"], name);
            host.GetProperty("SecurityOpt").EnumerateArray().Select(option => option.GetString()).ShouldContain("no-new-privileges:true", name);
            host.GetProperty("PidsLimit").GetInt64().ShouldBeGreaterThan(0, name);
        }
    }

    [Fact]
    public async Task Secrets_never_reach_the_logs()
    {
        await platform.OpenOwnerAsync();
        await platform.People.SignUpAsync(PlatformClient.NewNumber(), "Karim");
        var logs = await platform.ComposeAsync(["logs", "--no-color", .. _services]);

        foreach (var secret in platform.ReadSecrets())
        {
            logs.Contains(secret.Value, StringComparison.Ordinal).ShouldBeFalse(secret.Key);
        }
    }

    [Fact]
    public async Task Many_readers_at_once_get_every_answer_in_time()
    {
        await platform.OpenOwnerAsync();
        var times = new ConcurrentBag<TimeSpan>();
        var failures = new ConcurrentBag<HttpStatusCode>();
        var started = Stopwatch.StartNew();
        string[] pages = ["settings", PlatformClient.InLive("hole-map"), PlatformClient.InLive("danger-types")];

        await Task.WhenAll(Enumerable.Range(0, Readers).Select(async reader =>
        {
            using var guest = platform.People.Open();

            for (var turn = reader; started.Elapsed < _loadTime; turn++)
            {
                var watch = Stopwatch.StartNew();
                using var answer = await guest.GetAsync(pages[turn % pages.Length], Token);
                await answer.Content.ReadAsByteArrayAsync(Token);
                times.Add(watch.Elapsed);

                if (!answer.IsSuccessStatusCode)
                {
                    failures.Add(answer.StatusCode);
                }
            }
        }));

        failures.ShouldBeEmpty();
        var usual = times.Order().ElementAt(times.Count * 95 / 100);
        TestContext.Current.TestOutputHelper?.WriteLine(
            "{0} answers a second, 95 of 100 within {1} ms", times.Count / _loadTime.TotalSeconds, usual.TotalMilliseconds);
        usual.ShouldBeLessThan(_slowest);
    }

    private static async Task<string> ReadTokenAsync(HttpClient person)
    {
        using var answer = await person.GetAsync("account", Token);
        return answer.RequestMessage!.Headers.Authorization!.Parameter!;
    }

    private static async Task<HttpStatusCode> AskAsync(HttpClient guest, string page, string token)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, page);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var answer = await guest.SendAsync(request, Token);
        return answer.StatusCode;
    }

    private static IEnumerable<string> Forge(string token, Guid other)
    {
        var parts = token.Split('.');
        var head = JsonNode.Parse(Base64Url.DecodeFromChars(parts[0]))!.AsObject();
        var body = JsonNode.Parse(Base64Url.DecodeFromChars(parts[1]))!.AsObject();
        body["sub"] = other.ToString();
        var changed = Write(body);
        yield return $"{parts[0]}.{changed}.{parts[2]}";

        head["alg"] = "none";
        yield return $"{Write(head)}.{changed}.";

        head["alg"] = "HS256";
        var signed = $"{Write(head)}.{changed}";
        yield return $"{signed}.{Base64Url.EncodeToString(HMACSHA256.HashData(Encoding.UTF8.GetBytes(parts[0]), Encoding.UTF8.GetBytes(signed)))}";

        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        head["alg"] = "ES256";
        var own = $"{Write(head)}.{changed}";
        yield return $"{own}.{Base64Url.EncodeToString(key.SignData(Encoding.UTF8.GetBytes(own), HashAlgorithmName.SHA256))}";
    }

    private static string Write(JsonObject part) => Base64Url.EncodeToString(Encoding.UTF8.GetBytes(part.ToJsonString()));

    private Task<Finished> QueryAsync(string service, string database, string statement) => platform.TryComposeAsync(
        "exec",
        "--no-TTY",
        "--env",
        $"PGPASSWORD={platform.ReadSecret($"{service.ToUpperInvariant()}_DATABASE_PASSWORD")}",
        "database",
        "psql",
        "--host",
        "database",
        "--username",
        service,
        "--dbname",
        database,
        "--command",
        statement);

    private Task<Finished> ReachAsync(string host, int port) => platform.TryComposeAsync(
        "exec",
        "--no-TTY",
        "vision",
        "python",
        "-c",
        $"import socket; socket.create_connection(('{host}', {port}), 3).close()");
}
