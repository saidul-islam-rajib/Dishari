using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Platform.Accounts.Contracts.Events;
using Platform.Identity.Application.Checks;
using Platform.Identity.Application.People;
using Platform.Identity.Application.Riders;
using Platform.Identity.Contracts.Events;
using Platform.Identity.Domain.Papers;
using Platform.Identity.Domain.People;
using Platform.Identity.Domain.Riders;
using Platform.Identity.Domain.WorkPhotos;
using Platform.Identity.Infrastructure.People;
using Platform.Identity.Infrastructure.Persistence;
using Platform.Identity.Tests.Checks;
using Platform.Identity.Tests.Papers;
using Platform.Identity.Tests.People;
using Platform.Identity.Tests.Riders;
using Platform.Identity.Tests.Running;
using Platform.Persistence;
using Platform.ServiceDefaults.Http;
using Platform.Testing;

namespace Platform.Identity.Tests.OwnParts;

public sealed class LeavingTests(Containers containers)
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Nothing_of_a_closed_account_is_left_and_the_others_are_told()
    {
        await using var app = Create();
        using var team = CheckTests.Team(app);
        using var rider = await CheckTests.SentAsync(app);
        var person = await CheckTests.OpenFirstAsync(team);
        await CheckTests.AcceptAllAsync(team, person);
        await team.DoAsync<PersonForTeam>($"{CheckTests.RiderPath}/approve", new ApproveRider(person.AccountId));
        await PaperTests.KeepAsync(rider, PaperTests.Picture("loose"));

        await LeaveAsync(app, person.AccountId);
        await LeaveAsync(app, person.AccountId);

        (await CountAsync(app)).ShouldBe((0, 0, 0, 0, 0, 0));
        app.Heard!.Of<RiderProfileChanged>()[^1].ShouldBe(new RiderProfileChanged(person.AccountId, false, null, 0, null, null, 2));
        app.Heard.Of<PersonChecked>()[^1].ShouldBe(new PersonChecked(person.AccountId, false, null, 2));
        app.Heard.Of<RiderProfileChanged>().Count.ShouldBe(2);
        (await rider.SeeAsync<OwnRiderAnswer>(RiderTests.Path)).Rider.ShouldBeNull();
        await RiderCardTests.ShouldHaveNoCardAsync(rider, person.AccountId);
    }

    [Fact]
    public async Task An_account_closed_in_the_middle_of_a_check_leaves_the_list_and_frees_the_number()
    {
        await using var app = Create();
        using var team = CheckTests.Team(app);
        using var first = RiderTests.SignIn(app);
        using var second = RiderTests.SignIn(app);
        await first.DoAsync<OwnPerson>(PersonTests.Prove, await PersonTests.RequestAsync(first));
        var person = await CheckTests.OpenFirstAsync(team);

        await LeaveAsync(app, person.AccountId);

        (await team.TryAsync($"{CheckTests.Path}/accept", new AcceptPaper(person.AccountId, person.Papers[0].Id, null)))
            .ShouldBe([PersonErrorCodes.Unknown]);
        (await team.SeeAsync<IReadOnlyList<CheckRow>>(CheckTests.Path)).ShouldBeEmpty();
        app.Heard!.Of<PersonChecked>().ShouldBeEmpty();
        await second.DoAsync<OwnPerson>(PersonTests.Prove, await PersonTests.RequestAsync(second));
        await CheckTests.AcceptAllAsync(team, await CheckTests.OpenFirstAsync(team));
        (await second.SeeAsync<OwnPerson>(PersonTests.Path)).IsChecked.ShouldBeTrue();
    }

    [Fact]
    public async Task Papers_checked_by_a_member_who_left_no_longer_name_them()
    {
        await using var app = Create();
        using var team = CheckTests.Team(app);
        using var customer = RiderTests.SignIn(app);
        await customer.DoAsync<OwnPerson>(PersonTests.Prove, await PersonTests.RequestAsync(customer));
        await CheckTests.AcceptAllAsync(team, await CheckTests.OpenFirstAsync(team));
        var member = (await ReadPaperAsync(app)).DecidedBy!.Value;

        await LeaveAsync(app, member);

        var paper = await ReadPaperAsync(app);
        (paper.State, paper.DecidedBy).ShouldBe((PaperState.Accepted, null));
    }

    [Fact]
    public async Task Refused_ended_and_loose_pictures_are_deleted_in_time()
    {
        await using var app = Create();
        using var team = CheckTests.Team(app);
        using var rider = await CheckTests.SentAsync(app);
        var person = await CheckTests.OpenFirstAsync(team);
        var face = person.Papers.Single(paper => paper.Kind == "face");
        var licence = person.Papers.Single(paper => paper.Kind == "driving_licence");
        var lastDay = DateOnly.FromDateTime(app.Clock.GetUtcNow().AddDays(10).DateTime);
        await team.DoAsync<PersonForTeam>($"{CheckTests.Path}/refuse", new RefusePaper(person.AccountId, face.Id, "unclear", null));
        await team.DoAsync<PersonForTeam>($"{CheckTests.Path}/accept", new AcceptPaper(person.AccountId, licence.Id, lastDay));
        await PaperTests.KeepAsync(rider, PaperTests.Picture("loose"));
        var all = await CountAsync(app);

        await CleanAsync(app);
        (await CountAsync(app)).ShouldBe(all);
        app.Clock.Move(TimeSpan.FromDays(2));
        await CleanAsync(app);
        (await CountAsync(app)).ShouldBe(all with { Pictures = all.Pictures - 1 });
        app.Clock.Move(TimeSpan.FromDays(29));
        await CleanAsync(app);
        (await CountAsync(app)).ShouldBe(all with { Papers = all.Papers - 1, Pictures = all.Pictures - 2 });
        app.Clock.Move(TimeSpan.FromDays(343));
        await CleanAsync(app);
        (await CountAsync(app)).Papers.ShouldBe(all.Papers - 1);
        app.Clock.Move(TimeSpan.FromDays(3));
        await CleanAsync(app);
        (await CountAsync(app)).ShouldBe(all with { Papers = all.Papers - 2, Pictures = all.Pictures - 4 });
    }

    [Fact]
    public async Task The_download_holds_papers_and_what_the_team_answered()
    {
        await using var app = Create();
        using var team = CheckTests.Team(app);
        using var customer = RiderTests.SignIn(app);
        await customer.DoAsync<OwnPerson>(PersonTests.Prove, await PersonTests.RequestAsync(customer));
        var person = await CheckTests.OpenFirstAsync(team);
        await team.DoAsync<PersonForTeam>(
            $"{CheckTests.Path}/refuse", new RefusePaper(person.AccountId, person.Papers[0].Id, "other", "Wrong side"));

        var parts = (await customer.SeeAsync<JsonElement>(OwnPartEndpoints.Path)).GetProperty("parts");

        var paper = parts.GetProperty("papers")[0];
        paper.GetProperty("number").GetString().ShouldBe("9876543210");
        paper.GetProperty("refusal").GetProperty("note").GetString().ShouldBe("Wrong side");
        parts.GetProperty("paperPictures").GetArrayLength().ShouldBe(2);
    }

    private static Task<bool> LeaveAsync(IdentityApp app, Guid account) => app.UseAsync(async services =>
    {
        await ActivatorUtilities.CreateInstance<LeavingConsumer>(services).HandleAsync(new AccountDeleted(account, app.Clock.GetUtcNow()), Token);
        return true;
    });

    private static Task<bool> CleanAsync(IdentityApp app) => app.UseAsync(async services =>
    {
        foreach (var cleaner in services.GetServices<ICleaner>())
        {
            await cleaner.CleanAsync(Token);
        }

        return true;
    });

    private static Task<Paper> ReadPaperAsync(IdentityApp app) => app.UseAsync(services =>
        services.GetRequiredService<IdentityContext>().Set<Paper>().AsNoTracking().SingleAsync(Token));

    private static Task<(int People, int Riders, int Vehicles, int Papers, int Pictures, int WorkPhotos)> CountAsync(IdentityApp app) =>
        app.UseAsync(async services =>
        {
            var context = services.GetRequiredService<IdentityContext>();
            return (
                await context.Set<Person>().CountAsync(Token),
                await context.Set<RiderProfile>().CountAsync(Token),
                await context.Set<Vehicle>().CountAsync(Token),
                await context.Set<Paper>().CountAsync(Token),
                await context.Set<PaperPicture>().CountAsync(Token),
                await context.Set<WorkPhoto>().CountAsync(Token));
        });

    private IdentityApp Create() => new(containers) { Heard = new HeardEvents() };
}
