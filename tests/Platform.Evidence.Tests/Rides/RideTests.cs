using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Platform.Accounts.Contracts.Events;
using Platform.Application;
using Platform.Dangers;
using Platform.Evidence.Application;
using Platform.Evidence.Application.Access;
using Platform.Evidence.Application.Files;
using Platform.Evidence.Application.Models;
using Platform.Evidence.Application.Reports;
using Platform.Evidence.Application.Rides;
using Platform.Evidence.Application.Training;
using Platform.Evidence.Application.Uploads;
using Platform.Evidence.Contracts.Events;
using Platform.Evidence.Domain.Reports;
using Platform.Evidence.Domain.Rides;
using Platform.Evidence.Domain.Training;
using Platform.Evidence.Domain.Uploads;
using Platform.Evidence.Infrastructure.Checks;
using Platform.Evidence.Infrastructure.Files;
using Platform.Evidence.Infrastructure.Rides;
using Platform.Evidence.Tests.Models;
using Platform.Evidence.Tests.Reports;
using Platform.Evidence.Tests.Running;
using Platform.Evidence.Tests.Uploads;
using Platform.Testing;
using Platform.Vision.Contracts.Events;

namespace Platform.Evidence.Tests.Rides;

public sealed class RideTests(Containers containers)
{
    private const double MetresASecond = 10;
    private const string CheckedBy = "vision 1";

    private static int _streets;

    private readonly double _latitude = 23.72 + (Interlocked.Increment(ref _streets) * 0.002);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_bump_becomes_a_report_with_its_pictures_at_the_right_place_and_time()
    {
        await using var app = await StartAsync();
        using var staff = await app.SignInAsync(Permissions.RecordRides, Permissions.ReviewReports);
        var video = await SendVideoAsync(staff);
        var ride = Draw(app, [new RidePart(video, 2000, 30_000)], Bump(10_000), Bump(20_500, startsDown: false));

        (await SendAsync(staff, ride)).ShouldBe(new RideKept(ride.Id, 2, 4));
        (await SendAsync(staff, ride)).Bumps.ShouldBe(2);
        await CheckAsync(app, video);
        var wanted = ReadWanted(app, video);
        wanted.Pictures.Select(picture => picture.AtMs).ShouldBe([7600, 7200, 18_100, 17_700]);

        await CutAsync(app, video, wanted.Pictures.Select(picture => picture.Id));
        await CutAsync(app, video, wanted.Pictures.Select(picture => picture.Id));

        var reports = await ReadReportsAsync(staff);
        reports.Select(report => report.Type).Order().ShouldBe(["pothole", "speed_breaker"]);
        var hole = reports.Single(report => report.Type == "pothole");
        new Place(hole.Place.Latitude, hole.Place.Longitude).MetresTo(PlaceAt(10_000)).ShouldBeLessThan(0.5);
        hole.SeenAt.ShouldBe(ride.PhoneTime!.Value - TimeSpan.FromSeconds(50), TimeSpan.FromSeconds(5));
        hole.Files.Select(file => file.Id).ShouldBe(wanted.Pictures.Take(2).Select(picture => picture.Id), ignoreOrder: true);
        hole.State.ShouldBe(ReportState.Waiting);
        (await staff.TakeAsync()).Item.ShouldBeNull();
        using var reviewer = await app.SignInAsync(Permissions.ReviewReports);
        (await reviewer.TakeAsync()).Item.ShouldNotBeNull();
    }

    [Fact]
    public async Task A_wrong_clock_on_the_phone_changes_no_time()
    {
        await using var app = await StartAsync();
        using var staff = await app.SignInAsync(Permissions.RecordRides);
        var video = await SendVideoAsync(staff);
        var wrong = TimeSpan.FromDays(40);
        var ride = Draw(app, [new RidePart(video, 0, 30_000)], Bump(10_000));
        ride = ride with { StartedAt = ride.StartedAt + wrong, EndedAt = ride.EndedAt + wrong, PhoneTime = ride.PhoneTime + wrong };
        await SendAsync(staff, ride);
        await CheckAsync(app, video);
        await CutAsync(app, video, ReadWanted(app, video).Pictures.Select(picture => picture.Id));

        (await ReadReportsAsync(staff)).Single().SeenAt
            .ShouldBe(ride.PhoneTime!.Value - wrong - TimeSpan.FromSeconds(50), TimeSpan.FromSeconds(5));
    }

