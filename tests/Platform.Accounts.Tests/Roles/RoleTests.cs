using System.Net;
using Microsoft.EntityFrameworkCore;
using Platform.Accounts.Application.Access;
using Platform.Accounts.Application.Roles;
using Platform.Accounts.Domain.Accounts;
using Platform.Accounts.Domain.Roles;
using Platform.Accounts.Domain.Staff;
using Platform.Accounts.Tests.Running;
using Platform.Application;
using Platform.Testing;

namespace Platform.Accounts.Tests.Roles;

public sealed class RoleTests(AccountsApp app, Containers containers) : IClassFixture<AccountsApp>
{
    private const string Path = "/admin/roles";
    private const string Reason = "Test";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_new_role_can_do_only_its_chosen_actions_in_a_session_that_is_already_open()
    {
        var owner = await app.SignUpOwnerAsync();
        var rafi = await app.HireAsync();
        (await rafi.Client.GetAsync("/admin/settings", Token)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        var role = await CreateAsync(owner, "Settings reader", Permissions.ViewSettings);
        (await GiveAsync(owner, role, rafi)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await ReadOwnAsync(rafi)).ShouldBe([Permissions.ViewSettings]);
        (await rafi.Client.GetAsync("/admin/settings", Token)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await rafi.Client.GetAsync("/admin/audit", Token)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        var change = new ChangeRole(role.Id, role.Name, [Permissions.ViewAudit], role.Version, Reason);
        (await owner.Client.SendAsync(HttpMethod.Put, Path, change)).EnsureSuccessStatusCode();

        (await rafi.Client.GetAsync("/admin/settings", Token)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await rafi.Client.GetAsync("/admin/audit", Token)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task A_role_without_permissions_allows_nothing()
    {
        var owner = await app.SignUpOwnerAsync();
        var person = await app.HireAsync();
        await GiveAsync(owner, await CreateAsync(owner, "Nothing yet"), person);

        (await ReadOwnAsync(person)).ShouldBeEmpty();
        (await person.Client.GetAsync(Path, Token)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task A_role_in_use_is_deleted_only_together_with_its_access()
    {
        var owner = await app.SignUpOwnerAsync();
        var person = await app.HireAsync();
        var role = await CreateAsync(owner, "Night reviewer", Permissions.ViewSettings);
        await GiveAsync(owner, role, person);

        var refused = await DeleteAsync(owner, role.Id, removeFromPeople: false);
        (await refused.ReadCodesAsync()).ShouldBe([RoleErrorCodes.InUse]);
        (await person.Client.GetAsync("/admin/settings", Token)).StatusCode.ShouldBe(HttpStatusCode.OK);

        (await DeleteAsync(owner, role.Id, removeFromPeople: true)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await person.Client.GetAsync("/admin/settings", Token)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await (await DeleteAsync(owner, role.Id, removeFromPeople: true)).ReadCodesAsync()).ShouldBe([RoleErrorCodes.Unknown]);
    }

    [Fact]
    public async Task The_last_owner_stays_and_the_owner_role_is_fixed()
    {
        await using var alone = new AccountsApp(containers);
        var first = await alone.SignUpOwnerAsync();
        var second = await alone.HireAsync();
        var ownerRole = (await ReadAsync(first)).Roles.Single(role => role.IsOwner);

        (await (await TakeAsync(first, ownerRole, first)).ReadCodesAsync()).ShouldBe([RoleErrorCodes.LastOwner]);
        (await (await DeleteAsync(first, ownerRole.Id, removeFromPeople: true)).ReadCodesAsync()).ShouldBe([RoleErrorCodes.Fixed]);
        var change = new ChangeRole(ownerRole.Id, "Boss", [], ownerRole.Version, Reason);
        (await (await first.Client.SendAsync(HttpMethod.Put, Path, change)).ReadCodesAsync()).ShouldBe([RoleErrorCodes.Fixed]);

        (await GiveAsync(first, ownerRole, second)).EnsureSuccessStatusCode();
        var responses = await Task.WhenAll(TakeAsync(first, ownerRole, second), TakeAsync(second, ownerRole, first));

        responses.Count(response => response.IsSuccessStatusCode).ShouldBe(1);
        (await alone.ReadAsync(context => context.RoleGrants.CountAsync(Token))).ShouldBe(1);
    }

    [Fact]
    public async Task Nobody_gives_more_than_they_have()
    {
        var owner = await app.SignUpOwnerAsync();
        var manager = await app.HireAsync();
        var friend = await app.HireAsync();
        var managers = await CreateAsync(
            owner, "Managers", Permissions.ViewRoles, Permissions.ChangeRoles, Permissions.GiveRoles);
        var auditors = await CreateAsync(owner, "Auditors", Permissions.ViewAudit);
        await GiveAsync(owner, managers, manager);
        var ownerRole = (await ReadAsync(manager)).Roles.Single(role => role.IsOwner);

        var responses = new[]
        {
            await GiveAsync(manager, ownerRole, manager),
            await GiveAsync(manager, auditors, friend),
            await manager.Client.SendAsync(HttpMethod.Post, Path, new CreateRole("Wide", [Permissions.ViewAudit], Reason)),
            await manager.Client.SendAsync(HttpMethod.Put, Path, new ChangeRole(managers.Id, "Managers", [Permissions.ViewAudit], managers.Version, Reason)),
            await manager.Client.SendAsync(HttpMethod.Put, Path, new ChangeRole(auditors.Id, "Auditors", [], auditors.Version, Reason)),
            await DeleteAsync(manager, auditors.Id, removeFromPeople: true),
            await TakeAsync(manager, ownerRole, owner),
        };

        foreach (var response in responses)
        {
            response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
            (await response.ReadCodesAsync()).ShouldBe([RoleErrorCodes.BeyondOwn]);
        }

        (await GiveAsync(manager, managers, friend)).EnsureSuccessStatusCode();
    }

    [Theory]
    [InlineData("", RoleErrorCodes.WrongName)]
    [InlineData("  ", RoleErrorCodes.WrongName)]
    [InlineData(null, RoleErrorCodes.WrongName)]
    [InlineData("long", RoleErrorCodes.WrongName)]
    [InlineData(" OWNER ", RoleErrorCodes.NameTaken)]
    public async Task A_role_needs_its_own_name(string? name, string code)
    {
        var owner = await app.SignUpOwnerAsync();
        var given = name == "long" ? new string('a', RoleName.MaximumLength + 1) : name;

        (await (await owner.Client.SendAsync(HttpMethod.Post, Path, new CreateRole(given, [], Reason))).ReadCodesAsync())
            .ShouldBe([code]);
    }

    [Fact]
    public async Task An_unknown_permission_is_refused()
    {
        var owner = await app.SignUpOwnerAsync();

        var response = await owner.Client.SendAsync(HttpMethod.Post, Path, new CreateRole("Odd", ["everything"], Reason));

        (await response.ReadCodesAsync()).ShouldBe([RoleErrorCodes.UnknownPermission]);
    }

    [Fact]
    public async Task Two_admins_editing_one_role_do_not_overwrite_each_other()
    {
        var owner = await app.SignUpOwnerAsync();
        var role = await CreateAsync(owner, "Shared");

        var responses = await Task.WhenAll(Enumerable.Range(1, 4).Select(number =>
            owner.Client.SendAsync(HttpMethod.Put, Path, new ChangeRole(role.Id, $"Shared {number}", [], role.Version, Reason))));

        responses.Count(response => response.IsSuccessStatusCode).ShouldBe(1);
        (await (await owner.Client.SendAsync(HttpMethod.Put, Path, new ChangeRole(role.Id, "Late", [], role.Version, Reason)))
            .ReadCodesAsync()).ShouldBe([RequestErrorCodes.ChangedMeanwhile]);
    }

    [Fact]
    public async Task A_role_is_given_once_to_a_real_person()
    {
        var owner = await app.SignUpOwnerAsync();
        var person = await app.HireAsync();
        var role = await CreateAsync(owner, "Once");

        (await GiveAsync(owner, role, person)).EnsureSuccessStatusCode();
        (await (await GiveAsync(owner, role, person)).ReadCodesAsync()).ShouldBe([RoleErrorCodes.AlreadyGiven]);
        (await TakeAsync(owner, role, person)).EnsureSuccessStatusCode();
        (await (await TakeAsync(owner, role, person)).ReadCodesAsync()).ShouldBe([RoleErrorCodes.NotGiven]);
        var nobody = new GiveRole(role.Id, Guid.NewGuid(), Reason);
        (await (await owner.Client.SendAsync(HttpMethod.Post, $"{Path}/give", nobody)).ReadCodesAsync()).ShouldBe([AccountErrorCodes.Unknown]);
        var noRole = new GiveRole(Guid.NewGuid(), person.Account, Reason);
        (await (await owner.Client.SendAsync(HttpMethod.Post, $"{Path}/give", noRole)).ReadCodesAsync()).ShouldBe([RoleErrorCodes.Unknown]);
        (await (await GiveAsync(owner, role, await app.SignUpAsync())).ReadCodesAsync()).ShouldBe([StaffErrorCodes.NotActive]);
    }

    [Fact]
    public async Task The_owner_has_every_permission()
    {
        var owner = await app.SignUpOwnerAsync();

        PermissionNames.ReadFrom(typeof(Permissions)).Except(await ReadOwnAsync(owner)).ShouldBeEmpty();
        PermissionNames.ReadFrom(typeof(Permissions)).Except((await ReadAsync(owner)).Permissions).ShouldBeEmpty();
    }

    private static async Task<RoleView> CreateAsync(Person person, string name, params string[] permissions) =>
        await (await person.Client.SendAsync(HttpMethod.Post, Path, new CreateRole(name, permissions, Reason))).ReadAsync<RoleView>();

    private static Task<HttpResponseMessage> GiveAsync(Person by, RoleView role, Person to) =>
        by.Client.SendAsync(HttpMethod.Post, $"{Path}/give", new GiveRole(role.Id, to.Account, Reason));

    private static Task<HttpResponseMessage> TakeAsync(Person by, RoleView role, Person from) =>
        by.Client.SendAsync(HttpMethod.Post, $"{Path}/take", new TakeRole(role.Id, from.Account, Reason));

    private static Task<HttpResponseMessage> DeleteAsync(Person by, Guid role, bool removeFromPeople) =>
        by.Client.SendAsync(HttpMethod.Post, $"{Path}/delete", new DeleteRole(role, removeFromPeople, Reason));

    private static async Task<RoleList> ReadAsync(Person person) =>
        await (await person.Client.GetAsync(Path, Token)).ReadAsync<RoleList>();

    private static async Task<string[]> ReadOwnAsync(Person person) =>
        await (await person.Client.GetAsync("/account/permissions", Token)).ReadAsync<string[]>();
}
