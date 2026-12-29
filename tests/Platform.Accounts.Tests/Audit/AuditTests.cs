using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Platform.Accounts.Application.Access;
using Platform.Accounts.Application.Audit;
using Platform.Accounts.Application.Roles;
using Platform.Accounts.Application.Settings;
using Platform.Accounts.Domain.Settings;
using Platform.Accounts.Tests.Running;
using Platform.Accounts.Tests.Settings;
using Platform.Application;
using Platform.Testing;

namespace Platform.Accounts.Tests.Audit;

public sealed class AuditTests(AccountsApp app) : IClassFixture<AccountsApp>
{
    private const string Path = "/admin/audit";
    private const string SettingsPath = "/admin/settings";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Success_and_failure_are_both_recorded_with_who_what_when_and_why()
    {
        using var admin = SignIn(out var account);
        var start = DateTimeOffset.UtcNow;
        var key = SettingSamples.Own[0].Key;
        var version = await app.ReadAsync(context =>
            context.Settings.Where(setting => setting.Key == key).Select(setting => setting.Version).SingleAsync(Token));

        (await ChangeAsync(admin, key, "77", version, " Slow phones ")).EnsureSuccessStatusCode();
        await ChangeAsync(admin, key, "1", version + 1, "Mistake");
        await ChangeAsync(admin, key, "80", version, null);

        var records = (await ReadAsync(admin, $"?by={account}")).Items;
        records.Select(record => (record.Action, record.Target, record.Reason, string.Join(',', record.Failures)))
            .ShouldBe(
            [
                ("settings.change", key, null, RequestErrorCodes.Required),
                ("settings.change", key, "Mistake", SettingErrorCodes.TooSmall),
                ("settings.change", key, "Slow phones", string.Empty),
            ]);
        records.ShouldAllBe(record => record.By == account && record.At >= start.AddSeconds(-1));
    }

    [Fact]
    public async Task An_action_without_permission_is_recorded_but_a_guest_is_not()
    {
        using var viewer = app.SignIn(out var account, Permissions.ViewAudit);
        using var guest = app.CreateClient();
        var target = $"guest.k{Guid.NewGuid():N}";

        (await ChangeAsync(viewer, "none.here", "1", 1, "Try")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await ChangeAsync(guest, target, "1", 1, "Try")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        (await ReadAsync(viewer, $"?by={account}")).Items.ShouldHaveSingleItem().Failures
            .ShouldBe([RequestErrorCodes.NotAllowed]);
        (await ReadAsync(viewer, $"?target={target}")).Items.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("update audit_records set reason = 'other'")]
    [InlineData("delete from audit_records")]
    [InlineData("truncate audit_records")]
    [InlineData("update setting_changes set value = '1'")]
    [InlineData("delete from setting_changes")]
    public async Task Records_can_only_grow(string statement)
    {
        var refusal = await Should.ThrowAsync<PostgresException>(() =>
            app.ReadAsync(context => context.Database.ExecuteSqlRawAsync(statement, Token)));

        refusal.SqlState.ShouldBe(PostgresErrorCodes.InsufficientPrivilege);
    }

    [Fact]
    public async Task Records_are_filtered_and_paged()
    {
        using var admin = SignIn(out var account);
        var targets = Enumerable.Range(1, 3).Select(number => $"none.k{number}").ToArray();
        foreach (var target in targets)
        {
            await ChangeAsync(admin, target, "1", 1, "Try");
        }

        var first = await ReadAsync(admin, $"?by={account}&size=2");
        var second = await ReadAsync(admin, $"?by={account}&size=2&before={first.Items[^1].Id}");
        var now = Uri.EscapeDataString(DateTimeOffset.Now.AddMinutes(1).ToString("O"));

        first.HasMore.ShouldBeTrue();
        second.HasMore.ShouldBeFalse();
        first.Items.Concat(second.Items).Select(record => record.Target).ShouldBe(targets.Reverse());
        (await ReadAsync(admin, $"?by={account}&target={targets[1]}")).Items.Count.ShouldBe(1);
        (await ReadAsync(admin, $"?by={account}&action=settings.undo")).Items.ShouldBeEmpty();
        (await ReadAsync(admin, $"?by={account}&from={now}")).Items.ShouldBeEmpty();
        (await ReadAsync(admin, $"?by={account}&until={now}")).Items.Count.ShouldBe(3);
        (await admin.GetAsync($"{Path}?size=0", Token)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task People_and_roles_are_named_and_unknown_ones_keep_their_id()
    {
        var owner = await app.SignUpOwnerAsync();
        var member = await app.HireAsync();
        var roles = await (await owner.Client.GetAsync("/admin/roles", Token)).ReadAsync<RoleList>();
        var role = roles.Roles.First(role => role.IsOwner);
        var stranger = Guid.NewGuid();
        await owner.Client.SendAsync(HttpMethod.Post, "/admin/roles/give", new GiveRole(role.Id, member.Account, "Test"));
        await owner.Client.SendAsync(HttpMethod.Post, "/admin/roles/give", new GiveRole(role.Id, stranger, "Test"));

        var records = (await ReadAsync(owner.Client, $"?by={owner.Account}")).Items;

        var name = records[0].ByName.ShouldNotBeNull();
        records[0].TargetName.ShouldBe($"{stranger}, {role.Name}");
        records[1].TargetName.ShouldBe($"{name}, {role.Name}");
        records[1].Target.ShouldBe($"{member.Account} {role.Id}");
    }

    [Fact]
    public async Task Only_people_with_permission_read_the_records()
    {
        using var other = app.SignIn(Permissions.ViewSettings);

        (await other.GetAsync(Path, Token)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    private HttpClient SignIn(out Guid account) =>
        app.SignIn(out account, Permissions.ViewAudit, Permissions.ChangeSettings);

    private static Task<HttpResponseMessage> ChangeAsync(
        HttpClient client,
        string key,
        string value,
        int version,
        string? reason) =>
        client.PutAsJsonAsync(SettingsPath, new ChangeSetting(key, value, version, reason), AccountsApp.Format, Token);

    private static async Task<Page<AuditRecordView>> ReadAsync(HttpClient client, string query) =>
        await (await client.GetAsync($"{Path}{query}", Token)).ReadAsync<Page<AuditRecordView>>();
}