    [Fact]
    public async Task A_ride_in_two_videos_asks_each_for_its_own_moments_also_when_the_ride_comes_last()
    {
        await using var app = await StartAsync();
        using var staff = await app.SignInAsync(Permissions.RecordRides);
        var first = await SendVideoAsync(staff);
        var second = await SendVideoAsync(staff);
        await CheckAsync(app, first);
        await CheckAsync(app, second);
        var ride = Draw(
            app,
            [new RidePart(second, 15_000, 30_000), new RidePart(first, 0, 14_000)],
            Bump(5000), Bump(14_500), Bump(15_200), Bump(20_000));

        (await SendAsync(staff, ride)).ShouldBe(new RideKept(ride.Id, 4, 5));
        ReadWanted(app, first).Pictures.Select(picture => picture.AtMs).ShouldBe([4600, 4200]);
        ReadWanted(app, second).Pictures.Select(picture => picture.AtMs).ShouldBe([0, 4600, 4200]);
    }

    [Fact]
    public async Task Without_a_sure_place_or_a_picture_there_is_no_report()
    {
        await using var app = await StartAsync();
        using var staff = await app.SignInAsync(Permissions.RecordRides);
        var video = await SendVideoAsync(staff);
        var ride = Draw(app, [new RidePart(video, 0, 30_000)], Bump(10_000), Bump(14_000), Bump(20_000), Bump(25_000), Bump(28_000));
        ride = ride with
        {
            Points = [.. ride.Points!
                .Where(point => point.AtMs is < 8000 or > 12_500)
                .Select(point => point.AtMs is 20_000 ? point with { AccuracyMetres = 51 } : point)],
        };
        await SendAsync(staff, ride);
        await CheckAsync(app, video);
        var pictures = ReadWanted(app, video).Pictures;
        await CutAsync(app, video, pictures.Take(8).Select(picture => picture.Id));

        var places = (await ReadReportsAsync(staff)).Select(report => new Place(report.Place.Latitude, report.Place.Longitude)).ToArray();
        places.Length.ShouldBe(2);
        places.ShouldAllBe(place => place.MetresTo(PlaceAt(14_000)) < 1 || place.MetresTo(PlaceAt(25_000)) < 1);
    }

    [Fact]
    public async Task Cut_pictures_use_up_no_uploads_of_the_day()
    {
        await using var app = await StartAsync();
        await app.SetAsync(EvidenceSettings.StaffADay, "2");
        using var staff = await app.SignInAsync(Permissions.RecordRides);
        var video = await SendVideoAsync(staff);
        await SendAsync(staff, Draw(app, [new RidePart(video, 0, 30_000)], Bump(10_000)));
        await CheckAsync(app, video);
        await CutAsync(app, video, ReadWanted(app, video).Pictures.Select(picture => picture.Id));

        (await new SampleFile().StartAsync(staff)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await new SampleFile().StartAsync(staff)).StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
    }

    [Fact]
    public async Task A_checked_video_is_looked_through_by_the_model_that_is_live_then()
    {
        await using var app = await StartAsync();
        using var owner = app.SignIn(
            out var account, Permissions.ManageModels, Permissions.MarkPictures, Permissions.RecordRides);
        await app.LearnAsync(new AgeChanged(account, null, HasGuardian: false, 1));
        await app.MakeSetAsync(owner, account);
        var before = await SendVideoAsync(owner);
        await SendAsync(owner, Draw(app, [new RidePart(before, 0, 30_000)]));
        await CheckAsync(app, before);
        ReadLooks(app, before).ShouldBeEmpty();

        var model = await owner.BringInModelAsync(1);
        (await owner.PostAsJsonAsync($"{ModelSamples.Path}/live", new PutModelLive(model.Number, null, "First"), Token))
            .EnsureSuccessStatusCode();
        var video = await SendVideoAsync(owner);
        await SendAsync(owner, Draw(app, [new RidePart(video, 0, 30_000)]));
        ReadLooks(app, video).ShouldBeEmpty();
        await CheckAsync(app, video);

        var wanted = ReadLooks(app, video).ShouldHaveSingleItem();
        wanted.UploadId.ShouldBe(video);
        wanted.Model.Number.ShouldBe(model.Number);
        wanted.Model.Sha256.ShouldBe(model.Facts.Network.Sha256);
        Guid.TryParse(wanted.Model.FileKey, out _).ShouldBeTrue();
        wanted.Model.Side.ShouldBe(576);
        wanted.Model.Mean.ShouldBe([0.5, 0.5, 0.5]);
        wanted.Model.Deviation.ShouldBe([0.25, 0.25, 0.25]);
        wanted.Model.Dangers.ShouldBe(["pothole", "water"]);
        wanted.Model.Lookalikes.ShouldBe(["shadow"]);
        wanted.Model.Level.ShouldBe(0.6);
    }

