using Microsoft.Extensions.DependencyInjection;
using Platform.Application;
using Platform.Dangers;
using Platform.Identity.Contracts.Events;
using Platform.Rides.Application;
using Platform.Rides.Application.Access;
using Platform.Rides.Application.Work;
using Platform.Rides.Domain.Work;
using Platform.Rides.Tests.Running;
using Platform.Testing;

namespace Platform.Rides.Tests.Work;

public sealed class WorkTests(Containers containers)
{
    private const string Path = "/work";
    private const string Notices = "/admin/ride-notices";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Only_a_person_with_accepted_papers_goes_online()
    {
        await using var app = new RidesApp(containers);
        using var person = app.SignInWithAccount(out var account);
        (await person.SeeAsync<OwnWork>(Path)).State.ShouldBe(WorkState.NotAllowed);
        (await person.TryAsync($"{Path}/online", new { })).ShouldBe([WorkErrorCodes.NotAllowed]);
        (await person.DoAsync<OwnWork>($"{Path}/offline", new { })).State.ShouldBe(WorkState.NotAllowed);

        await app.LearnRiderAsync(account);
        (await person.SeeAsync<OwnWork>(Path)).ShouldBe(
            new OwnWork(WorkState.Offline, null, Town.Bike, 0, null, new WorkChoices(), false, null, 2));
        (await person.DoAsync<OwnWork>($"{Path}/online", new { })).State.ShouldBe(WorkState.Online);
        (await person.DoAsync<OwnWork>($"{Path}/offline", new { })).State.ShouldBe(WorkState.Offline);
    }

    [Fact]
    public async Task Papers_that_end_while_online_end_the_work()
    {
        await using var app = new RidesApp(containers);
        using var person = app.SignInWithAccount(out var account);
        await app.LearnRiderAsync(account);
        await person.DoAsync<OwnWork>($"{Path}/online", new { });
        await app.LearnRiderAsync(account, mayRide: false);
        (await person.SeeAsync<OwnWork>(Path)).State.ShouldBe(WorkState.NotAllowed);
        (await person.TryAsync($"{Path}/still-online", new { })).ShouldBe([WorkErrorCodes.NotOnline]);
    }

    [Fact]
    public async Task The_last_phone_that_went_online_is_the_one_that_counts()
    {
        await using var app = new RidesApp(containers);
        using var first = app.SignInWithAccount(out var account);
        await app.LearnRiderAsync(account);
        using var second = app.CreateClient();
        PretendSignIn.AddPhone(second, account);
        await first.DoAsync<OwnWork>($"{Path}/online", new { });
        (await first.DoAsync<OwnWork>($"{Path}/still-online", new { })).State.ShouldBe(WorkState.Online);
        await second.DoAsync<OwnWork>($"{Path}/online", new { });
        (await first.TryAsync($"{Path}/still-online", new { })).ShouldBe([WorkErrorCodes.OtherPhone]);
        (await second.TryAsync($"{Path}/still-online", new { })).ShouldBeEmpty();
    }

    [Fact]
    public async Task After_long_hours_the_rider_rests_first()
    {
        await using var app = new RidesApp(containers);
        using var person = app.SignInWithAccount(out var account);
        await app.LearnRiderAsync(account);
        await Town.SetAsync(app, RideSettings.WarnHours, "1");
        await Town.SetAsync(app, RideSettings.MostHours, "2");
        await person.DoAsync<OwnWork>($"{Path}/online", new { });
        app.Clock.Move(TimeSpan.FromMinutes(61));
        (await person.DoAsync<OwnWork>($"{Path}/still-online", new { })).State.ShouldBe(WorkState.RestSoon);
        app.Clock.Move(TimeSpan.FromMinutes(60));
        (await person.DoAsync<OwnWork>($"{Path}/still-online", new { })).State.ShouldBe(WorkState.MustRest);
        await person.DoAsync<OwnWork>($"{Path}/offline", new { });
        (await person.TryAsync($"{Path}/online", new { })).ShouldBe([WorkErrorCodes.MustRest]);
        (await person.SeeAsync<OwnWork>(Path)).RestsUntil!.Value.ShouldBe(app.Clock.GetUtcNow().AddHours(6), TimeSpan.FromSeconds(20));
        app.Clock.Move(TimeSpan.FromHours(6));
        (await person.DoAsync<OwnWork>($"{Path}/online", new { })).WorkedMinutes.ShouldBe(0);
    }

