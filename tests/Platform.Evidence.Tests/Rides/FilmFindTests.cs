using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Platform.Accounts.Contracts.Events;
using Platform.Application;
using Platform.Dangers;
using Platform.Dangers.Catalog;
using Platform.Evidence.Application;
using Platform.Evidence.Application.Access;
using Platform.Evidence.Application.Files;
using Platform.Evidence.Application.Models;
using Platform.Evidence.Application.Reports;
using Platform.Evidence.Application.Reviews;
using Platform.Evidence.Application.Rides;
using Platform.Evidence.Application.Training;
using Platform.Evidence.Application.Uploads;
using Platform.Evidence.Contracts.Events;
using Platform.Evidence.Domain.Finds;
using Platform.Evidence.Domain.Reports;
using Platform.Evidence.Domain.Rides;
using Platform.Evidence.Domain.Training;
using Platform.Evidence.Infrastructure.Rides;
using Platform.Evidence.Tests.Finds;
using Platform.Evidence.Tests.Models;
using Platform.Evidence.Tests.Reports;
using Platform.Evidence.Tests.Running;
using Platform.Evidence.Tests.Uploads;
using Platform.Testing;
using Platform.Vision.Contracts.Events;

namespace Platform.Evidence.Tests.Rides;

public sealed class FilmFindTests(Containers containers)
{
    private const string CheckedBy = "vision 1";
    private const long PartStart = 2000;
    private const double FeltSpeed = 11;
    private const double East = 0.01;

    private static readonly DrawnHole _hole = new(110, 0);

    private static int _streets;

