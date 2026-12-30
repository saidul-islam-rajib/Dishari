using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Platform.Identity.Application.Checks;
using Platform.Identity.Application.Papers;
using Platform.Identity.Application.Riders;
using Platform.Identity.Application.Rules;
using Platform.Identity.Contracts.Events;
using Platform.Identity.Domain.Papers;
using Platform.Identity.Domain.Rules;
using Platform.Identity.Infrastructure.Riders;
using Platform.Identity.Tests.Checks;
using Platform.Identity.Tests.Papers;
using Platform.Identity.Tests.Running;

namespace Platform.Identity.Tests.Riders;

public sealed class StandingTests(Containers containers)
{
    private const string Rules = "/admin/paper-rules";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task An_approved_rider_is_told_to_the_other_services_once()
    {
        await using var app = Create();
        var (rider, team, account) = await ApprovedAsync(app);
        using var _ = rider;
        using var __ = team;

        app.Heard!.Of<RiderProfileChanged>().ShouldHaveSingleItem()
            .ShouldBe(new RiderProfileChanged(account, true, "Motorbike", 1, new DateOnly(2030, 1, 1), true, 1));
        app.Heard.Of<PersonChecked>().ShouldHaveSingleItem().ShouldBe(new PersonChecked(account, true, true, 1));
        app.Heard.KeysOf<RiderProfileChanged>().ShouldBe([account.ToString()]);

        await WatchAsync(app);
        await rider.DoAsync<OwnRider>(RiderTests.Path, new SaveRider("Dhaka", "Jamal Uddin", "ab12"));
        app.Heard.Of<RiderProfileChanged>().Count.ShouldBe(1);
    }

    [Fact]
    public async Task A_stopped_rider_and_one_let_back_are_told_at_once()
    {
        await using var app = Create();
        var (rider, team, account) = await ApprovedAsync(app);
        using var _ = rider;
        using var __ = team;

        await team.DoAsync<PersonForTeam>($"{CheckTests.RiderPath}/stop", new StopRider(account, "Complaints"));
        app.Heard!.Of<RiderProfileChanged>()[^1].ShouldBe(new RiderProfileChanged(account, false, null, 0, null, null, 2));
        await team.DoAsync<PersonForTeam>($"{CheckTests.RiderPath}/resume", new ResumeRider(account, "Settled"));
        app.Heard.Of<RiderProfileChanged>().Select(change => (change.MayRide, change.Version)).ShouldBe([(true, 1), (false, 2), (true, 3)]);
        app.Heard.Of<PersonChecked>().Count.ShouldBe(1);
    }

    [Fact]
    public async Task A_paper_works_through_its_last_day_and_not_the_day_after()
    {
        await using var app = Create();
        var today = Today(app);
        var (rider, team, account) = await ApprovedAsync(app, today.AddDays(1));
        using var _ = rider;
        using var __ = team;
        app.Heard!.Of<RiderProfileChanged>()[0].GoodUntil.ShouldBe(today.AddDays(1));

        app.Clock.Move(TimeSpan.FromDays(1));
        await WatchAsync(app);
        app.Heard.Of<RiderProfileChanged>().Count.ShouldBe(1);
        app.Clock.Move(TimeSpan.FromDays(1));
        await WatchAsync(app);
        await WatchAsync(app);

        app.Heard.Of<RiderProfileChanged>().Select(change => change.MayRide).ShouldBe([true, false]);
        (await CheckTests.RoomAsync(rider)).Steps.Single(step => step.Paper == "driving_licence").State.ShouldBe(StepState.Ended);
        await rider.DoAsync<OwnRider>(PaperTests.Path, await PaperTests.LicenceAsync(rider));
        await CheckTests.AcceptAllAsync(team, await CheckTests.OpenAsync(team, account));
        app.Heard.Of<RiderProfileChanged>()[^1].ShouldBe(new RiderProfileChanged(account, true, "Motorbike", 1, new DateOnly(2030, 1, 1), true, 3));
    }

