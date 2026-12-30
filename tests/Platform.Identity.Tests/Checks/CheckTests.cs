using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Platform.Application;
using Platform.Identity.Application.Access;
using Platform.Identity.Application.Checks;
using Platform.Identity.Application.Lessons;
using Platform.Identity.Application.Papers;
using Platform.Identity.Application.Riders;
using Platform.Identity.Domain.Papers;
using Platform.Identity.Domain.People;
using Platform.Identity.Domain.Riders;
using Platform.Identity.Domain.Rules;
using Platform.Identity.Infrastructure.Persistence;
using Platform.Identity.Tests.Lessons;
using Platform.Identity.Tests.Papers;
using Platform.Identity.Tests.Riders;
using Platform.Identity.Tests.Running;
using Platform.Testing;

namespace Platform.Identity.Tests.Checks;

public sealed class CheckTests(Containers containers)
{
    internal const string Path = "/admin/papers";
    internal const string RiderPath = "/admin/riders";
    internal const string Send = "/rider/send";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_rider_with_every_paper_accepted_is_approved()
    {
        await using var app = new IdentityApp(containers);
        using var team = Team(app);
        using var rider = await SentAsync(app);

        var row = (await team.SeeAsync<IReadOnlyList<CheckRow>>(Path)).ShouldHaveSingleItem();
        (row.Name, row.Vehicle, row.City, row.State, row.Papers).ShouldBe(("Jamal Uddin", "Motorbike", "Dhaka", RiderState.Waiting, 6));
        var person = await OpenAsync(team, row.AccountId);
        person.Rider!.CanBeApproved.ShouldBeFalse();
        person.Rider.Vehicles.ShouldHaveSingleItem().OthersWithPlate.ShouldBe(0);
        person.Papers.Single(paper => paper.Kind == "driving_licence").Number.ShouldBe(PaperTests.LicenceNumber);
        (await team.TryAsync($"{RiderPath}/approve", new ApproveRider(row.AccountId))).ShouldBe([RiderErrorCodes.PapersOpen]);

        (await AcceptAllAsync(team, person)).Rider!.CanBeApproved.ShouldBeTrue();
        (await team.DoAsync<PersonForTeam>($"{RiderPath}/approve", new ApproveRider(row.AccountId))).Rider!.State.ShouldBe(RiderState.Approved);

        (await team.SeeAsync<IReadOnlyList<CheckRow>>(Path)).ShouldBeEmpty();
        (await RoomAsync(rider)).State.ShouldBe(RiderState.Approved);
        (await team.TryAsync($"{RiderPath}/approve", new ApproveRider(row.AccountId))).ShouldBe([RiderErrorCodes.WrongState]);
    }

    [Fact]
    public async Task Riders_are_found_by_state_and_number_plate_and_shown_in_pages()
    {
        await using var app = new IdentityApp(containers);
        using var team = Team(app);
        using var first = await RiderTests.OpenAsync(app);
        using var second = await RiderTests.OpenAsync(app);
        using var third = await SentAsync(app);
        await first.DoAsync<OwnRider>(RiderTests.Vehicles, RiderTests.Bike() with { Plate = "Dhaka Metro HA 55-0001" });

        var top = await team.SeeAsync<Page<RiderRow>>($"{RiderPath}?size=2");
        var rest = await team.SeeAsync<Page<RiderRow>>($"{RiderPath}?size=2&after={top.Items[^1].AccountId}");

        (top.Items.Count, top.HasMore, rest.Items.Count, rest.HasMore).ShouldBe((2, true, 1, false));
        top.Items.Concat(rest.Items).Select(row => row.AccountId).Distinct().Count().ShouldBe(3);
        (await team.SeeAsync<Page<RiderRow>>($"{RiderPath}?state=Waiting")).Items.ShouldHaveSingleItem().Plate.ShouldBe("Dhaka Metro LA 21-4587");
        var found = (await team.SeeAsync<Page<RiderRow>>($"{RiderPath}?plate=dhaka%20metro%20ha%2055%200001")).Items.ShouldHaveSingleItem();
        (found.Name, found.Vehicle, found.State, found.MayRide).ShouldBe(("Jamal Uddin", "Motorbike", RiderState.Open, false));
        (await team.SeeAsync<Page<RiderRow>>($"{RiderPath}?plate=nothing")).Items.ShouldBeEmpty();
        (await team.TrySeeAsync($"{RiderPath}?size=1000")).ShouldNotBeEmpty();
        (await first.TrySeeAsync(RiderPath)).ShouldNotBeEmpty();
    }