    private readonly double _north = Interlocked.Increment(ref _streets) * 0.004;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_hole_on_a_filmed_ride_waits_for_review_once()
    {
        await using var app = await StartAsync();
        using var staff = await SignInAsync(app);
        var drawn = new DrawnRide();
        var video = await SendRideAsync(app, staff, drawn);

        await LookAsync(app, video, drawn.Film(_hole));
        await LookAsync(app, video, drawn.Film(_hole));
        var wanted = ReadWanted(app, video).ShouldHaveSingleItem();
        wanted.Pictures.Count.ShouldBe(2);
        wanted.Pictures.ShouldAllBe(picture => picture.AtMs >= 0 && picture.AtMs < 10_000 - PartStart);
        await CutAsync(app, video, wanted);
        await CutAsync(app, video, wanted);

        var report = (await ReadReportsAsync(staff)).ShouldHaveSingleItem();
        report.Type.ShouldBe("pothole");
        report.State.ShouldBe(ReportState.Waiting);
        report.Files.Select(file => file.Id).ShouldBe(wanted.Pictures.Select(picture => picture.Id), ignoreOrder: true);
        new Place(report.Place.Latitude, report.Place.Longitude).MetresTo(Move(drawn.TruePlace(_hole))).ShouldBeLessThan(2);
        var find = report.Find.ShouldNotBeNull();
        find.Model.ShouldBe(1);
        find.Alone.ShouldBeTrue();
        find.Certainty.ShouldBe(0.9, 0.001);
        find.Chance.ShouldBeInRange(0.01, 0.99);
        find.WidthMetres.ShouldBe(0.6, 0.15);
        using var reviewer = await app.SignInAsync(Permissions.ReviewReports);
        var turn = (await reviewer.TakeAsync()).Item.ShouldNotBeNull();
        turn.Report.Id.ShouldBe(report.Id);
        turn.Report.Find.ShouldBe(find);
        turn.SurePercent.ShouldBe(90);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task A_hole_that_was_felt_and_seen_is_one_report(bool feltFirst)
    {
        await using var app = await StartAsync();
        using var staff = await SignInAsync(app);
        var drawn = new DrawnRide();
        var video = await SendRideAsync(app, staff, drawn, new FeltBump(10_000, FeltSpeed, 9.5, true, [0.1, -8.2, 9.5]));
        var felt = ReadWanted(app, video).ShouldHaveSingleItem();
        await LookAsync(app, video, drawn.Film(_hole));
        var seen = ReadWanted(app, video).Last();
        seen.Pictures.Select(picture => picture.Id).ShouldNotContain(id => felt.Pictures.Any(picture => picture.Id == id));

        foreach (var wanted in feltFirst ? new[] { felt, seen, felt } : [seen, felt, seen])
        {
            await CutAsync(app, video, wanted);
        }

        var report = (await ReadReportsAsync(staff)).ShouldHaveSingleItem();
        report.Find.ShouldNotBeNull().Alone.ShouldBeFalse();
    }

    [Fact]
    public async Task A_hole_that_is_known_already_joins_its_report()
    {
        await using var app = await StartAsync();
        using var staff = await SignInAsync(app);
        using var second = await app.SignInAsync(Permissions.RecordRides, Permissions.ReviewReports);

        foreach (var client in new[] { staff, second })
        {
            var drawn = new DrawnRide();
            var video = await SendRideAsync(app, client, drawn);
            await LookAsync(app, video, drawn.Film(_hole));
            await CutAsync(app, video, ReadWanted(app, video).Last());
        }

        using var reviewer = await app.SignInAsync(Permissions.ReviewReports);
        var turn = await reviewer.TakeAsync();
        turn.Item.ShouldNotBeNull().Joined.ShouldHaveSingleItem().Find.ShouldNotBeNull();
        turn.Waiting.ShouldBe(1);
    }

    [Fact]
    public async Task The_person_who_filmed_says_yes_or_no_and_a_team_member_sees_it()
    {
        await using var app = await StartAsync();
        using var staff = await SignInAsync(app);
        using var other = await app.SignInAsync(Permissions.RecordRides);
        using var rider = await app.SignInAsync();
        (await ReadFindsAsync(staff)).ShouldBeEmpty();
        var drawn = new DrawnRide();
        var video = await SendRideAsync(app, staff, drawn);
        await LookAsync(app, video, drawn.Film(_hole));
        await CutAsync(app, video, ReadWanted(app, video).Last());

        var find = (await ReadFindsAsync(staff)).ShouldHaveSingleItem();
        find.Files.ShouldNotBeEmpty();
        (await ReadFindsAsync(other)).ShouldBeEmpty();
        (await rider.GetAsync("/finds", Token)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await AnswerAsync(other, find.Id, FindAnswer.No)).ShouldBe([ReportErrorCodes.Unknown]);
        (await AnswerAsync(staff, Guid.Empty, FindAnswer.No)).ShouldBe([ReportErrorCodes.Unknown]);
        (await AnswerAsync(staff, find.Id, null)).ShouldBe([RequestErrorCodes.Required]);
        await app.SetAsync(EvidenceSettings.AskAfterRides, "false");
        (await ReadFindsAsync(staff)).ShouldBeEmpty();
        await app.SetAsync(EvidenceSettings.AskAfterRides, "true");

        (await AnswerAsync(staff, find.Id, FindAnswer.Yes)).ShouldBeEmpty();
        (await AnswerAsync(staff, find.Id, FindAnswer.No)).ShouldBeEmpty();
        (await ReadFindsAsync(staff)).ShouldBeEmpty();
        using var reviewer = await app.SignInAsync(Permissions.ReviewReports);
        var turn = (await reviewer.TakeAsync()).Item.ShouldNotBeNull();
        (turn.Report.State, turn.Report.Answer).ShouldBe((ReportState.Waiting, FindAnswer.No));
        (await reviewer.DecideAsync(find.Id, ReviewKind.Reject)).EnsureSuccessStatusCode();
        (await AnswerAsync(staff, find.Id, FindAnswer.Yes)).ShouldBe([ReviewErrorCodes.DecidedLater]);
    }

    [Fact]
    public async Task A_model_never_counts_as_a_rider()
    {
        await using var app = await StartAsync();
        await app.SetAsync(EvidenceSettings.ReviewOn, "false");
        await app.SetAsync(EvidenceSettings.RidersNeeded, "2");
        using var staff = await SignInAsync(app);
        using var second = await app.SignInAsync(Permissions.RecordRides);

        foreach (var client in new[] { staff, second })
        {
            var drawn = new DrawnRide();
            var video = await SendRideAsync(app, client, drawn);
            await LookAsync(app, video, drawn.Film(_hole));
            await CutAsync(app, video, ReadWanted(app, video).Last());
            (await ReadReportsAsync(client)).ShouldHaveSingleItem().State.ShouldBe(ReportState.Waiting);
        }
    }

    [Fact]
    public async Task Nothing_seen_an_unknown_model_or_a_closed_account_gives_nothing()
    {
        await using var app = await StartAsync();
        using var staff = await SignInAsync(app);
        var drawn = new DrawnRide();
        var empty = await SendRideAsync(app, staff, drawn);
        await LookAsync(app, empty, drawn.Film());
        await LookAsync(app, empty, drawn.Film(_hole));
        var unknown = await SendRideAsync(app, staff, drawn);
        await LookAsync(app, unknown, drawn.Film(_hole), model: 99);
        await LookAsync(app, Guid.NewGuid(), drawn.Film(_hole));
        using var leaver = app.SignIn(out var account, Permissions.RecordRides);
        await app.LearnAsync(new AgeChanged(account, null, HasGuardian: false, 1));
        var left = await SendRideAsync(app, leaver, drawn);
        await app.LeaveAsync(account);
        await LookAsync(app, left, drawn.Film(_hole));

        foreach (var video in new[] { empty, unknown, left })
        {
            ReadWanted(app, video).ShouldBeEmpty();
        }

        (await ReadReportsAsync(staff)).ShouldBeEmpty();
    }

    [Fact]
    public async Task Judged_finds_of_the_same_model_change_the_chance()
    {
        await using var app = await StartAsync();
        using var staff = await SignInAsync(app);
        var first = await FindAsync(app, staff, _hole);
        using var reviewer = await app.SignInAsync(Permissions.ReviewReports);
        await DecideAsync(reviewer, (await reviewer.TakeAsync()).Item.ShouldNotBeNull().Report, ReviewKind.Reject);

        var next = await FindAsync(app, staff, new DrawnHole(60, 0));

        next.Certainty.ShouldBe(first.Certainty, 0.001);
        next.Chance.ShouldBeLessThan(first.Chance);
    }

    [Theory]
    [InlineData(ReviewKind.Approve, true)]
    [InlineData(ReviewKind.Reject, true)]
    [InlineData(ReviewKind.CantTell, false)]
    public async Task A_decision_puts_the_pictures_in_line_for_marking(ReviewKind kind, bool teaches)
    {
        await using var app = await StartAsync();
        await app.SetAsync(EvidenceSettings.SecondLookPercent, "0");
        using var staff = await SignInAsync(app);
        await FindAsync(app, staff, _hole);
        var pictures = (await ReadReportsAsync(staff)).Single().Files.Select(file => file.Id).ToArray();
        (await CountLessonsAsync(app, pictures)).ShouldBe(0);
        using var reviewer = await app.SignInAsync(Permissions.ReviewReports);
        var report = (await reviewer.TakeAsync()).Item.ShouldNotBeNull().Report;

        var decision = await DecideAsync(reviewer, report, kind);

        (await CountLessonsAsync(app, pictures)).ShouldBe(teaches ? pictures.Length : 0);
        (await CountJudgedAsync(app)).ShouldBe(teaches ? 1 : 0);

        if (teaches)
        {
            (await reviewer.UndoAsync(report.Id, decision.Number)).EnsureSuccessStatusCode();
            (await CountLessonsAsync(app, pictures)).ShouldBe(pictures.Length);
            (await CountJudgedAsync(app)).ShouldBe(0);
        }
    }

    [Fact]
    public async Task A_decision_about_a_bump_alone_teaches_the_model_nothing()
    {
        await using var app = await StartAsync();
        using var staff = await SignInAsync(app);
        var video = await SendRideAsync(app, staff, new DrawnRide(), new FeltBump(10_000, FeltSpeed, 9.5, true, [0.1, -8.2, 9.5]));
        var felt = ReadWanted(app, video).ShouldHaveSingleItem();
        await CutAsync(app, video, felt);
        using var reviewer = await app.SignInAsync(Permissions.ReviewReports);

        await DecideAsync(reviewer, (await reviewer.TakeAsync()).Item.ShouldNotBeNull().Report, ReviewKind.Approve);

        (await CountLessonsAsync(app, [.. felt.Pictures.Select(picture => picture.Id)])).ShouldBe(0);
    }

    private static async Task<DecisionView> DecideAsync(HttpClient reviewer, ReportView report, ReviewKind kind)
    {
        var hole = kind == ReviewKind.Approve
            ? ReportSamples.Hole with { Place = new PlaceInput(report.Place.Latitude, report.Place.Longitude), Direction = report.Direction }
            : null;
        return await (await reviewer.DecideAsync(report.Id, kind, hole)).ReadAsync<DecisionView>();
    }

    private static Task<int> CountJudgedAsync(EvidenceApp app) => app.UseAsync(async services =>
        (await services.GetRequiredService<IReportStore>().ListJudgedAsync(1, Token)).Count);

    private static Task<int> CountLessonsAsync(EvidenceApp app, Guid[] pictures) => app.UseAsync(async services =>
    {
        var training = services.GetRequiredService<ITrainingStore>();
        var count = 0;

        foreach (var picture in pictures)
        {
            count += await training.FindAsync(new TrainingPictureId(picture), Token) is null ? 0 : 1;
        }

        return count;
    });

    private async Task<ModelFind> FindAsync(EvidenceApp app, HttpClient staff, DrawnHole hole)
    {
        var drawn = new DrawnRide();
        var known = (await ReadReportsAsync(staff)).Select(report => report.Id).ToHashSet();
        var video = await SendRideAsync(app, staff, drawn);
        await LookAsync(app, video, drawn.Film(hole));
        await CutAsync(app, video, ReadWanted(app, video).Last());
        return (await ReadReportsAsync(staff)).Single(report => !known.Contains(report.Id)).Find.ShouldNotBeNull();
    }

    private async Task<EvidenceApp> StartAsync()
    {
        var app = new EvidenceApp(containers);
        await app.SetAsync(EvidenceSettings.LessonsFromRides, "false");
        return app;
    }

    private static async Task<HttpClient> SignInAsync(EvidenceApp app)
    {
        var staff = app.SignIn(
            out var account,
            Permissions.ManageModels, Permissions.MarkPictures, Permissions.RecordRides, Permissions.ReviewReports);
        await app.LearnAsync(new AgeChanged(account, null, HasGuardian: false, 1));
        await app.MakeSetAsync(staff, account);
        (await staff.BringInModelAsync(1)).Number.ShouldBe(1);
        return staff;
    }

    private Place Move(Place place) => new(place.Latitude + _north, place.Longitude + East);

    private async Task<Guid> SendRideAsync(EvidenceApp app, HttpClient staff, DrawnRide drawn, params FeltBump[] bumps)
    {
        var video = (await new SampleFile(contentType: "video/mp4").SendAsync(staff)).Id;
        var now = app.Clock.GetUtcNow();
        var ride = new SendRide
        {
            Id = Guid.CreateVersion7(),
            StartedAt = now.AddSeconds(-60),
            EndedAt = now.AddSeconds(-30),
            PhoneTime = now,
            Parts = [new RidePart(video, PartStart, 20_000)],
            Points = [.. drawn.Points().Select(point => point with { Latitude = point.Latitude + _north, Longitude = point.Longitude + East })],
            Bumps = bumps,
        };
        (await staff.PostAsJsonAsync("/rides", ride, Token)).EnsureSuccessStatusCode();
        await app.UseAsync(async services =>
        {
            await new Infrastructure.Checks.CheckedFileConsumer(
                services.GetRequiredService<ICheckResults>(), services.GetRequiredService<IServiceScopeFactory>())
                .HandleAsync(new FileChecked(video, "video/mp4", 7, CheckedBy), Token);
            return true;
        });
        return video;
    }

    private static async Task<ReportView[]> ReadFindsAsync(HttpClient staff) =>
        await (await staff.GetAsync("/finds", Token)).ReadAsync<ReportView[]>();

    private static async Task<string[]> AnswerAsync(HttpClient staff, Guid id, FindAnswer? answer)
    {
        var response = await staff.PostAsJsonAsync("/finds/answer", new AnswerFind(id, answer), Responses.Format, Token);
        return response.IsSuccessStatusCode ? [] : [.. await response.ReadCodesAsync()];
    }

    private static Task LookAsync(EvidenceApp app, Guid video, SeenFilm film, int model = 1) => app.UseAsync(async services =>
    {
        var looks = film.Looks
            .Where(look => look.AtMs >= PartStart && look.Finds.Count > 0)
            .Select(look => new FilmLook(look.AtMs - PartStart, [.. look.Finds.Select(find => new SeenThing(
                find.Type, find.Certainty, find.Box.Left, find.Box.Top, find.Box.Width, find.Box.Height))]));
        await new FilmLookedConsumer(services.GetRequiredService<IServiceScopeFactory>())
            .HandleAsync(new FilmLooked(video, model, CheckedBy, film.Width, film.Height, [.. looks]), Token);
        return true;
    });

    private static Task CutAsync(EvidenceApp app, Guid video, PicturesWantedBody wanted) => app.UseAsync(async services =>
    {
        await new PicturesCutConsumer(services.GetRequiredService<IServiceScopeFactory>()).HandleAsync(
            new PicturesCut(video, CheckedBy, [.. wanted.Pictures.Select(picture => new CutPicture(picture.Id, "image/jpeg", 9))]),
            Token);
        return true;
    });

    private static async Task<IReadOnlyList<ReportView>> ReadReportsAsync(HttpClient staff) =>
        (await (await staff.GetAsync("/reports", Token)).ReadAsync<Page<ReportView>>()).Items;

    private static PicturesWantedBody[] ReadWanted(EvidenceApp app, Guid video) => [.. app.ReadAbout(video)
        .Where(sent => sent.Name == typeof(PicturesWanted).FullName)
        .Select(sent => JsonSerializer.Deserialize<PicturesWantedBody>(sent.Body, JsonSerializerOptions.Web)!)];

    private sealed record PicturesWantedBody(Guid UploadId, IReadOnlyList<PictureBody> Pictures);

    private sealed record PictureBody(Guid Id, long AtMs);
}
