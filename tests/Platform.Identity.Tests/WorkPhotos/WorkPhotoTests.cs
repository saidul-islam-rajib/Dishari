using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Platform.Application;
using Platform.Identity.Application.Access;
using Platform.Identity.Application.Checks;
using Platform.Identity.Application.Papers;
using Platform.Identity.Application.Riders;
using Platform.Identity.Application.WorkPhotos;
using Platform.Identity.Contracts.Events;
using Platform.Identity.Domain.Papers;
using Platform.Identity.Domain.People;
using Platform.Identity.Domain.Riders;
using Platform.Identity.Domain.Rules;
using Platform.Identity.Domain.WorkPhotos;
using Platform.Identity.Infrastructure.Persistence;
using Platform.Identity.Tests.Checks;
using Platform.Identity.Tests.Papers;
using Platform.Identity.Tests.Riders;
using Platform.Identity.Tests.Running;
using Platform.Persistence;
using Platform.ServiceDefaults.Http;
using Platform.Testing;

namespace Platform.Identity.Tests.WorkPhotos;

public sealed class WorkPhotoTests(Containers containers)
{
    private const string Own = "/rider/work-photo";
    private const string Team = "/admin/work-photos";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_rider_works_until_the_last_day_and_again_after_an_accepted_photo()
    {
        await using var app = Create();
        var (rider, team, account) = await CheckTests.ApprovedAsync(app);
        using var _ = rider;
        using var __ = team;
        var last = StandingTests.Today(app).AddDays(7);
        app.Heard!.Of<RiderProfileChanged>()[^1].GoodUntil.ShouldBe(last);
        var photo = await SeeAsync(rider);
        photo.ShouldBe(new OwnWorkPhoto(WorkPhotoState.None, last, last.AddDays(-1), false, true, false, null, null));

        await MoveAsync(app, 8);
        MayRide(app).ShouldBeFalse();
        (await SeeAsync(rider)).IsClosed.ShouldBeTrue();

        (await SendAsync(rider)).State.ShouldBe(WorkPhotoState.Waiting);
        MayRide(app).ShouldBeFalse();
        await AcceptAsync(team);

        app.Heard.Of<RiderProfileChanged>()[^1]
            .ShouldBe(new RiderProfileChanged(account, true, "Motorbike", 1, StandingTests.Today(app).AddDays(7), true, 3));
        var next = await SeeAsync(rider);
        (next.State, next.IsClosed, next.HasAgreed).ShouldBe((WorkPhotoState.Accepted, false, true));
    }

    [Fact]
    public async Task A_photo_sent_early_keeps_the_rider_at_work_while_it_is_checked()
    {
        await using var app = Create();
        var (rider, team, _) = await CheckTests.ApprovedAsync(app);
        using var __ = rider;
        using var ___ = team;

        await MoveAsync(app, 5);
        var picture = await PictureAsync(rider);
        (await rider.TryAsync(Own, new SendWorkPhoto(picture, true, null))).ShouldBe([WorkPhotoErrorCodes.TooEarly]);
        await MoveAsync(app, 1);
        await rider.DoAsync<OwnWorkPhotoAnswer>(Own, new SendWorkPhoto(picture, true, null));

        MayRide(app).ShouldBeTrue();
        app.Heard!.Of<RiderProfileChanged>().Count.ShouldBe(1);
        await MoveAsync(app, 2);
        MayRide(app).ShouldBeFalse();
    }

    [Fact]
    public async Task The_same_photo_sent_twice_is_taken_once_and_a_second_one_waits()
    {
        await using var app = Create();
        var (rider, team, _) = await CheckTests.ApprovedAsync(app);
        using var __ = rider;
        using var ___ = team;
        await MoveAsync(app, 7);
        var sent = new SendWorkPhoto(await PictureAsync(rider), true, null);

        (await rider.TryAsync(Own, sent with { Agrees = false })).ShouldBe([WorkPhotoErrorCodes.AgreementNeeded]);
        await rider.DoAsync<OwnWorkPhotoAnswer>(Own, sent);
        await rider.DoAsync<OwnWorkPhotoAnswer>(Own, sent);

        (await rider.TryAsync(Own, sent with { Picture = await PictureAsync(rider) })).ShouldBe([WorkPhotoErrorCodes.BeingChecked]);
        (await team.SeeAsync<WorkPhotoList>(Team)).Waiting.Count.ShouldBe(1);
    }