    [Fact]
    public async Task Nothing_is_sent_before_every_step_is_done()
    {
        await using var app = new IdentityApp(containers);
        using var customer = app.SignIn();
        using var rider = await RiderTests.OpenAsync(app);

        (await customer.TryAsync(Send, new SendRider())).ShouldBe([RiderErrorCodes.Unknown]);
        (await rider.TryAsync(Send, new SendRider())).ShouldBe([RiderErrorCodes.NotReady]);
        await rider.DoAsync<OwnRider>(RiderTests.Vehicles, RiderTests.Bike());
        await GiveAllAsync(app, rider, "1111111111");
        (await rider.TryAsync(Send, new SendRider())).ShouldBe([RiderErrorCodes.NotReady]);
        await rider.DoAsync<LessonResult>(LessonTests.Path, new AnswerLesson(LessonTests.Answers(app)));
        (await rider.DoAsync<OwnRider>(Send, new SendRider())).State.ShouldBe(RiderState.Waiting);
        (await rider.TryAsync(Send, new SendRider())).ShouldBe([RiderErrorCodes.WrongState]);
        (await rider.TryAsync(RiderTests.Path, new SaveRider("Dhaka", "Jamal Uddin", null))).ShouldBe([RiderErrorCodes.BeingChecked]);
    }

    [Fact]
    public async Task A_refused_paper_shows_its_reason_and_can_be_replaced()
    {
        await using var app = new IdentityApp(containers);
        using var team = Team(app);
        using var rider = await SentAsync(app);
        var person = await OpenFirstAsync(team);
        var licence = Find(person, "driving_licence");
        var refuse = new RefusePaper(person.AccountId, licence, "unclear", " ");

        (await team.TryAsync($"{Path}/refuse", refuse with { Refusal = "ugly" })).ShouldBe([RuleErrorCodes.UnknownRefusal]);
        (await team.TryAsync($"{Path}/refuse", refuse with { Refusal = "other" })).ShouldBe([RequestErrorCodes.Required]);
        (await team.TryAsync($"{Path}/refuse", refuse with { Note = new string('a', RefusePaperValidator.LongestNote + 1) }))
            .ShouldBe([RequestErrorCodes.TooLong]);
        await team.DoAsync<PersonForTeam>($"{Path}/refuse", refuse with { Refusal = "other", Note = " Wrong year. " });

        var refused = (await RoomAsync(rider)).Papers.Single(paper => paper.Kind == "driving_licence");
        refused.Refusal.ShouldBe(new PaperRefusal("other", "Wrong year."));
        app.Clock.Move(TimeSpan.FromMinutes(1));
        await rider.DoAsync<OwnRider>(PaperTests.Path, await PaperTests.LicenceAsync(rider));
        (await rider.TryAsync(PaperTests.Path, await PaperTests.LicenceAsync(rider))).ShouldBe([RiderErrorCodes.BeingChecked]);

        var again = await OpenAsync(team, person.AccountId);
        again.Papers.Count(paper => paper.Kind == "driving_licence").ShouldBe(1);
        (await AcceptAllAsync(team, again)).Rider!.CanBeApproved.ShouldBeTrue();
    }

    [Fact]
    public async Task Two_members_can_not_decide_the_same_paper()
    {
        await using var app = new IdentityApp(containers);
        using var one = Team(app);
        using var two = Team(app);
        using var rider = await SentAsync(app);
        var person = await OpenFirstAsync(one);
        var licence = Find(person, "driving_licence");

        var answers = await Task.WhenAll(
            one.TryAsync($"{Path}/accept", new AcceptPaper(person.AccountId, licence, null)),
            two.TryAsync($"{Path}/refuse", new RefusePaper(person.AccountId, licence, "unclear", null)));

        answers.Count(codes => codes.Length == 0).ShouldBe(1);
        answers.Single(codes => codes.Length > 0).ShouldBe([PaperErrorCodes.Decided]);
    }

