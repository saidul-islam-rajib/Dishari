using System.Net;
using Platform.Accounts.Application.Access;
using Platform.Accounts.Application.Roles;
using Platform.Accounts.Application.Staff;
using Platform.Accounts.Tests.Running;
using Platform.Testing;

namespace Platform.Accounts.Tests.Roles;

public sealed class SharedRightsTests(Containers containers)
{
    private const string Reason = "Test";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Rights_reach_another_service_and_leave_it_again()
    {
        await using var kafka = await Containers.StartKafkaAsync(Token);
        await using var app = new AccountsApp(containers) { Kafka = kafka.GetBootstrapAddress() };
        var owner = await app.SignUpOwnerAsync();
        var rafi = await app.HireAsync();
        var database = await HolesService.CreateDatabaseAsync(containers, Token);
        RoleView role;

        await using (var holes = await HolesService.StartAsync(kafka.GetBootstrapAddress(), database, "holes", Token))
        {
            (await ArrivesAsync(() => holes.AllowsAsync(owner.Account, HolesService.ViewHoles, Token))).ShouldBeTrue();
            (await ReadOwnAsync(owner)).ShouldContain(HolesService.ViewHoles);
            (await holes.AllowsAsync(rafi.Account, HolesService.ViewHoles, Token)).ShouldBeFalse();

            role = await (await owner.Client.SendAsync(
                HttpMethod.Post, "/admin/roles", new CreateRole("Viewer", [HolesService.ViewHoles], Reason))).ReadAsync<RoleView>();
            await GiveAsync(owner, role, rafi);
            (await ArrivesAsync(() => holes.AllowsAsync(rafi.Account, HolesService.ViewHoles, Token))).ShouldBeTrue();
            (await holes.AllowsAsync(rafi.Account, "holes.change", Token)).ShouldBeFalse();
        }

        (await owner.Client.SendAsync(
            HttpMethod.Post, "/admin/roles/take", new TakeRole(role.Id, rafi.Account, Reason))).EnsureSuccessStatusCode();

        await using var restarted = await HolesService.StartAsync(kafka.GetBootstrapAddress(), database, "holes", Token);
        (await ArrivesAsync(async () =>
            !await restarted.AllowsAsync(rafi.Account, HolesService.ViewHoles, Token))).ShouldBeTrue();
    }

    [Fact]
    public async Task A_blocked_person_loses_rights_and_sessions_in_another_service()
    {
        await using var kafka = await Containers.StartKafkaAsync(Token);
        await using var app = new AccountsApp(containers) { Kafka = kafka.GetBootstrapAddress() };
        var owner = await app.SignUpOwnerAsync();
        var rafi = await app.HireAsync();
        var role = await (await owner.Client.SendAsync(
            HttpMethod.Post, "/admin/roles", new CreateRole("Reader", [Permissions.ViewAudit], Reason))).ReadAsync<RoleView>();
        await GiveAsync(owner, role, rafi);
        var database = await HolesService.CreateDatabaseAsync(containers, Token);
        await using var late = await HolesService.StartAsync(kafka.GetBootstrapAddress(), database, "late-rights", Token);
        (await ArrivesAsync(() => late.AllowsAsync(rafi.Account, Permissions.ViewAudit, Token))).ShouldBeTrue();
        (await late.IsOpenAsync(rafi.Tokens.Session, Token)).ShouldBeTrue();

        (await owner.Client.SendAsync(
            HttpMethod.Post, "/admin/staff/block", new BlockStaff(rafi.Account, Reason))).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await ArrivesAsync(async () => !await late.AllowsAsync(rafi.Account, Permissions.ViewAudit, Token))).ShouldBeTrue();
        (await ArrivesAsync(async () => !await late.IsOpenAsync(rafi.Tokens.Session, Token))).ShouldBeTrue();
        (await late.IsOpenAsync(owner.Tokens.Session, Token)).ShouldBeTrue();
    }

    private static Task<bool> ArrivesAsync(Func<Task<bool>> condition) => Eventually.IsTrueAsync(condition, Token);

    private static async Task<string[]> ReadOwnAsync(Person person) =>
        await (await person.Client.GetAsync("/account/permissions", Token)).ReadAsync<string[]>();

    private static async Task GiveAsync(Person owner, RoleView role, Person person) => (await owner.Client.SendAsync(
        HttpMethod.Post, "/admin/roles/give", new GiveRole(role.Id, person.Account, Reason))).EnsureSuccessStatusCode();
}
