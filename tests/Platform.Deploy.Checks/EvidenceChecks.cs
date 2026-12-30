using System.Diagnostics;
using System.Net;
using System.Security.Cryptography;
using Platform.Dangers;
using Platform.Testing;

namespace Platform.Deploy.Checks;

public sealed class EvidenceChecks(DeployedPlatform platform)
{
    private const int Riders = 20;
    private const int PicturesEach = 5;
    private const int Reads = 100;
    private const int FilmMs = 8000;
    private const double Latitude = 23.76;
    private const double Longitude = 90.39;
    private const int Speed = 10;
    private const string Checked = "Checked";

    private static readonly TimeSpan _limit = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan _floodLimit = TimeSpan.FromMinutes(6);
    private static readonly TimeSpan _slowest = TimeSpan.FromSeconds(1);
    private static readonly string[] _waiting = ["Open", "Received"];

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_picture_sent_from_a_phone_is_checked()
    {
        var person = await SignUpAsync("Rafi");

        var upload = await PlatformClient.UploadAsync(person, await ReadPictureAsync());

        await FilmedRides.WaitForCheckAsync(person, upload, _limit);
    }

    [Fact]
    public async Task A_filmed_hole_reaches_the_map_only_after_a_person_approved_it()
    {
        var owner = await platform.OpenOwnerAsync();
        var staff = await platform.InviteCollectorAsync(owner);
        var video = await FilmedRides.FilmAsync(staff, await FilmedRides.ReadSampleAsync("videos", "road.mp4"));
        await FilmedRides.SendAsync(staff, new FilmedRide(video, new Place(Latitude, Longitude), Speed, FilmMs)
        {
            Bumps = [new { atMs = 6000, speed = Speed, strength = 9.5, startsDown = true, shape = new[] { 0.1, -8.2, 9.5 } }],
        });

        var report = Guid.Empty;
        (await Eventually.IsTrueAsync(async () => (report = await FilmedRides.FindReportAsync(staff)) != Guid.Empty, Token, _limit)).ShouldBeTrue();
        using var guest = platform.People.Open();
        (await FilmedRides.ReadHolesAsync(guest)).ShouldNotContain(report);

        await FilmedRides.TakeAsync(owner.Client, report);
        await FilmedRides.ApproveAsync(owner.Client, report, new Place(Latitude, Longitude).North(6 * Speed));

        (await Eventually.IsTrueAsync(
            async () => (await FilmedRides.ReadHolesAsync(guest)).Contains(report), Token, _limit)).ShouldBeTrue();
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
                var isOpen = await FilmedRides.OpensAsync(person, own) || await FilmedRides.OpensAsync(owner.Client, ofTeam);
                state = await PlatformClient.ReadStateAsync(person, upload);
                (isOpen && state != Checked).ShouldBeFalse($"{state}");
                (await guest.GetAsync(own, Token)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
                (await guest.GetAsync(ofTeam, Token)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
                (await person.GetAsync(ofTeam, Token)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
                await Task.Delay(TimeSpan.FromMilliseconds(200), Token);
            }
            while (_waiting.Contains(state));

            var isChecked = upload == good;
            (state == Checked, await FilmedRides.OpensAsync(person, own), await FilmedRides.OpensAsync(owner.Client, ofTeam))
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
            await FilmedRides.ReadHolesAsync(phone);
            times.Add(watch.Elapsed);
        }

        var usual = times.Order().ElementAt(times.Count * 95 / 100);
        TestContext.Current.TestOutputHelper?.WriteLine("95 of 100 reads took under {0} ms", usual.TotalMilliseconds);
        usual.ShouldBeLessThan(_slowest);

        foreach (var (rider, sent) in await flood)
        {
            foreach (var upload in sent)
            {
                await FilmedRides.WaitForCheckAsync(rider, upload, _floodLimit);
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
        [.. await FilmedRides.ReadSampleAsync("pictures", "road.jpg"), .. RandomNumberGenerator.GetBytes(16)];
}