    [Fact]
    public async Task A_silent_phone_goes_offline_at_its_last_sign()
    {
        await using var app = new RidesApp(containers);
        using var silent = app.SignInWithAccount(out var account);
        using var awake = app.SignInWithAccount(out var other);
        await app.LearnRiderAsync(account);
        await app.LearnRiderAsync(other);
        await silent.DoAsync<OwnWork>($"{Path}/online", new { });
        await awake.DoAsync<OwnWork>($"{Path}/online", new { });
        app.Clock.Move(TimeSpan.FromMinutes(5));
        await silent.DoAsync<OwnWork>($"{Path}/still-online", new { });
        app.Clock.Move(TimeSpan.FromMinutes(9));
        await awake.DoAsync<OwnWork>($"{Path}/still-online", new { });
        app.Clock.Move(TimeSpan.FromMinutes(2));
        await app.UseAsync(async services =>
        {
            await services.GetRequiredService<SilentRiders>().SendOfflineAsync(Token);
            return true;
        });
        var gone = await silent.SeeAsync<OwnWork>(Path);
        (gone.State, gone.WorkedMinutes).ShouldBe((WorkState.Offline, 5));
        (await awake.SeeAsync<OwnWork>(Path)).State.ShouldBe(WorkState.Online);
    }

    [Fact]
    public async Task Riders_choose_their_work_and_only_women_choose_women()
    {
        await using var app = new RidesApp(containers);
        using var woman = app.SignInWithAccount(out var account);
        using var other = app.SignInWithAccount(out var second);
        await app.LearnRiderAsync(account, isWoman: true);
        await app.LearnRiderAsync(second);
        (await woman.SeeAsync<OwnWork>(Path)).CanChooseWomen.ShouldBeTrue();
        (await woman.DoAsync<OwnWork>($"{Path}/choices", new ChooseWork(true, false, true))).Choices.ShouldBe(new WorkChoices(true, false, true));
        (await other.TryAsync($"{Path}/choices", new ChooseWork(true, true, true))).ShouldBe([WorkErrorCodes.OnlyForWomen]);
        (await other.DoAsync<OwnWork>($"{Path}/choices", new ChooseWork(false, true, false))).Choices.TakesRides.ShouldBeFalse();
        using var customer = app.SignIn();
        (await customer.TryAsync($"{Path}/choices", new ChooseWork(true, true, false))).ShouldBe([WorkErrorCodes.NotAllowed]);
        (await customer.TryAsync($"{Path}/home", new HeadHome(Town.Goal))).ShouldBe([WorkErrorCodes.NotAllowed]);
    }

    [Fact]
    public async Task A_rider_heads_home_a_few_times_a_day()
    {
        await using var app = new RidesApp(containers);
        using var person = app.SignInWithAccount(out var account);
        await app.LearnRiderAsync(account);
        (await person.TryAsync($"{Path}/home", new HeadHome(Town.Goal))).ShouldBe([WorkErrorCodes.NotOnline]);
        await person.DoAsync<OwnWork>($"{Path}/online", new { });
        (await person.TryAsync($"{Path}/home", new HeadHome(new Place(91, 0)))).ShouldBe([RequestErrorCodes.OutOfRange]);
        var work = await person.DoAsync<OwnWork>($"{Path}/home", new HeadHome(Town.Goal));
        (work.Home, work.TripsHomeLeft).ShouldBe((Town.Goal, 2));
        await Town.SetAsync(app, RideSettings.TripsHomeADay, "0");
        (await person.TryAsync($"{Path}/home", new HeadHome(Town.Goal))).ShouldBe([WorkErrorCodes.NoTripsHome]);
        (await person.DoAsync<OwnWork>($"{Path}/home", new HeadHome(null))).Home.ShouldBeNull();
    }

    [Fact]
    public async Task The_team_warns_about_an_area_until_a_date()
    {
        await using var app = new RidesApp(containers);
        using var team = app.SignIn(Permissions.WarnRiders);
        using var customer = app.SignIn();
        var notice = new AddNotice(Guid.CreateVersion7(), " Flooded road ", Town.Square(10, 0.1), app.Clock.GetUtcNow().AddHours(5), "Rain");
        (await customer.TryAsync(Notices, notice)).ShouldBe([RequestErrorCodes.NotAllowed]);
        (await team.DoAsync<NoticeForTeam>(Notices, notice)).Text.ShouldBe("Flooded road");
        (await team.TryAsync(Notices, notice)).ShouldBeEmpty();
        (await team.SeeAsync<IReadOnlyList<NoticeForTeam>>(Notices)).Count.ShouldBe(1);
        (await team.TryAsync(Notices, notice with { Text = "" })).ShouldBe([RequestErrorCodes.Required]);
        (await team.TryAsync(Notices, notice with { Corners = [Town.Goal] })).ShouldBe([RequestErrorCodes.Required]);
        (await team.TryAsync(Notices, notice with { Until = app.Clock.GetUtcNow().AddDays(91) })).ShouldBe([RequestErrorCodes.OutOfRange]);
        (await team.TryAsync(Notices, notice with { Until = app.Clock.GetUtcNow() })).ShouldBe([RequestErrorCodes.OutOfRange]);
        (await team.TryAsync($"{Notices}/end", new EndNotice(Guid.NewGuid(), "Dry"))).ShouldBe([WorkErrorCodes.UnknownNotice]);
        (await team.TryAsync($"{Notices}/end", new EndNotice(notice.Id, "Dry"))).ShouldBeEmpty();
        (await team.SeeAsync<IReadOnlyList<NoticeForTeam>>(Notices)).ShouldBeEmpty();
    }
}