    [Fact]
    public async Task Videos_of_someone_else_give_no_pictures()
    {
        await using var app = await StartAsync();
        using var owner = await app.SignInAsync(Permissions.RecordRides);
        using var other = await app.SignInAsync(Permissions.RecordRides);
        var video = await SendVideoAsync(owner);
        await CheckAsync(app, video);
        await SendAsync(other, Draw(app, [new RidePart(video, 0, 30_000)], Bump(10_000)));
        await CheckAsync(app, video);

        await CutAsync(app, video, [Guid.NewGuid()]);
        (await ReadReportsAsync(other)).ShouldBeEmpty();
        app.ReadAbout(video).Select(sent => sent.Name).ShouldNotContain(name => name.EndsWith("PicturesWanted", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Only_staff_who_record_rides_can_send_one_and_nobody_can_take_its_number()
    {
        await using var app = await StartAsync();
        using var rider = await app.SignInAsync();
        using var staff = await app.SignInAsync(Permissions.RecordRides);
        using var other = await app.SignInAsync(Permissions.RecordRides);
        var ride = Draw(app, []);
        (await PostAsync(rider, ride)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        await SendAsync(staff, ride);
        await ShouldFailAsync(await PostAsync(other, ride), HttpStatusCode.Conflict, RideErrorCodes.AlreadyThere);
    }

    [Fact]
    public async Task A_ride_that_can_not_be_true_is_refused()
    {
        await using var app = await StartAsync();
        using var staff = await app.SignInAsync(Permissions.RecordRides);
        var good = Draw(app, [new RidePart(Guid.NewGuid(), 0, 30_000)], Bump(10_000));
        var twice = good.Parts![0];

        foreach (var (ride, code) in new (SendRide, string)[]
        {
            (good with { StartedAt = null }, RequestErrorCodes.Required),
            (good with { Id = Guid.Empty }, RequestErrorCodes.Required),
            (good with { Bumps = [new FeltBump(1, 1, 1, true, null!)] }, RequestErrorCodes.Required),
            (good with { EndedAt = good.StartedAt!.Value.AddSeconds(-1) }, RideErrorCodes.WrongLength),
            (good with { EndedAt = good.StartedAt!.Value.AddHours(25) }, RideErrorCodes.WrongLength),
            (good with { Parts = [twice, twice] }, RideErrorCodes.WrongParts),
            (good with { Parts = [twice with { EndedMs = -1 }] }, RideErrorCodes.WrongParts),
            (good with { Points = [good.Points![0] with { Latitude = 91 }] }, RideErrorCodes.WrongPoints),
            (good with { Points = [good.Points![0] with { Direction = 361 }] }, RideErrorCodes.WrongPoints),
            (good with { Bumps = [Bump(1) with { Speed = 0 }] }, RideErrorCodes.WrongBumps),
            (good with { Bumps = [Bump(1) with { Shape = new double[401] }] }, RideErrorCodes.WrongBumps),
            (good with { StartedAt = good.StartedAt!.Value.AddDays(-15), EndedAt = good.EndedAt!.Value.AddDays(-15) }, ReportErrorCodes.WrongTime),
        })
        {
            await ShouldFailAsync(await PostAsync(staff, ride), HttpStatusCode.BadRequest, code);
        }
    }

    [Fact]
    public async Task A_person_finds_only_their_own_rides_and_uses_the_route_for_another_camera()
    {
        await using var app = await StartAsync();
        using var staff = await app.SignInAsync(Permissions.RecordRides);
        using var other = await app.SignInAsync(Permissions.RecordRides);
        var first = Draw(app, [], Bump(10_000));
        await SendAsync(staff, first);
        app.Clock.Move(TimeSpan.FromMinutes(2));
        var second = Draw(app, []);
        await SendAsync(staff, second);

        var newest = await ReadRidesAsync(staff, "/rides?size=1");
        (newest.Items.Single().Id, newest.HasMore).ShouldBe((second.Id, true));
        (await ReadRidesAsync(staff, $"/rides?size=1&after={second.Id}")).Items.Single().Id.ShouldBe(first.Id);
        (await ReadRidesAsync(other, "/rides")).Items.ShouldBeEmpty();
        await ShouldFailAsync(
            await other.GetAsync($"/rides/{first.Id}", Token), HttpStatusCode.NotFound, RideErrorCodes.Unknown);

        var route = await (await staff.GetAsync($"/rides/{first.Id}", Token)).ReadAsync<RideRoute>();
        route.Points.Count.ShouldBe(40);
        route.Bumps.Single().AtMs.ShouldBe(10_000);
        var video = await SendVideoAsync(staff);
        await CheckAsync(app, video);
        await SendAsync(staff, new SendRide
        {
            Id = Guid.CreateVersion7(),
            StartedAt = route.StartedAt,
            EndedAt = route.EndedAt,
            Parts = [new RidePart(video, 3000, 20_000)],
            Points = route.Points,
            Bumps = route.Bumps,
        });
        await CutAsync(app, video, ReadWanted(app, video).Pictures.Select(picture => picture.Id));
        var report = (await ReadReportsAsync(staff)).Single();
        report.SeenAt.ShouldBe(route.StartedAt.AddSeconds(10), TimeSpan.FromMilliseconds(1));
    }

    [Fact]
    public async Task Old_rides_and_rides_of_people_who_left_are_forgotten()
    {
        await using var app = await StartAsync();
        await app.SetAsync(EvidenceSettings.RideDays, "10");
        using var staff = app.SignIn(out var account, Permissions.RecordRides);
        var old = Draw(app, []);
        await SendAsync(staff, old);
        app.Clock.Move(TimeSpan.FromDays(9));
        var recent = Draw(app, []);
        await SendAsync(staff, recent);
        app.Clock.Move(TimeSpan.FromDays(1));
        await app.Services.GetRequiredService<FileSweep>().SweepAsync(Token);
        (await IsKeptAsync(app, old.Id), await IsKeptAsync(app, recent.Id)).ShouldBe((false, true));

        await app.LeaveAsync(account);
        (await IsKeptAsync(app, recent.Id)).ShouldBeFalse();
    }

    [Fact]
    public async Task A_changed_choice_changes_which_pictures_of_the_next_ride_teach_the_model()
    {
        await using var app = new EvidenceApp(containers);
        await app.SetAsync(EvidenceSettings.LessonMetres, "100");
        using var staff = await app.SignInAsync(Permissions.RecordRides);
        var first = await RideAsync();
        (await CountTaughtAsync(app, first)).ShouldBe(5);
        (await ReadReportsAsync(staff)).Count.ShouldBe(1);

        await app.SetAsync(EvidenceSettings.LessonPlaces, "10 10 500");
        (await CountTaughtAsync(app, await RideAsync())).ShouldBe(0);
        await app.SetAsync(EvidenceSettings.LessonPlaces, string.Empty);
        await app.SetAsync(EvidenceSettings.LessonsARide, "3");
        (await CountTaughtAsync(app, await RideAsync())).ShouldBe(3);

        async Task<Guid[]> RideAsync()
        {
            var video = await SendVideoAsync(staff);
            await CheckAsync(app, video);
            await SendAsync(staff, Draw(app, [new RidePart(video, 0, 39_000)], Bump(10_000)));
            Guid[] pictures = [.. ReadWanted(app, video).Pictures.Select(picture => picture.Id)];
            await CutAsync(app, video, pictures);
            await CutAsync(app, video, pictures);
            return pictures;
        }
    }

    [Fact]
    public async Task A_picture_that_was_not_cut_or_not_asked_for_teaches_nothing()
    {
        await using var app = new EvidenceApp(containers);
        using var staff = await app.SignInAsync(Permissions.RecordRides);
        var video = await SendVideoAsync(staff);
        await CheckAsync(app, video);
        await SendAsync(staff, Draw(app, [new RidePart(video, 0, 39_000)]));
        Guid[] pictures = [.. ReadWanted(app, video).Pictures.Select(picture => picture.Id)];
        var strange = Guid.CreateVersion7();
        await CutAsync(app, video, [pictures[0], strange]);
        await CutAsync(app, strange, [pictures[1]]);
        (await CountTaughtAsync(app, [.. pictures, strange])).ShouldBe(1);
    }

    private static Task<int> CountTaughtAsync(EvidenceApp app, Guid[] pictures) => app.UseAsync(async services =>
    {
        var training = services.GetRequiredService<ITrainingStore>();
        var taught = 0;

        foreach (var id in pictures)
        {
            taught += await training.FindAsync(new TrainingPictureId(id), Token) is null ? 0 : 1;
        }

        return taught;
    });

    private async Task<EvidenceApp> StartAsync()
    {
        var app = new EvidenceApp(containers);
        await app.SetAsync(EvidenceSettings.LessonsFromRides, "false");
        return app;
    }

    private static async Task ShouldFailAsync(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        response.StatusCode.ShouldBe(status);
        (await response.ReadCodesAsync()).ShouldContain(code);
    }

    private static async Task<Page<RideView>> ReadRidesAsync(HttpClient staff, string path) =>
        await (await staff.GetAsync(path, Token)).ReadAsync<Page<RideView>>();

    private static Task<bool> IsKeptAsync(EvidenceApp app, Guid id) => app.UseAsync(async services =>
        await services.GetRequiredService<IRideStore>().FindAsync(new RideId(id), Token) is not null);

    private static FeltBump Bump(long atMs, bool startsDown = true) => new(atMs, MetresASecond, 9.5, startsDown, [0.1, -8.2, 9.5]);

    private Place PlaceAt(long atMs) => new(_latitude + (atMs / 1000.0 * MetresASecond / Place.MetresPerDegree), 90.4);

    private SendRide Draw(EvidenceApp app, RidePart[] parts, params FeltBump[] bumps)
    {
        var now = app.Clock.GetUtcNow();
        return new SendRide
        {
            Id = Guid.CreateVersion7(),
            StartedAt = now.AddSeconds(-60),
            EndedAt = now.AddSeconds(-20),
            PhoneTime = now,
            Parts = parts,
            Points = [.. Enumerable.Range(0, 40).Select(second => PlaceAt(second * 1000)).Select((place, second) =>
                new TrackPoint(second * 1000, place.Latitude, place.Longitude, 5, MetresASecond, 0, false))],
            Bumps = bumps,
        };
    }

    private static Task<HttpResponseMessage> PostAsync(HttpClient staff, SendRide ride) =>
        staff.PostAsJsonAsync("/rides", ride, Token);

    private static async Task<RideKept> SendAsync(HttpClient staff, SendRide ride) =>
        await (await PostAsync(staff, ride)).ReadAsync<RideKept>();

    private static async Task<Guid> SendVideoAsync(HttpClient staff) =>
        (await new SampleFile(contentType: "video/mp4").SendAsync(staff)).Id;

    private static async Task<IReadOnlyList<ReportView>> ReadReportsAsync(HttpClient staff) =>
        (await (await staff.GetAsync("/reports", Token)).ReadAsync<Page<ReportView>>()).Items;

    private static PicturesWantedBody ReadWanted(EvidenceApp app, Guid video) => app.ReadAbout(video)
        .Where(sent => sent.Name == "Platform.Evidence.Contracts.Events.PicturesWanted")
        .Select(sent => JsonSerializer.Deserialize<PicturesWantedBody>(sent.Body, JsonSerializerOptions.Web)!)
        .First();

    private static IEnumerable<LookWanted> ReadLooks(EvidenceApp app, Guid video) => app.ReadAbout(video)
        .Where(sent => sent.Name == typeof(LookWanted).FullName)
        .Select(sent => JsonSerializer.Deserialize<LookWanted>(sent.Body, JsonSerializerOptions.Web)!);

    private static Task CheckAsync(EvidenceApp app, Guid video) => app.UseAsync(async services =>
    {
        await new CheckedFileConsumer(services.GetRequiredService<ICheckResults>(), services.GetRequiredService<IServiceScopeFactory>())
            .HandleAsync(new FileChecked(video, "video/mp4", 7, CheckedBy), Token);
        return true;
    });

    private static Task CutAsync(EvidenceApp app, Guid video, IEnumerable<Guid> pictures) => app.UseAsync(async services =>
    {
        await new PicturesCutConsumer(services.GetRequiredService<IServiceScopeFactory>()).HandleAsync(
            new PicturesCut(video, CheckedBy, [.. pictures.Select(id => new CutPicture(id, "image/jpeg", 9))]), Token);
        return true;
    });

    private sealed record PicturesWantedBody(Guid UploadId, IReadOnlyList<PictureBody> Pictures);

    private sealed record PictureBody(Guid Id, long AtMs);
}