    [Fact]
    public async Task Nobody_checks_their_own_papers()
    {
        await using var app = new IdentityApp(containers);
        using var rider = await SentAsync(app, Permissions.CheckPapers, Permissions.DecideRiders);
        var own = (await rider.SeeAsync<IReadOnlyList<CheckRow>>(Path)).ShouldHaveSingleItem().AccountId;
        var room = await RoomAsync(rider);
        var paper = room.Papers[0];

        (await rider.TryAsync($"{Path}/open", new OpenPapers(own))).ShouldBe([PersonErrorCodes.IsSelf]);
        (await rider.TryAsync($"{Path}/accept", new AcceptPaper(own, paper.Id, null))).ShouldBe([PersonErrorCodes.IsSelf]);
        (await rider.TryAsync($"{Path}/refuse", new RefusePaper(own, paper.Id, "unclear", null))).ShouldBe([PersonErrorCodes.IsSelf]);
        (await rider.TryAsync($"{Path}/mark", new MarkWoman(own, true))).ShouldBe([PersonErrorCodes.IsSelf]);
        (await rider.TryAsync($"{RiderPath}/approve", new ApproveRider(own))).ShouldBe([PersonErrorCodes.IsSelf]);
        var picture = await PictureOfAsync(app, paper.Id);
        (await rider.TryAsync($"{Path}/picture", new OpenPaperPicture(picture))).ShouldBe([PersonErrorCodes.IsSelf]);
    }

    [Fact]
    public async Task A_picture_opens_only_for_the_team_and_only_once_it_belongs_to_a_paper()
    {
        await using var app = new IdentityApp(containers);
        using var team = Team(app);
        using var stranger = app.SignIn();
        using var rider = await SentAsync(app);
        var picture = (await OpenFirstAsync(team)).Papers.Single(paper => paper.Kind == "face").Pictures[0].Picture;
        var loose = await PaperTests.KeepAsync(rider, PaperTests.Picture("loose"));

        using var seen = await team.PostAsJsonAsync($"{Path}/picture", new OpenPaperPicture(picture), Token);

        (await seen.Content.ReadAsByteArrayAsync(Token)).ShouldBe(PaperTests.Picture("face Front"));
        seen.Headers.CacheControl!.NoStore.ShouldBeTrue();
        (await team.TryAsync($"{Path}/picture", new OpenPaperPicture(loose))).ShouldBe([PaperErrorCodes.UnknownPicture]);
        (await stranger.TryAsync($"{Path}/picture", new OpenPaperPicture(picture))).ShouldBe([RequestErrorCodes.NotAllowed]);
        (await stranger.TrySeeAsync(Path)).ShouldBe([RequestErrorCodes.NotAllowed]);
        (await team.TryAsync($"{Path}/open", new OpenPapers(Guid.CreateVersion7()))).ShouldBe([PersonErrorCodes.Unknown]);
    }

    [Fact]
    public async Task One_national_id_serves_one_account_and_a_shared_plate_is_pointed_out()
    {
        await using var app = new IdentityApp(containers);
        using var team = Team(app);
        using var first = await SentAsync(app);
        var one = await OpenFirstAsync(team);
        using var second = await SentAsync(app);
        var two = await OpenAsync(team, (await team.SeeAsync<IReadOnlyList<CheckRow>>(Path)).Single(row => row.AccountId != one.AccountId).AccountId);
        two.Rider!.Vehicles.ShouldHaveSingleItem().OthersWithPlate.ShouldBe(1);
        two.Papers.Single(paper => paper.Kind == "national_id").OthersWithNumber.ShouldBe(1);

        await team.DoAsync<PersonForTeam>($"{Path}/accept", new AcceptPaper(one.AccountId, Find(one, "national_id"), null));

        (await team.TryAsync($"{Path}/accept", new AcceptPaper(two.AccountId, Find(two, "national_id"), null)))
            .ShouldBe([PaperErrorCodes.HeldElsewhere]);
    }

    [Fact]
    public async Task A_name_is_fixed_while_a_national_id_proves_it()
    {
        await using var app = new IdentityApp(containers);
        using var team = Team(app);
        using var rider = await SentAsync(app);
        await AcceptAllAsync(team, await OpenFirstAsync(team));
        await team.DoAsync<PersonForTeam>($"{RiderPath}/approve", new ApproveRider(await FirstPersonAsync(app)));

        (await rider.TryAsync(RiderTests.Path, new SaveRider("Dhaka", "Another Name", null))).ShouldBe([PersonErrorCodes.NameFixed]);
        (await rider.DoAsync<OwnRider>(RiderTests.Path, new SaveRider("Dhaka", " Jamal  Uddin ", "ab12"))).InvitedBy.ShouldBe("AB12");
    }

