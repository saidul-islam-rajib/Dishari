using System.Net;
using Microsoft.Extensions.DependencyInjection;
using Platform.Accounts.Application;
using Platform.Accounts.Application.Access;
using Platform.Accounts.Application.Memberships;
using Platform.Accounts.Domain.Memberships;
using Platform.Accounts.Infrastructure.Memberships;
using Platform.Accounts.Tests.Running;
using Platform.Application;
using Platform.Identity.Contracts.Events;
using Platform.Testing;

namespace Platform.Accounts.Tests.Memberships;

public sealed class MembershipTests(AccountsApp app, Containers containers) : IClassFixture<AccountsApp>, IAsyncLifetime
{
    private const string Path = "/account/types";
    private const string AdminPath = "/admin/memberships";
    private const string Reason = "Papers checked";
    private const string Passenger = "passenger";
    private const string Rider = "courier";
    private const string Followed = "rider";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => await app.ChangeSettingAsync(AccountSettings.OpenTypes, Rider);

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task One_person_is_passenger_and_rider_without_a_second_account()
    {
        var jamal = await app.SignUpAsync().AcceptAllAsync();
        (await ReadAsync(jamal)).ShouldBe(
        [
            new OwnType(Passenger, Allowed: true, Current: true, null, null),
            new OwnType(Rider, Allowed: false, Current: false, null, null),
        ]);

        (await AskAsync(jamal, Rider)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await (await SwitchAsync(jamal, Rider)).ReadCodesAsync()).ShouldBe([MembershipErrorCodes.NotApproved]);
        (await DecideAsync(jamal, approve: true)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await SwitchAsync(jamal, Rider)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await ReadCurrentAsync(jamal)).ShouldBe(Rider);
        (await SwitchAsync(jamal, Passenger)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await ReadCurrentAsync(jamal)).ShouldBe(Passenger);
        (await ReadAsync(jamal)).Single(type => type.Key == Rider).Allowed.ShouldBeTrue();
    }

    [Fact]
    public async Task A_type_removed_while_in_use_falls_back_at_once()
    {
        var rider = await app.SignUpAsync().AcceptAllAsync();
        await AskAsync(rider, Rider);
        await DecideAsync(rider, approve: true);
        await SwitchAsync(rider, Rider);

        (await RemoveAsync(rider.Account, Rider)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await ReadCurrentAsync(rider)).ShouldBe(Passenger);
        (await (await SwitchAsync(rider, Rider)).ReadCodesAsync()).ShouldBe([MembershipErrorCodes.NotApproved]);
        (await (await RemoveAsync(rider.Account, Rider)).ReadCodesAsync()).ShouldBe([MembershipErrorCodes.NotApproved]);
        (await (await RemoveAsync(rider.Account, null)).ReadCodesAsync()).ShouldBe([MembershipErrorCodes.Unknown]);

        (await AskAsync(rider, Rider)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await DecideAsync(rider, approve: true)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await ReadCurrentAsync(rider)).ShouldBe(Rider);
    }

