using System.Diagnostics;
using System.Net;
using System.Security.Cryptography;
using System.Text.Json;
using Platform.Testing;

namespace Platform.Deploy.Checks;

public sealed class EvidenceChecks(DeployedPlatform platform)
{
    private const int Riders = 20;
    private const int PicturesEach = 5;
    private const int Reads = 100;
    private const int RideSeconds = 60;
    private const int FilmMs = 8000;
    private const double Latitude = 23.76;
    private const double Longitude = 90.39;
    private const double DegreesASecond = 10 / 111_195.0;
    private const string Checked = "Checked";

    private static readonly TimeSpan _limit = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan _floodLimit = TimeSpan.FromMinutes(6);
    private static readonly TimeSpan _slowest = TimeSpan.FromSeconds(1);
    private static readonly string[] _waiting = ["Open", "Received"];
    private static readonly string _index = PlatformClient.InLive("hole-map");

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_picture_sent_from_a_phone_is_checked()
    {
        var person = await SignUpAsync("Rafi");

        var upload = await PlatformClient.UploadAsync(person, await ReadPictureAsync());

        await WaitForCheckAsync(person, upload, _limit);
    }

    [Fact]
    public async Task A_filmed_hole_reaches_the_map_only_after_a_person_approved_it()
    {
        var owner = await platform.OpenOwnerAsync();
        var collector = await platform.People.InviteAsync(owner, "Collector");
        await PlatformClient.GiveAsync(owner, await PlatformClient.AddRoleAsync(owner, "Collector", "rides.record"), collector);
        await PlatformClient.StateAgeAsync(collector.Client);
        var staff = collector.Client;
        (await Eventually.IsTrueAsync(() => OpensAsync(staff, PlatformClient.InEvidence("rides")), Token, _limit)).ShouldBeTrue();
        var video = await PlatformClient.UploadAsync(staff, await ReadSampleAsync("videos", "road.mp4"), "video/mp4");
        await WaitForCheckAsync(staff, video, _limit);
        var startedAt = DateTimeOffset.UtcNow.AddMinutes(-5);
        await PlatformClient.SendAsync(staff, HttpMethod.Post, PlatformClient.InEvidence("rides"), new
        {
            id = Guid.CreateVersion7(),
            startedAt,
            endedAt = startedAt.AddSeconds(RideSeconds),
            parts = new[] { new { uploadId = video, startedMs = 0, endedMs = FilmMs } },
            points = Enumerable.Range(0, RideSeconds).Select(second => new
            {
                atMs = second * 1000,
                latitude = Latitude + (second * DegreesASecond),
                longitude = Longitude,
                accuracyMetres = 4,
                speed = 10,
                direction = 0,
                pretended = false,
            }),
            bumps = new[] { new { atMs = 6000, speed = 10, strength = 9.5, startsDown = true, shape = new[] { 0.1, -8.2, 9.5 } } },
        });

        var report = Guid.Empty;
        (await Eventually.IsTrueAsync(async () => (report = await FindReportAsync(staff)) != Guid.Empty, Token, _limit)).ShouldBeTrue();
        using var guest = platform.People.Open();
        (await ReadHolesAsync(guest)).ShouldNotContain(report);

        await TakeAsync(owner.Client, report);
        await PlatformClient.SendAsync(owner.Client, HttpMethod.Post, PlatformClient.InEvidence("admin/reviews/decide"), new
        {
            id = report,
            kind = "Approve",
            hole = new
            {
                type = "pothole",
                place = new { latitude = Latitude + (6 * DegreesASecond), longitude = Longitude },
                direction = 0,
                size = new { depthCm = 9, sharpEdge = false },
            },
        });

        (await Eventually.IsTrueAsync(
            async () => (await ReadHolesAsync(guest)).Contains(report), Token, _limit)).ShouldBeTrue();
    }