    [Fact]
    public async Task A_renewed_paper_takes_the_place_of_the_accepted_one_and_the_last_day_can_be_corrected()
    {
        await using var app = new IdentityApp(containers);
        using var team = Team(app);
        using var rider = await SentAsync(app);
        var person = await OpenFirstAsync(team);
        await AcceptAllAsync(team, person);
        await team.DoAsync<PersonForTeam>($"{RiderPath}/approve", new ApproveRider(person.AccountId));
        app.Clock.Move(TimeSpan.FromMinutes(1));
        await rider.DoAsync<OwnRider>(PaperTests.Path, await PaperTests.LicenceAsync(rider, "DK0099999CL0009"));
        await rider.DoAsync<OwnRider>(PaperTests.Path, await GiveAsync(app, rider, "national_id", null, "1234567890"));
        (await team.SeeAsync<IReadOnlyList<CheckRow>>(Path)).ShouldHaveSingleItem().Papers.ShouldBe(2);
        var room = await RoomAsync(rider);
        room.Steps.Single(step => step.Paper == "driving_licence").HasNewer.ShouldBeTrue();

        var licence = room.Papers.Single(paper => paper.Kind == "driving_licence" && paper.State == PaperState.Waiting).Id;
        var id = room.Papers.Single(paper => paper.Kind == "national_id" && paper.State == PaperState.Waiting).Id;
        var accept = new AcceptPaper(person.AccountId, licence, new DateOnly(2020, 1, 1));
        (await team.TryAsync($"{Path}/accept", accept)).ShouldBe([PaperErrorCodes.Ended]);
        await team.DoAsync<PersonForTeam>($"{Path}/accept", accept with { LastDay = new DateOnly(2031, 5, 5) });
        var after = await team.DoAsync<PersonForTeam>($"{Path}/accept", new AcceptPaper(person.AccountId, id, null));

        after.Papers.Single(paper => paper.Kind == "driving_licence").LastDay.ShouldBe(new DateOnly(2031, 5, 5));
        after.Papers.Count.ShouldBe(6);
        after.Rider!.State.ShouldBe(RiderState.Approved);
    }

    [Fact]
    public async Task A_refused_rider_can_send_again_and_a_stopped_one_can_be_let_back()
    {
        await using var app = new IdentityApp(containers);
        using var team = Team(app);
        using var rider = await SentAsync(app);
        var person = await OpenFirstAsync(team);
        var account = person.AccountId;

        (await team.TryAsync($"{RiderPath}/refuse", new RefuseRider(account, " "))).ShouldBe([RequestErrorCodes.Required]);
        (await team.TryAsync($"{RiderPath}/stop", new StopRider(account, "Test"))).ShouldBe([RiderErrorCodes.WrongState]);
        await team.DoAsync<PersonForTeam>($"{RiderPath}/refuse", new RefuseRider(account, "Under 18"));
        (await team.SeeAsync<IReadOnlyList<CheckRow>>(Path)).ShouldBeEmpty();
        var room = await RoomAsync(rider);
        (room.State, room.Reason).ShouldBe((RiderState.Refused, "Under 18"));
        (await rider.DoAsync<OwnRider>(Send, new SendRider())).Reason.ShouldBeNull();

        await AcceptAllAsync(team, await OpenAsync(team, account));
        await team.DoAsync<PersonForTeam>($"{RiderPath}/approve", new ApproveRider(account));
        (await team.DoAsync<PersonForTeam>($"{RiderPath}/stop", new StopRider(account, "Complaints"))).Rider!.Reason.ShouldBe("Complaints");
        (await rider.TryAsync(Send, new SendRider())).ShouldBe([RiderErrorCodes.WrongState]);
        (await team.DoAsync<PersonForTeam>($"{RiderPath}/resume", new ResumeRider(account, "Settled"))).Rider!.State.ShouldBe(RiderState.Approved);
    }

    [Fact]
    public async Task Checking_papers_and_deciding_on_riders_are_two_permissions()
    {
        await using var app = new IdentityApp(containers);
        using var checker = app.SignIn(Permissions.CheckPapers);
        using var decider = app.SignIn(Permissions.DecideRiders);
        using var rider = await SentAsync(app);
        var person = await OpenFirstAsync(checker);

        (await checker.TryAsync($"{RiderPath}/approve", new ApproveRider(person.AccountId))).ShouldBe([RequestErrorCodes.NotAllowed]);
        (await decider.TryAsync($"{Path}/open", new OpenPapers(person.AccountId))).ShouldBe([RequestErrorCodes.NotAllowed]);
        (await checker.DoAsync<PersonForTeam>($"{Path}/mark", new MarkWoman(person.AccountId, true))).IsWoman.ShouldBe(true);
        (await checker.SeeAsync<PaperWords>($"{Path}/words")).Refusals.ShouldContain(reason => reason.NeedsNote);
    }

