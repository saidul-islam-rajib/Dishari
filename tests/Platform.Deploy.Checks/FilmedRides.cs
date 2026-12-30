using System.Buffers.Binary;
using System.Net;
using System.Security.Cryptography;
using System.Text.Json;
using Platform.Dangers;
using Platform.Testing;

namespace Platform.Deploy.Checks;

internal sealed record FilmedRide(Guid Video, Place Start, int Speed, int FilmMs)
{
    public IReadOnlyList<object> Bumps { get; init; } = [];
}

internal static class FilmedRides
{
    private const int RideSeconds = 60;
    private const string Checked = "Checked";

    private static readonly TimeSpan _limit = TimeSpan.FromMinutes(1);
    private static readonly string _index = PlatformClient.InLive("hole-map");

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public static Place North(this Place place, double metres) =>
        place with { Latitude = place.Latitude + (metres / Place.MetresPerDegree) };

    public static Task<byte[]> ReadSampleAsync(params string[] path) =>
        File.ReadAllBytesAsync(Path.Combine([DeployedPlatform.Root, "tests", .. path]), Token);

    public static async Task<HttpClient> InviteCollectorAsync(this DeployedPlatform platform, StaffPerson owner)
    {
        var collector = await platform.People.InviteAsync(owner, "Collector");
        await PlatformClient.GiveAsync(owner, await PlatformClient.AddRoleAsync(owner, $"Collector {Guid.NewGuid()}", "rides.record"), collector);
        await PlatformClient.StateAgeAsync(collector.Client);
        (await Eventually.IsTrueAsync(
            () => OpensAsync(collector.Client, PlatformClient.InEvidence("rides")), Token, _limit)).ShouldBeTrue();
        return collector.Client;
    }

    public static async Task<Guid> FilmAsync(HttpClient staff, byte[] film)
    {
        var video = await PlatformClient.UploadAsync(staff, [.. film, .. EmptyBox()], "video/mp4");
        await WaitForCheckAsync(staff, video, _limit);
        return video;
    }

    public static Task SendAsync(HttpClient staff, FilmedRide ride)
    {
        var startedAt = DateTimeOffset.UtcNow.AddMinutes(-5);
        return PlatformClient.SendAsync(staff, HttpMethod.Post, PlatformClient.InEvidence("rides"), new
        {
            id = Guid.CreateVersion7(),
            startedAt,
            endedAt = startedAt.AddSeconds(RideSeconds),
            parts = new[] { new { uploadId = ride.Video, startedMs = 0, endedMs = ride.FilmMs } },
            points = Enumerable.Range(0, RideSeconds).Select(second => new
            {
                atMs = second * 1000,
                latitude = ride.Start.North(second * ride.Speed).Latitude,
                longitude = ride.Start.Longitude,
                accuracyMetres = 4,
                speed = ride.Speed,
                direction = 0,
                pretended = false,
            }),
            bumps = ride.Bumps,
        });
    }

    public static async Task WaitForCheckAsync(HttpClient person, Guid upload, TimeSpan limit)
    {
        string? state = null;
        (await Eventually.IsTrueAsync(
            async () => (state = await PlatformClient.ReadStateAsync(person, upload)) == Checked, Token, limit)).ShouldBeTrue($"{state}");
    }

    public static async Task<bool> OpensAsync(HttpClient client, string path)
    {
        using var answer = await client.GetAsync(path, Token);
        return answer.StatusCode == HttpStatusCode.OK;
    }

    public static async Task<Guid> FindReportAsync(HttpClient staff) =>
        (await ReadReportsAsync(staff)).Select(report => report.GetProperty("id").GetGuid()).FirstOrDefault();

    public static async Task<JsonElement[]> ReadReportsAsync(HttpClient staff) =>
        [.. (await PlatformClient.SendAsync(staff, HttpMethod.Get, PlatformClient.InEvidence("reports")))
            .GetProperty("items").EnumerateArray()];

    public static async Task TakeAsync(HttpClient staff, Guid report)
    {
        var turn = await PlatformClient.SendAsync(staff, HttpMethod.Post, PlatformClient.InEvidence("admin/reviews/take"), new { });
        turn.GetProperty("item").GetProperty("report").GetProperty("id").GetGuid().ShouldBe(report);
    }

    public static Task ApproveAsync(HttpClient staff, Guid report, Place place) =>
        PlatformClient.SendAsync(staff, HttpMethod.Post, PlatformClient.InEvidence("admin/reviews/decide"), new
        {
            id = report,
            kind = "Approve",
            hole = new
            {
                type = "pothole",
                place = new { latitude = place.Latitude, longitude = place.Longitude },
                direction = 0,
                size = new { depthCm = 9, sharpEdge = false },
            },
        });

    public static async Task<HashSet<Guid>> ReadHolesAsync(HttpClient phone)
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

    private static byte[] EmptyBox()
    {
        var content = RandomNumberGenerator.GetBytes(16);
        var box = new byte[8 + content.Length];
        BinaryPrimitives.WriteInt32BigEndian(box, box.Length);
        "free"u8.CopyTo(box.AsSpan(4));
        content.CopyTo(box, 8);
        return box;
    }

    private static IEnumerable<Guid> ReadIds(JsonElement cell) =>
        cell.GetProperty("dangers").EnumerateArray().Select(danger => danger.GetProperty("id").GetGuid());
}
