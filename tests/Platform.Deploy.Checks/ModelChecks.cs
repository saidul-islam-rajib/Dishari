using System.Net.Http.Headers;
using System.Text.Json;
using Platform.Dangers;
using Platform.Testing;

namespace Platform.Deploy.Checks;

public sealed class ModelChecks(DeployedPlatform platform)
{
    private const string Folder = "models";
    private const string SecondMarks = "training.second_marks_percent";
    private const int Speed = 5;
    private const int FilmMs = 8000;
    private const int HoleAlong = 25;

    private static readonly TimeSpan _limit = TimeSpan.FromMinutes(2);
    private static readonly Place _start = new(23.79, 90.37);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_drawn_hole_goes_from_the_film_to_the_map()
    {
        var owner = await platform.OpenOwnerAsync();
        var film = await FilmedRides.ReadSampleAsync(Folder, "drawn-ride.mp4");
        var first = await platform.InviteCollectorAsync(owner);
        await FilmedRides.SendAsync(first, new FilmedRide(await FilmedRides.FilmAsync(first, film), _start, Speed, FilmMs));
        await MakeSetAsync(owner.Client);
        (await FilmedRides.ReadReportsAsync(first)).ShouldBeEmpty();

        await BringInAsync(owner.Client, "drawn-model.zip");
        await PutLiveAsync(owner.Client, 1, null);
        await BringInAsync(owner.Client, "drawn-model-next.zip");
        await PutLiveAsync(owner.Client, 2, 1);
        await SendAsync(owner.Client, "admin/models/return", new { instead = 2, reason = "Check" });

        var second = await platform.InviteCollectorAsync(owner);
        await FilmedRides.SendAsync(second, new FilmedRide(await FilmedRides.FilmAsync(second, film), _start, Speed, FilmMs));
        JsonElement[] reports = [];
        (await Eventually.IsTrueAsync(
            async () => (reports = await FilmedRides.ReadReportsAsync(second)).Length > 0, Token, _limit)).ShouldBeTrue();
        await SendAsync(owner.Client, "admin/models/stop", new { instead = 1, reason = "Check" });

        var report = reports.ShouldHaveSingleItem();
        var find = report.GetProperty("find");
        find.GetProperty("model").GetInt32().ShouldBe(1);
        find.GetProperty("alone").GetBoolean().ShouldBeTrue();
        find.GetProperty("widthMetres").GetDouble().ShouldBe(0.6, 0.15);
        var place = report.GetProperty("place");
        var seen = new Place(place.GetProperty("latitude").GetDouble(), place.GetProperty("longitude").GetDouble());
        seen.MetresTo(_start.North(HoleAlong)).ShouldBeLessThan(1.5);

        var id = report.GetProperty("id").GetGuid();
        using var guest = platform.People.Open();
        (await FilmedRides.ReadHolesAsync(guest)).ShouldNotContain(id);
        await FilmedRides.TakeAsync(owner.Client, id);
        await FilmedRides.ApproveAsync(owner.Client, id, seen);
        (await Eventually.IsTrueAsync(
            async () => (await FilmedRides.ReadHolesAsync(guest)).Contains(id), Token, _limit)).ShouldBeTrue();
        (await FilmedRides.ReadReportsAsync(first)).ShouldBeEmpty();
    }

    private static async Task MakeSetAsync(HttpClient owner)
    {
        (await Eventually.IsTrueAsync(() => PlatformClient.KnowsSettingAsync(owner, SecondMarks), Token, _limit)).ShouldBeTrue();
        await PlatformClient.ChangeSettingAsync(owner, SecondMarks, "0");
        await Task.Delay(PlatformClient.SettingsArrive, Token);
        JsonElement picture = default;
        (await Eventually.IsTrueAsync(
            async () => (picture = (await SendAsync(owner, "admin/training/take", new { })).GetProperty("picture")).ValueKind
                == JsonValueKind.Object,
            Token,
            _limit)).ShouldBeTrue();
        await SendAsync(owner, "admin/training/mark", new
        {
            id = picture.GetProperty("id").GetGuid(),
            boxes = Array.Empty<object>(),
            light = "day",
            weather = "dry",
        });
        await SendAsync(owner, "admin/training/sets", new { reason = "Check" });
    }

    private static Task PutLiveAsync(HttpClient owner, int number, int? instead) =>
        SendAsync(owner, "admin/models/live", new { number, instead, reason = "Check" });

    private static Task<JsonElement> SendAsync(HttpClient owner, string path, object body) =>
        PlatformClient.SendAsync(owner, HttpMethod.Post, PlatformClient.InEvidence(path), body);

    private static async Task BringInAsync(HttpClient owner, string package)
    {
        using var content = new ByteArrayContent(await FilmedRides.ReadSampleAsync(Folder, package));
        content.Headers.ContentType = new MediaTypeHeaderValue("application/zip");
        using var answer = await owner.PostAsync(PlatformClient.InEvidence("admin/models?reason=Check"), content, Token);
        answer.IsSuccessStatusCode.ShouldBeTrue(await answer.Content.ReadAsStringAsync(Token));
    }
}