    internal static HttpClient Team(IdentityApp app) => app.SignIn(Permissions.CheckPapers, Permissions.DecideRiders);

    internal static async Task<(HttpClient Rider, HttpClient Team, Guid Account)> ApprovedAsync(IdentityApp app, DateOnly? lastDay = null)
    {
        var team = Team(app);
        var rider = await SentAsync(app);
        var person = await OpenFirstAsync(team);
        await team.DoAsync<PersonForTeam>($"{Path}/mark", new MarkWoman(person.AccountId, true));

        foreach (var paper in person.Papers)
        {
            var last = paper.Kind == "driving_licence" ? lastDay : null;
            await team.DoAsync<PersonForTeam>($"{Path}/accept", new AcceptPaper(person.AccountId, paper.Id, last));
        }

        await team.DoAsync<PersonForTeam>($"{RiderPath}/approve", new ApproveRider(person.AccountId));
        return (rider, team, person.AccountId);
    }

    internal static async Task<HttpClient> SentAsync(IdentityApp app, params string[] permissions)
    {
        var rider = RiderTests.SignIn(app, permissions);
        await rider.DoAsync<OwnRider>(RiderTests.Path, new SaveRider("Dhaka", "Jamal Uddin", null));
        await rider.DoAsync<OwnRider>(RiderTests.Vehicles, RiderTests.Bike());
        await GiveAllAsync(app, rider, "1234567890");
        await rider.DoAsync<LessonResult>(LessonTests.Path, new AnswerLesson(LessonTests.Answers(app)));
        await rider.DoAsync<OwnRider>(Send, new SendRider());
        return rider;
    }

    internal static async Task<PersonForTeam> OpenFirstAsync(HttpClient team) =>
        await OpenAsync(team, (await team.SeeAsync<IReadOnlyList<CheckRow>>(Path))[0].AccountId);

    internal static Task<PersonForTeam> OpenAsync(HttpClient team, Guid account) =>
        team.DoAsync<PersonForTeam>($"{Path}/open", new OpenPapers(account));

    internal static async Task<PersonForTeam> AcceptAllAsync(HttpClient team, PersonForTeam person)
    {
        foreach (var paper in person.Papers.Where(paper => paper.State == PaperState.Waiting))
        {
            person = await team.DoAsync<PersonForTeam>($"{Path}/accept", new AcceptPaper(person.AccountId, paper.Id, null));
        }

        return person;
    }

    internal static async Task<OwnRider> RoomAsync(HttpClient rider) => (await rider.SeeAsync<OwnRiderAnswer>(RiderTests.Path)).Rider!;

    internal static async Task<GivePaper> GiveAsync(
        IdentityApp app, HttpClient rider, string paper, Guid? vehicle, string nationalId, DateOnly? lastDay = null)
    {
        var kind = app.Services.GetRequiredService<Application.Rules.IPaperCatalog>().Find(paper)!;
        var pictures = new List<SidePicture?>();

        foreach (var side in kind.Pictures)
        {
            pictures.Add(new SidePicture(side, await PaperTests.KeepAsync(rider, PaperTests.Picture($"{paper} {side}"))));
        }

        var number = paper switch
        {
            _ when kind.Number is null => null,
            "national_id" => nationalId,
            _ => PaperTests.LicenceNumber,
        };
        return PaperTests.Give(paper, number, kind.HasLastDay ? lastDay ?? new DateOnly(2030, 1, 1) : null, pictures) with
        {
            VehicleId = kind.Of == PaperOwner.Vehicle ? vehicle : null,
        };
    }

    private static async Task GiveAllAsync(IdentityApp app, HttpClient rider, string nationalId)
    {
        var room = await RoomAsync(rider);

        foreach (var step in room.Steps)
        {
            await rider.DoAsync<OwnRider>(
                PaperTests.Path, await GiveAsync(app, rider, step.Paper, room.Vehicles[0].Id, nationalId));
        }
    }

    private static Guid Find(PersonForTeam person, string kind) => person.Papers.Single(paper => paper.Kind == kind).Id;

    private static Task<Guid> PictureOfAsync(IdentityApp app, Guid paper) => app.UseAsync(async services =>
        (await services.GetRequiredService<IdentityContext>().Set<PaperPicture>()
            .FirstAsync(picture => picture.PaperId == new PaperId(paper), Token)).Id.Value);

    private static Task<Guid> FirstPersonAsync(IdentityApp app) => app.UseAsync(async services =>
        (await services.GetRequiredService<IdentityContext>().Set<Person>().SingleAsync(Token)).Id.Value);
}