    [Fact]
    public async Task Another_person_on_the_photo_closes_work_at_once()
    {
        await using var app = Create();
        var (rider, team, _) = await CheckTests.ApprovedAsync(app);
        using var __ = rider;
        using var ___ = team;
        await MoveAsync(app, 6);
        await SendAsync(rider);

        await RefuseAsync(team, "other_person");

        MayRide(app).ShouldBeFalse();
        var photo = await SeeAsync(rider);
        (photo.State, photo.IsClosed, photo.Refusal).ShouldBe((WorkPhotoState.Refused, true, "other_person"));
        photo.SendFrom.ShouldBe(StandingTests.Today(app));
    }

    [Fact]
    public async Task A_wrong_refusal_is_answered_with_a_note_and_a_new_photo()
    {
        await using var app = Create();
        var (rider, team, _) = await CheckTests.ApprovedAsync(app);
        using var __ = rider;
        using var ___ = team;
        await MoveAsync(app, 6);
        await SendAsync(rider);
        await RefuseAsync(team, "no_helmet");
        MayRide(app).ShouldBeTrue();

        await rider.DoAsync<OwnWorkPhotoAnswer>(Own, new SendWorkPhoto(await PictureAsync(rider), false, "  My helmet   is black "));

        var row = (await team.SeeAsync<WorkPhotoList>(Team)).Waiting.ShouldHaveSingleItem();
        (row.Name, row.Vehicle, row.NeedsHelmet, row.Note, row.RefusedInARow)
            .ShouldBe(("Jamal Uddin", "Motorbike", true, "My helmet is black", 1));
        await AcceptAsync(team);
        var photo = await SeeAsync(rider);
        (photo.State, photo.Refusal).ShouldBe((WorkPhotoState.Accepted, null));
    }

    [Fact]
    public async Task A_photo_is_seen_beside_the_face_and_deleted_after_the_decision()
    {
        await using var app = Create();
        var (rider, team, account) = await CheckTests.ApprovedAsync(app);
        using var _ = rider;
        using var __ = team;
        await MoveAsync(app, 7);
        var loose = await PictureAsync(rider);
        var before = await CountPicturesAsync(app);
        await rider.DoAsync<OwnWorkPhotoAnswer>(Own, new SendWorkPhoto(loose, true, null));
        var row = (await team.SeeAsync<WorkPhotoList>(Team)).Waiting.Single();

        (await team.TryAsync($"{CheckTests.Path}/picture", new OpenPaperPicture(row.Picture))).ShouldBeEmpty();
        (await team.TryAsync($"{CheckTests.Path}/picture", new OpenPaperPicture(row.FacePicture!.Value))).ShouldBeEmpty();
        await CleanAsync(app, 2);
        (await CountPicturesAsync(app)).ShouldBe(before);
        await AcceptAsync(team);

        (await CountPicturesAsync(app)).ShouldBe(before - 1);
        (await team.TryAsync($"{Team}/accept", new AcceptWorkPhoto(account, row.Picture))).ShouldBe([WorkPhotoErrorCodes.Decided]);
    }

    [Fact]
    public async Task A_photo_can_not_be_used_as_a_paper_or_a_paper_as_a_photo()
    {
        await using var app = Create();
        var (rider, team, _) = await CheckTests.ApprovedAsync(app);
        using var __ = rider;
        using var ___ = team;
        using var other = RiderTests.SignIn(app);
        await MoveAsync(app, 7);
        var foreign = await PictureAsync(other);
        var picture = await PictureAsync(rider);
        var used = await app.UseAsync(async services =>
            (await services.GetRequiredService<IdentityContext>().Set<PaperPicture>().FirstAsync(one => one.PaperId != null, Token)).Id.Value);

        foreach (var wrong in new[] { used, foreign, Guid.NewGuid() })
        {
            (await rider.TryAsync(Own, new SendWorkPhoto(wrong, true, null))).ShouldBe([PaperErrorCodes.UnknownPicture]);
        }

        await rider.DoAsync<OwnWorkPhotoAnswer>(Own, new SendWorkPhoto(picture, true, null));
        (await rider.TryAsync(PaperTests.Path, PaperTests.Give("face", null, null, [new SidePicture(PaperSide.Front, picture)])))
            .ShouldBe([PaperErrorCodes.UnknownPicture]);
    }

