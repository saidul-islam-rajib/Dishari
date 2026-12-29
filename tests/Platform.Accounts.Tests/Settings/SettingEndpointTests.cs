using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using Platform.Accounts.Application.Access;
using Platform.Accounts.Application.Settings;
using Platform.Accounts.Domain.Settings;
using Platform.Accounts.Tests.Running;
using Platform.Application;
using Platform.Settings.Contracts;
using Platform.Testing;

namespace Platform.Accounts.Tests.Settings;

public sealed class SettingEndpointTests(AccountsApp app, Containers containers) : IClassFixture<AccountsApp>
{
    private const string Path = "/admin/settings";
    private static readonly DeclaredSetting _own = SettingSamples.Own[0];

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Own_settings_are_listed_with_their_limits()
    {
        using var client = app.SignIn(Permissions.ViewSettings);

        var settings = await (await client.GetAsync(Path, Token)).ReadAsync<SettingView[]>();

        SettingSamples.Own.Select(setting => setting.Key).ShouldBeSubsetOf(settings.Select(setting => setting.Key));
        var own = settings.Single(setting => setting.Key == _own.Key);
        own.Rules.Minimum.ShouldBe(_own.Minimum);
        own.Texts["en"].Name.ShouldBe(_own.Texts["en"].Name);
    }

    [Fact]
    public async Task Guests_and_people_without_permission_are_refused()
    {
        using var guest = app.CreateClient();
        using var viewer = app.SignIn(Permissions.ViewSettings);

        (await guest.GetAsync(Path, Token)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await SendAsync(viewer, new ChangeSetting(_own.Key, "60", 1, "Try"))).StatusCode
            .ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task An_unsafe_value_is_refused_and_a_safe_one_is_saved()
    {
        using var admin = app.SignIn(Permissions.ViewSettings, Permissions.ChangeSettings);
        var before = await FindAsync(admin, _own.Key);

        var refused = await SendAsync(admin, new ChangeSetting(_own.Key, "1", before.Version, "Mistake"));
        refused.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await refused.ReadCodesAsync()).ShouldBe([SettingErrorCodes.TooSmall]);
        (await FindAsync(admin, _own.Key)).ShouldBeEquivalentTo(before);

        var changed = await (await SendAsync(admin, new ChangeSetting(_own.Key, "60", before.Version, "Faster")))
            .ReadAsync<SettingView>();
        changed.Value.ShouldBe("60");
        (await FindAsync(admin, _own.Key)).Value.ShouldBe("60");

        var old = await SendAsync(admin, new ChangeSetting(_own.Key, "90", before.Version, "Old page"));
        old.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await old.ReadCodesAsync()).ShouldBe([RequestErrorCodes.ChangedMeanwhile]);
    }

    [Fact]
    public async Task An_unknown_setting_is_not_found()
    {
        using var admin = app.SignIn(Permissions.ChangeSettings);

        var response = await SendAsync(admin, new ChangeSetting("apps.unknown", "1", 1, "Try"));

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await response.ReadCodesAsync()).ShouldBe([SettingErrorCodes.Unknown]);
    }

    [Theory]
    [InlineData(null, RequestErrorCodes.Required)]
    [InlineData("  ", RequestErrorCodes.Required)]
    [InlineData("long", RequestErrorCodes.TooLong)]
    public async Task A_change_needs_a_reason(string? reason, string code)
    {
        using var admin = app.SignIn(Permissions.ChangeSettings);
        var text = reason == "long" ? new string('a', AuditSubject.MaximumReasonLength + 1) : reason;

        var response = await SendAsync(admin, new ChangeSetting(_own.Key, "60", 1, text));

        (await response.ReadCodesAsync()).ShouldBe([code]);
    }

    [Fact]
    public async Task A_changed_value_survives_a_restart()
    {
        var database = containers.NewDatabase();
        await using (var first = new AccountsApp(containers) { Database = database })
        {
            using var admin = first.SignIn(Permissions.ViewSettings, Permissions.ChangeSettings);
            var setting = await FindAsync(admin, _own.Key);
            (await SendAsync(admin, new ChangeSetting(_own.Key, "120", setting.Version, "Slower"))).EnsureSuccessStatusCode();
        }

        await using var second = new AccountsApp(containers) { Database = database };
        using var viewer = second.SignIn(Permissions.ViewSettings);
        (await FindAsync(viewer, _own.Key)).Value.ShouldBe("120");
    }

    [Fact]
    public async Task Wrong_definitions_are_refused_together()
    {
        var wrong = _own with { Key = "apps.wrong", Default = "1" };
        var right = _own with { Key = "apps.right" };

        var result = await app.UseAsync(services =>
            services.GetRequiredService<SettingDefiner>().DefineAsync("apps", [right, wrong], Token));

        result.Errors.ShouldHaveSingleItem().Details[SettingDefiner.KeyDetail].ShouldBe(wrong.Key);
        using var viewer = app.SignIn(Permissions.ViewSettings);
        var keys = (await (await viewer.GetAsync(Path, Token)).ReadAsync<SettingView[]>()).Select(setting => setting.Key);
        keys.ShouldNotContain(right.Key);
    }

    [Fact]
    public async Task The_service_is_ready_with_its_database()
    {
        using var client = app.CreateClient();

        (await client.GetAsync("/health/ready", Token)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    private static Task<HttpResponseMessage> SendAsync(HttpClient client, ChangeSetting change) =>
        client.PutAsJsonAsync(Path, change, AccountsApp.Format, Token);

    private static async Task<SettingView> FindAsync(HttpClient client, string key) =>
        (await (await client.GetAsync(Path, Token)).ReadAsync<SettingView[]>()).Single(setting => setting.Key == key);
}