    [Fact]
    public async Task A_refusal_shows_its_reason_and_can_be_asked_again()
    {
        var person = await app.SignUpAsync().AcceptAllAsync();
        await AskAsync(person, Rider);
        (await (await AskAsync(person, Rider)).ReadCodesAsync()).ShouldBe([MembershipErrorCodes.AlreadyAsked]);

        await DecideAsync(person, approve: false);

        var refused = (await ReadAsync(person)).Single(type => type.Key == Rider);
        (refused.Allowed, refused.State, refused.Reason).ShouldBe((false, MembershipState.Refused, Reason));
        (await AskAsync(person, Rider)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var waiting = (await ReadAsync(person)).Single(type => type.Key == Rider);
        (waiting.State, waiting.Reason).ShouldBe((MembershipState.Asked, null));
    }

    [Fact]
    public async Task A_decision_is_made_once_by_someone_else()
    {
        var owner = await app.SignUpOwnerAsync().AcceptAllAsync();
        await AskAsync(owner, Rider);
        var own = await FindAsync(owner.Account);

        (await (await owner.Client.SendAsync(
            HttpMethod.Post, $"{AdminPath}/decide", new DecideMembership(own, true, Reason))).ReadCodesAsync())
            .ShouldBe([MembershipErrorCodes.IsSelf]);

        using var admin = app.SignIn(Permissions.DecideMemberships);
        var decision = new DecideMembership(own, true, Reason);
        (await admin.SendAsync(HttpMethod.Post, $"{AdminPath}/decide", decision)).EnsureSuccessStatusCode();
        (await (await admin.SendAsync(HttpMethod.Post, $"{AdminPath}/decide", decision)).ReadCodesAsync())
            .ShouldBe([MembershipErrorCodes.NotWaiting]);
        (await (await admin.SendAsync(
            HttpMethod.Post, $"{AdminPath}/decide", new DecideMembership(Guid.NewGuid(), true, Reason))).ReadCodesAsync())
            .ShouldBe([MembershipErrorCodes.Unknown]);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("pilot")]
    [InlineData("restaurant")]
    public async Task A_type_that_is_not_open_is_refused(string? type)
    {
        var person = await app.SignUpAsync().AcceptAllAsync();

        (await (await AskAsync(person, type)).ReadCodesAsync()).ShouldBe([MembershipErrorCodes.UnknownType]);
        (await (await SwitchAsync(person, type)).ReadCodesAsync()).ShouldBe([MembershipErrorCodes.UnknownType]);
    }

    [Fact]
    public async Task Passenger_needs_no_request()
    {
        var person = await app.SignUpAsync().AcceptAllAsync();

        (await (await AskAsync(person, Passenger)).ReadCodesAsync()).ShouldBe([MembershipErrorCodes.AlreadyAsked]);
    }

    [Fact]
    public async Task Open_types_are_a_setting_and_passenger_always_stays()
    {
        await using var own = new AccountsApp(containers);
        var person = await own.SignUpAsync().AcceptAllAsync();

        await own.ChangeSettingAsync(AccountSettings.OpenTypes, "shop");

        (await ReadAsync(person)).Select(type => type.Key).ShouldBe([Passenger, "shop"]);
    }

    [Fact]
    public async Task Whether_somebody_is_a_rider_follows_their_checked_papers()
    {
        await using var own = new AccountsApp(containers);
        var jamal = await own.SignUpAsync().AcceptAllAsync();
        using var admin = own.SignIn(Permissions.DecideMemberships);
        (await (await AskAsync(jamal, Followed)).ReadCodesAsync()).ShouldBe([MembershipErrorCodes.DecidedElsewhere]);
        await FollowAsync(own, jamal.Account, mayRide: false, version: 1);
        (await ReadAsync(jamal)).Single(type => type.Key == Followed).State.ShouldBeNull();

        await FollowAsync(own, jamal.Account, mayRide: true, version: 2);
        await FollowAsync(own, jamal.Account, mayRide: true, version: 2);
        (await SwitchAsync(jamal, Followed)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await (await admin.SendAsync(HttpMethod.Post, $"{AdminPath}/remove", new RemoveMembership(jamal.Account, Followed, Reason)))
            .ReadCodesAsync()).ShouldBe([MembershipErrorCodes.DecidedElsewhere]);

        await FollowAsync(own, jamal.Account, mayRide: false, version: 3);
        (await ReadCurrentAsync(jamal)).ShouldBe(Passenger);
        await FollowAsync(own, jamal.Account, mayRide: true, version: 4);
        (await ReadAsync(jamal)).Single(type => type.Key == Followed).Allowed.ShouldBeTrue();
        await FollowAsync(own, Guid.CreateVersion7(), mayRide: true, version: 1);
    }

    [Fact]
    public async Task Waiting_people_are_listed_in_pages()
    {
        await using var own = new AccountsApp(containers);
        await own.ChangeSettingAsync(AccountSettings.OpenTypes, Rider);
        var first = await own.SignUpAsync().AcceptAllAsync();
        var second = await own.SignUpAsync().AcceptAllAsync();
        await AskAsync(first, Rider);
        await AskAsync(second, Rider);
        using var admin = own.SignIn(Permissions.DecideMemberships);

        var page = await (await admin.GetAsync($"{AdminPath}?size=1", Token)).ReadAsync<Page<MembershipView>>();
        var next = await (await admin.GetAsync($"{AdminPath}?size=1&after={page.Items[0].Id}", Token))
            .ReadAsync<Page<MembershipView>>();

        page.HasMore.ShouldBeTrue();
        (page.Items[0].AccountId, page.Items[0].AccountName, page.Items[0].Type).ShouldBe((first.Account, "Salma", Rider));
        next.HasMore.ShouldBeFalse();
        next.Items.ShouldHaveSingleItem().AccountId.ShouldBe(second.Account);
        (await admin.GetAsync($"{AdminPath}?size=0", Token)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        using var other = own.SignIn(Permissions.ViewSettings);
        (await other.GetAsync(AdminPath, Token)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Every_type_has_a_name()
    {
        await app.UseAsync(services =>
        {
            var texts = services.GetRequiredService<IMessageTexts>();

            foreach (var type in services.GetRequiredService<IUserTypes>().All)
            {
                texts.Write("en", $"user_type.{type.Key}").ShouldNotBeEmpty();
            }

            return Task.FromResult(true);
        });
    }

    private static Task<bool> FollowAsync(AccountsApp app, Guid account, bool mayRide, int version) => app.UseAsync(async services =>
    {
        await ActivatorUtilities.CreateInstance<RiderStandingConsumer>(services).HandleAsync(
            new RiderProfileChanged(account, mayRide, mayRide ? "Motorbike" : null, 1, null, null, version), Token);
        return true;
    });

    private static async Task<OwnType[]> ReadAsync(Person person) =>
        await (await person.Client.GetAsync(Path, Token)).ReadAsync<OwnType[]>();

    private static async Task<string> ReadCurrentAsync(Person person) =>
        (await ReadAsync(person)).Single(type => type.Current).Key;

    private static Task<HttpResponseMessage> AskAsync(Person person, string? type) =>
        person.Client.SendAsync(HttpMethod.Post, Path, new AskForType(type));

    private static Task<HttpResponseMessage> SwitchAsync(Person person, string? type) =>
        person.Client.SendAsync(HttpMethod.Put, $"{Path}/current", new SwitchType(type));

    private async Task<HttpResponseMessage> RemoveAsync(Guid account, string? type)
    {
        using var admin = app.SignIn(Permissions.DecideMemberships);
        return await admin.SendAsync(HttpMethod.Post, $"{AdminPath}/remove", new RemoveMembership(account, type, Reason));
    }

    private async Task<HttpResponseMessage> DecideAsync(Person person, bool approve)
    {
        using var admin = app.SignIn(Permissions.DecideMemberships);
        return await admin.SendAsync(
            HttpMethod.Post, $"{AdminPath}/decide", new DecideMembership(await FindAsync(person.Account), approve, Reason));
    }

    private async Task<Guid> FindAsync(Guid account)
    {
        using var admin = app.SignIn(Permissions.DecideMemberships);
        var waiting = await (await admin.GetAsync($"{AdminPath}?size=100", Token)).ReadAsync<Page<MembershipView>>();
        return waiting.Items.Single(membership => membership.AccountId == account).Id;
    }
}