    [Fact]
    public async Task A_person_who_can_not_use_the_check_works_without_it()
    {
        await using var app = Create();
        var (rider, team, account) = await CheckTests.ApprovedAsync(app);
        using var _ = rider;
        using var __ = team;
        await MoveAsync(app, 8);
        await SendAsync(rider);
        (await team.TryAsync($"{Team}/switch", new SwitchWorkPhoto(account, false, " "))).ShouldBe([RequestErrorCodes.Required]);

        var person = await team.DoAsync<PersonForTeam>($"{Team}/switch", new SwitchWorkPhoto(account, false, "Asked for another way"));

        person.Rider!.Work!.OffReason.ShouldBe("Asked for another way");
        MayRide(app).ShouldBeTrue();
        app.Heard!.Of<RiderProfileChanged>()[^1].GoodUntil.ShouldBe(new DateOnly(2030, 1, 1));
        (await rider.SeeAsync<OwnWorkPhotoAnswer>(Own)).Photo.ShouldBeNull();
        (await rider.TryAsync(Own, new SendWorkPhoto(await PictureAsync(rider), true, null))).ShouldBe([WorkPhotoErrorCodes.NotNeeded]);
        (await team.SeeAsync<WorkPhotoList>(Team)).Waiting.ShouldBeEmpty();
        await MoveAsync(app, 20);
        MayRide(app).ShouldBeTrue();

        person = await team.DoAsync<PersonForTeam>($"{Team}/switch", new SwitchWorkPhoto(account, true, "Agrees now"));
        person.Rider!.Work.ShouldBe(new WorkForTeam(WorkPhotoState.None, StandingTests.Today(app).AddDays(7), null));
    }

    [Fact]
    public async Task Switched_off_for_everybody_lets_all_work_and_switched_on_gives_time_again()
    {
        await using var app = Create();
        var (rider, team, _) = await CheckTests.ApprovedAsync(app);
        using var __ = rider;
        using var ___ = team;
        await MoveAsync(app, 8);
        await SendAsync(rider);
        MayRide(app).ShouldBeFalse();

        await app.SetAsync("work_photos.needed", "false");
        await StandingTests.WatchAsync(app);

        MayRide(app).ShouldBeTrue();
        (await rider.SeeAsync<OwnWorkPhotoAnswer>(Own)).Photo.ShouldBeNull();
        (await team.SeeAsync<WorkPhotoList>(Team)).Waiting.ShouldBeEmpty();
        await app.SetAsync("work_photos.needed", "true");
        await StandingTests.WatchAsync(app);
        MayRide(app).ShouldBeTrue();
        (await SeeAsync(rider)).GoodUntil.ShouldBe(StandingTests.Today(app).AddDays(7));
    }

    [Fact]
    public async Task Only_approved_riders_are_asked()
    {
        await using var app = Create();
        using var customer = app.SignIn();
        using var guest = app.CreateClient();
        var (rider, team, account) = await CheckTests.ApprovedAsync(app);
        using var _ = rider;
        using var __ = team;
        await team.DoAsync<PersonForTeam>($"{CheckTests.RiderPath}/stop", new StopRider(account, "Complaints"));

        foreach (var client in new[] { customer, rider })
        {
            (await client.SeeAsync<OwnWorkPhotoAnswer>(Own)).Photo.ShouldBeNull();
            (await client.TryAsync(Own, new SendWorkPhoto(Guid.NewGuid(), true, null))).ShouldBe([WorkPhotoErrorCodes.NotNeeded]);
        }

        (await guest.TrySeeAsync(Own)).ShouldNotBeEmpty();
    }

    [Fact]
    public async Task Only_the_team_decides_and_never_about_themselves()
    {
        await using var app = Create();
        var (rider, team, account) = await CheckTests.ApprovedAsync(app);
        using var _ = rider;
        using var __ = team;
        using var checker = app.SignIn(Permissions.CheckPapers);
        await MoveAsync(app, 7);
        await SendAsync(rider);
        var picture = (await checker.SeeAsync<WorkPhotoList>(Team)).Waiting.Single().Picture;

        (await rider.TrySeeAsync(Team)).ShouldNotBeEmpty();
        (await rider.TryAsync($"{Team}/accept", new AcceptWorkPhoto(account, picture))).ShouldNotBeEmpty();
        (await checker.TryAsync($"{Team}/switch", new SwitchWorkPhoto(account, false, "Why not"))).ShouldNotBeEmpty();
        (await checker.TryAsync($"{Team}/accept", new AcceptWorkPhoto(Guid.NewGuid(), picture))).ShouldBe([PersonErrorCodes.Unknown]);
        (await checker.TryAsync($"{Team}/refuse", new RefuseWorkPhoto(account, picture, "ugly", null)))
            .ShouldBe([WorkPhotoErrorCodes.UnknownRefusal]);
        (await checker.TryAsync($"{Team}/refuse", new RefuseWorkPhoto(account, picture, "other", " ")))
            .ShouldBe([RequestErrorCodes.Required]);
    }

