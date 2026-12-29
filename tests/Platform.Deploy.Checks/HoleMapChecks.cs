using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Text.Json;
using Platform.Testing;

namespace Platform.Deploy.Checks;

public sealed class HoleMapChecks(DeployedPlatform platform)
{
    private const int Holes = 200;
    private const int Phones = 500;
    private const int CellsAtOnce = 50;
    private const double SouthLatitude = 23.72;
    private const double Longitude = 90.41;
    private const double Apart = 0.0005;
    private static readonly TimeSpan _slowest = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan _shared = TimeSpan.FromSeconds(30);
    private static readonly string _index = PlatformClient.InLive("hole-map");
    private static readonly string _dangers = PlatformClient.InLive("admin/dangers");
    private static readonly string[] _mapperRights = ["dangers.view", "dangers.change"];

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_right_that_is_taken_and_a_closed_session_stop_in_the_live_service_too()
    {
        var owner = await platform.OpenOwnerAsync();
        var mapper = await platform.People.InviteAsync(owner, "Mapper");
        (await mapper.Client.GetAsync(_dangers, Token)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        var role = await PlatformClient.AddRoleAsync(owner, "Mapper", _mapperRights);

        await PlatformClient.GiveAsync(owner, role, mapper);
        await WaitForAsync(mapper, HttpStatusCode.OK);
        await PlatformClient.AddHoleAsync(mapper.Client, SouthLatitude, Longitude);

        await PlatformClient.SendAsync(
            owner.Client,
            HttpMethod.Post,
            "admin/roles/take",
            new { roleId = role, accountId = mapper.Account, reason = "Check" });
        await WaitForAsync(mapper, HttpStatusCode.Forbidden);

        await PlatformClient.SendAsync(mapper.Client, HttpMethod.Post, "sessions/sign-out-everywhere", new { });
        await WaitForAsync(mapper, HttpStatusCode.Unauthorized);

        using var guest = platform.People.Open();
        (await guest.GetAsync(_dangers, Token)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Many_phones_read_the_map_at_once_and_accounts_work_while_live_is_off()
    {
        var owner = await platform.OpenOwnerAsync();
        await PlatformClient.AllowManyAsync(owner);
        var added = await AddHolesAsync(owner);
        using var guest = platform.People.Open();
        (await Eventually.IsTrueAsync(
            async () => added.IsSubsetOf(await ReadHolesAsync(guest)), Token, _shared)).ShouldBeTrue();

        await ReadTogetherAsync(added);

        await platform.ComposeAsync("stop", "--timeout", "5", Services.Live);

        try
        {
            (await guest.GetAsync(_index, Token)).IsSuccessStatusCode.ShouldBeFalse();
            (await PlatformClient.SendAsync(owner.Client, HttpMethod.Get, "account")).GetProperty("name").GetString().ShouldBe("Owner");
            await platform.People.SignUpAsync(PlatformClient.NewNumber(), "Nadia");
        }
        finally
        {
            await platform.ComposeAsync("start", Services.Live);
        }

        (await Eventually.IsTrueAsync(
            async () => (await guest.GetAsync(_index, Token)).IsSuccessStatusCode, Token)).ShouldBeTrue();
        added.IsSubsetOf(await ReadHolesAsync(guest)).ShouldBeTrue();
    }

    private static async Task<HashSet<Guid>> AddHolesAsync(StaffPerson owner)
    {
        var added = new ConcurrentBag<Guid>();
        await Parallel.ForEachAsync(
            Enumerable.Range(1, Holes),
            new ParallelOptions { MaxDegreeOfParallelism = 8, CancellationToken = Token },
            async (number, _) => added.Add(
                await PlatformClient.AddHoleAsync(owner.Client, SouthLatitude + (number * Apart), Longitude)));
        return [.. added];
    }

    private static async Task<HashSet<Guid>> ReadHolesAsync(HttpClient phone)
    {
        var index = await PlatformClient.SendAsync(phone, HttpMethod.Get, _index);
        var keys = index.GetProperty("cells").EnumerateArray().Select(cell => cell.GetProperty("key").GetString());
        HashSet<Guid> found = [];

        foreach (var some in keys.Chunk(CellsAtOnce))
        {
            var cells = await PlatformClient.SendAsync(phone, HttpMethod.Get, $"{_index}/cells?keys={string.Join(',', some)}");
            found.UnionWith(cells.EnumerateArray().SelectMany(ReadIds));
        }

        return found;
    }

    private static IEnumerable<Guid> ReadIds(JsonElement cell) =>
        cell.GetProperty("dangers").EnumerateArray().Select(danger => danger.GetProperty("id").GetGuid());

    private async Task ReadTogetherAsync(HashSet<Guid> expected)
    {
        var times = new ConcurrentBag<TimeSpan>();
        await Task.WhenAll(Enumerable.Range(0, Phones).Select(async _ =>
        {
            using var phone = platform.People.Open();
            var watch = Stopwatch.StartNew();
            expected.IsSubsetOf(await ReadHolesAsync(phone)).ShouldBeTrue();
            times.Add(watch.Elapsed);
            using var first = await phone.GetAsync(_index, Token);
            using var again = new HttpRequestMessage(HttpMethod.Get, _index);
            again.Headers.IfNoneMatch.Add(first.Headers.ETag.ShouldNotBeNull());
            using var answer = await phone.SendAsync(again, Token);
            answer.StatusCode.ShouldBe(HttpStatusCode.NotModified);
        }));
        var usual = times.Order().ElementAt(times.Count * 95 / 100);
        TestContext.Current.TestOutputHelper?.WriteLine("95 of 100 phones had the map within {0} ms", usual.TotalMilliseconds);
        usual.ShouldBeLessThan(_slowest);
    }

    private static async Task WaitForAsync(StaffPerson person, HttpStatusCode expected) =>
        (await Eventually.IsTrueAsync(
            async () => (await person.Client.GetAsync(_dangers, Token)).StatusCode == expected,
            Token,
            _shared)).ShouldBeTrue($"{expected}");
}