    [Fact]
    public async Task Nobody_opens_a_file_before_its_check_or_after_a_refusal()
    {
        var owner = await platform.OpenOwnerAsync();
        var person = await SignUpAsync("Nadia");
        using var guest = platform.People.Open();
        var broken = await PlatformClient.UploadAsync(person, RandomNumberGenerator.GetBytes(5000));
        var good = await PlatformClient.UploadAsync(person, await ReadPictureAsync());

        foreach (var upload in new[] { broken, good })
        {
            var own = PlatformClient.InEvidence($"uploads/{upload}/file");
            var ofTeam = PlatformClient.InEvidence($"admin/uploads/{upload}/file");
            string? state;

            do
            {
                var isOpen = await OpensAsync(person, own) || await OpensAsync(owner.Client, ofTeam);
                state = await PlatformClient.ReadStateAsync(person, upload);
                (isOpen && state != Checked).ShouldBeFalse($"{state}");
                (await guest.GetAsync(own, Token)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
                (await guest.GetAsync(ofTeam, Token)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
                (await person.GetAsync(ofTeam, Token)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
                await Task.Delay(TimeSpan.FromMilliseconds(200), Token);
            }
            while (_waiting.Contains(state));

            var isChecked = upload == good;
            (state == Checked, await OpensAsync(person, own), await OpensAsync(owner.Client, ofTeam))
                .ShouldBe((isChecked, isChecked, isChecked));
        }
    }

    [Fact]
    public async Task A_flood_of_pictures_does_not_slow_the_hole_map()
    {
        await PlatformClient.AllowManyAsync(await platform.OpenOwnerAsync());
        var riders = new List<HttpClient>();

        for (var rider = 0; rider < Riders; rider++)
        {
            riders.Add(await SignUpAsync($"Rider {rider}"));
        }

        var flood = Task.WhenAll(riders.Select(async rider =>
        {
            var sent = new List<Guid>();

            for (var count = 0; count < PicturesEach; count++)
            {
                sent.Add(await PlatformClient.UploadAsync(rider, await ReadPictureAsync()));
            }

            return (Rider: rider, Sent: sent);
        }));
        var times = new List<TimeSpan>();
        using var phone = platform.People.Open();

        while (times.Count < Reads || !flood.IsCompleted)
        {
            var watch = Stopwatch.StartNew();
            await ReadHolesAsync(phone);
            times.Add(watch.Elapsed);
        }

        var usual = times.Order().ElementAt(times.Count * 95 / 100);
        TestContext.Current.TestOutputHelper?.WriteLine("95 of 100 reads took under {0} ms", usual.TotalMilliseconds);
        usual.ShouldBeLessThan(_slowest);

        foreach (var (rider, sent) in await flood)
        {
            foreach (var upload in sent)
            {
                await WaitForCheckAsync(rider, upload, _floodLimit);
            }
        }
    }

    private async Task<HttpClient> SignUpAsync(string name)
    {
        var person = await platform.People.SignUpAsync(PlatformClient.NewNumber(), name);
        await PlatformClient.StateAgeAsync(person);
        return person;
    }

    private static async Task<byte[]> ReadPictureAsync() =>
        [.. await ReadSampleAsync("pictures", "road.jpg"), .. RandomNumberGenerator.GetBytes(16)];

    private static Task<byte[]> ReadSampleAsync(params string[] path) =>
        File.ReadAllBytesAsync(Path.Combine([DeployedPlatform.Root, "tests", .. path]), Token);

    private static async Task WaitForCheckAsync(HttpClient person, Guid upload, TimeSpan limit)
    {
        string? state = null;
        (await Eventually.IsTrueAsync(
            async () => (state = await PlatformClient.ReadStateAsync(person, upload)) == Checked, Token, limit)).ShouldBeTrue($"{state}");
    }

    private static async Task<bool> OpensAsync(HttpClient client, string path)
    {
        using var answer = await client.GetAsync(path, Token);
        return answer.IsSuccessStatusCode;
    }

    private static async Task<Guid> FindReportAsync(HttpClient staff) =>
        (await PlatformClient.SendAsync(staff, HttpMethod.Get, PlatformClient.InEvidence("reports")))
            .GetProperty("items").EnumerateArray()
            .Select(report => report.GetProperty("id").GetGuid())
            .FirstOrDefault();

    private static async Task TakeAsync(HttpClient staff, Guid report)
    {
        var turn = await PlatformClient.SendAsync(staff, HttpMethod.Post, PlatformClient.InEvidence("admin/reviews/take"), new { });
        turn.GetProperty("item").GetProperty("report").GetProperty("id").GetGuid().ShouldBe(report);
    }

    private static async Task<HashSet<Guid>> ReadHolesAsync(HttpClient phone)
    {
        var index = await PlatformClient.SendAsync(phone, HttpMethod.Get, _index);
        var keys = index.GetProperty("cells").EnumerateArray().Select(cell => cell.GetProperty("key").GetString()).ToArray();

        if (keys.Length == 0)
        {
            return [];
        }

        var cells = await PlatformClient.SendAsync(phone, HttpMethod.Get, $"{_index}/cells?keys={string.Join(',', keys)}");
        return [.. cells.EnumerateArray().SelectMany(ReadIds)];
    }

    private static IEnumerable<Guid> ReadIds(JsonElement cell) =>
        cell.GetProperty("dangers").EnumerateArray().Select(danger => danger.GetProperty("id").GetGuid());
}