    [Fact]
    public async Task A_member_who_rides_can_not_accept_their_own_photo()
    {
        await using var app = Create();
        using var team = CheckTests.Team(app);
        using var member = await CheckTests.SentAsync(app, Permissions.CheckPapers);
        var person = await CheckTests.AcceptAllAsync(team, await CheckTests.OpenFirstAsync(team));
        await team.DoAsync<PersonForTeam>($"{CheckTests.RiderPath}/approve", new ApproveRider(person.AccountId));
        await MoveAsync(app, 7);
        await SendAsync(member);
        var row = (await member.SeeAsync<WorkPhotoList>(Team)).Waiting.Single();

        (await member.TryAsync($"{Team}/accept", new AcceptWorkPhoto(row.AccountId, row.Picture))).ShouldBe([PersonErrorCodes.IsSelf]);
    }

    [Fact]
    public async Task The_download_holds_the_photo_days_and_no_other_persons()
    {
        await using var app = Create();
        var (rider, team, _) = await CheckTests.ApprovedAsync(app);
        using var __ = rider;
        using var ___ = team;
        await MoveAsync(app, 7);
        await SendAsync(rider);
        await RefuseAsync(team, "other", "Too far away");

        var parts = (await rider.SeeAsync<JsonElement>(OwnPartEndpoints.Path)).GetProperty("parts");

        parts.GetProperty("workPhotos")[0].GetProperty("refusalNote").GetString().ShouldBe("Too far away");
        (await team.SeeAsync<JsonElement>(OwnPartEndpoints.Path)).GetProperty("parts").GetProperty("workPhotos").GetArrayLength().ShouldBe(0);
    }

    private static bool MayRide(IdentityApp app) => app.Heard!.Of<RiderProfileChanged>()[^1].MayRide;

    private static async Task MoveAsync(IdentityApp app, int days)
    {
        app.Clock.Move(TimeSpan.FromDays(days));
        await StandingTests.WatchAsync(app);
    }

    private static async Task<OwnWorkPhoto> SeeAsync(HttpClient rider) => (await rider.SeeAsync<OwnWorkPhotoAnswer>(Own)).Photo!;

    private static Task<Guid> PictureAsync(HttpClient rider) => PaperTests.KeepAsync(rider, PaperTests.Picture("helmet"));

    private static async Task<OwnWorkPhoto> SendAsync(HttpClient rider) =>
        (await rider.DoAsync<OwnWorkPhotoAnswer>(Own, new SendWorkPhoto(await PictureAsync(rider), true, null))).Photo!;

    private static async Task AcceptAsync(HttpClient team)
    {
        var row = (await team.SeeAsync<WorkPhotoList>(Team)).Waiting.Single();
        (await team.TryAsync($"{Team}/accept", new AcceptWorkPhoto(row.AccountId, row.Picture))).ShouldBeEmpty();
    }

    private static async Task RefuseAsync(HttpClient team, string refusal, string? note = null)
    {
        var row = (await team.SeeAsync<WorkPhotoList>(Team)).Waiting.Single();
        (await team.TryAsync($"{Team}/refuse", new RefuseWorkPhoto(row.AccountId, row.Picture, refusal, note))).ShouldBeEmpty();
    }

    private static Task<int> CountPicturesAsync(IdentityApp app) => app.UseAsync(services =>
        services.GetRequiredService<IdentityContext>().Set<PaperPicture>().CountAsync(Token));

    private static Task<bool> CleanAsync(IdentityApp app, int days)
    {
        app.Clock.Move(TimeSpan.FromDays(days));
        return app.UseAsync(async services =>
        {
            foreach (var cleaner in services.GetServices<ICleaner>())
            {
                await cleaner.CleanAsync(Token);
            }

            return true;
        });
    }

    private IdentityApp Create() => new(containers) { Heard = new HeardEvents() };
}