    [Fact]
    public async Task A_new_need_for_a_paper_stops_riders_only_from_its_day()
    {
        await using var app = Create();
        var (rider, team, account) = await ApprovedAsync(app);
        using var _ = rider;
        using var __ = team;
        using var admin = app.SignIn(Application.Access.Permissions.ViewRules, Application.Access.Permissions.ChangeRules);
        var bike = (await admin.SeeAsync<PaperRules>(Rules)).Vehicles.Single(rule => rule.Needs.Vehicle == "Motorbike");
        var from = Today(app).AddDays(10);
        app.Clock.Move(TimeSpan.FromMinutes(1));

        await admin.DoAsync<CurrentNeeds>(Rules, new ChangePaperRule
        {
            Vehicle = "Motorbike",
            Seats = 2,
            IsOffered = true,
            Papers = [.. bike.Needs.Papers, new PaperNeed("insurance", from)],
            Version = bike.Version,
            Reason = "New law",
        });
        await WatchAsync(app);

        app.Heard!.Of<RiderProfileChanged>()[^1].ShouldBe(new RiderProfileChanged(account, true, "Motorbike", 2, from.AddDays(-1), true, 2));
        app.Clock.Move(TimeSpan.FromDays(10));
        await WatchAsync(app);
        app.Heard.Of<RiderProfileChanged>()[^1].MayRide.ShouldBeFalse();
    }

    [Fact]
    public async Task Nothing_is_told_about_a_rider_who_was_never_approved()
    {
        await using var app = Create();
        using var team = CheckTests.Team(app);
        using var rider = await CheckTests.SentAsync(app);
        var person = await CheckTests.OpenFirstAsync(team);

        await team.DoAsync<PersonForTeam>($"{CheckTests.RiderPath}/refuse", new RefuseRider(person.AccountId, "Under 18"));
        await WatchAsync(app);

        app.Heard!.Of<RiderProfileChanged>().ShouldBeEmpty();
        app.Heard.Of<PersonChecked>().ShouldBeEmpty();
    }

    [Fact]
    public async Task Only_the_national_id_proves_a_person()
    {
        await using var app = Create();
        using var team = CheckTests.Team(app);
        using var rider = await CheckTests.SentAsync(app);
        var person = await CheckTests.OpenFirstAsync(team);

        foreach (var paper in person.Papers.Where(paper => paper.Kind != "national_id"))
        {
            await team.DoAsync<PersonForTeam>($"{CheckTests.Path}/accept", new AcceptPaper(person.AccountId, paper.Id, null));
        }

        app.Heard!.Of<PersonChecked>().ShouldBeEmpty();
        await CheckTests.AcceptAllAsync(team, await CheckTests.OpenAsync(team, person.AccountId));
        app.Heard.Of<PersonChecked>().ShouldHaveSingleItem().IsChecked.ShouldBeTrue();
    }

    [Fact]
    public async Task Another_vehicle_without_papers_can_not_be_used_for_work()
    {
        await using var app = Create();
        var (rider, team, _) = await ApprovedAsync(app);
        using var __ = rider;
        using var ___ = team;
        var car = RiderTests.Bike() with { Kind = "Car", Plate = "Dhaka Metro GA 11-2222" };
        await rider.DoAsync<OwnRider>(RiderTests.Vehicles, car);
        app.Heard!.Of<RiderProfileChanged>().Count.ShouldBe(1);

        await rider.DoAsync<OwnRider>($"{RiderTests.Vehicles}/use", new UseVehicle(car.Id));

        app.Heard.Of<RiderProfileChanged>()[^1].MayRide.ShouldBeFalse();
    }

    private static DateOnly Today(IdentityApp app) => DateOnly.FromDateTime(app.Clock.GetUtcNow().AddHours(6).DateTime);

    private static Task WatchAsync(IdentityApp app) =>
        app.Services.GetServices<IHostedService>().OfType<StandingWatch>().Single().RunOnceAsync(Token);

    private IdentityApp Create() => new(containers) { Heard = new HeardEvents() };

    private static async Task<(HttpClient Rider, HttpClient Team, Guid Account)> ApprovedAsync(IdentityApp app, DateOnly? lastDay = null)
    {
        var team = CheckTests.Team(app);
        var rider = await CheckTests.SentAsync(app);
        var person = await CheckTests.OpenFirstAsync(team);
        await team.DoAsync<PersonForTeam>($"{CheckTests.Path}/mark", new MarkWoman(person.AccountId, true));

        foreach (var paper in person.Papers)
        {
            var last = paper.Kind == "driving_licence" ? lastDay : null;
            await team.DoAsync<PersonForTeam>($"{CheckTests.Path}/accept", new AcceptPaper(person.AccountId, paper.Id, last));
        }

        await team.DoAsync<PersonForTeam>($"{CheckTests.RiderPath}/approve", new ApproveRider(person.AccountId));
        return (rider, team, person.AccountId);
    }
}
