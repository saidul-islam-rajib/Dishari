using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Platform.Accounts.Application.Access;
using Platform.Accounts.Application.Settings;
using Platform.Accounts.Tests.Running;
using Platform.AccountsDecisions.Contracts.Events;
using Platform.Testing;

namespace Platform.Accounts.Tests.Settings;

public sealed class SettingDeliveryTests(AccountsApp app, Containers containers) : IClassFixture<AccountsApp>
{
    private const string Path = "/admin/settings";
    private const string PublicPath = "/settings";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_service_declares_its_settings_and_receives_every_change()
    {
        using var admin = app.SignIn(Permissions.ViewSettings, Permissions.ChangeSettings);
        var database = await HolesService.CreateDatabaseAsync(containers, Token);

        await using (var holes = await HolesService.StartAsync(containers.Kafka, database, "holes", Token))
        {
            var first = await holes.ReadAsync(Token);
            first.WholeNumber(HolesService.WarningDistance).ShouldBe(150);
            first.Switch(HolesService.WarningsOn).ShouldBeTrue();

            await ChangeAsync(admin, "200");
            (await ArrivesAsync(holes, 200)).ShouldBeTrue();
        }

        await ChangeAsync(admin, "250");

        await using (var restarted = await HolesService.StartAsync(containers.Kafka, database, "holes", Token))
        {
            (await restarted.ReadAsync(Token)).WholeNumber(HolesService.WarningDistance).ShouldBeOneOf(200, 250);
            (await ArrivesAsync(restarted, 250)).ShouldBeTrue();
        }

        using var client = app.CreateClient();
        var values = await (await client.GetAsync(PublicPath, Token)).ReadAsync<Dictionary<string, string>>();
        values.ShouldContainKeyAndValue(HolesService.WarningDistance, "250");
        values.ShouldNotContainKey(HolesService.WarningsOn);
    }

    [Fact]
    public async Task An_older_update_that_arrives_late_is_ignored()
    {
        var database = await HolesService.CreateDatabaseAsync(containers, Token);
        await using var service = await HolesService.StartAsync(containers.Kafka, database, "late", Token);
        const string key = "other.number";

        await service.KeepAsync(new SettingValueChanged("other", key, "3", 3), Token);
        await service.KeepAsync(new SettingValueChanged("other", key, "2", 2), Token);
        await service.KeepAsync(new SettingValueChanged("other", key, "33", 3), Token);

        (await service.ReadAsync(Token)).WholeNumber(key).ShouldBe(3);
    }

    [Fact]
    public async Task An_app_downloads_settings_only_when_they_changed()
    {
        using var client = app.CreateClient();
        var first = await client.GetAsync(PublicPath, Token);
        first.EnsureSuccessStatusCode();

        (await AskAsync(client, first.Headers.ETag!)).StatusCode.ShouldBe(HttpStatusCode.NotModified);
        (await AskAsync(client, EntityTagHeaderValue.Any)).StatusCode.ShouldBe(HttpStatusCode.NotModified);
        (await AskAsync(client, new EntityTagHeaderValue("\"old\""))).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await (await AskAsync(client, first.Headers.ETag!)).Content.ReadAsByteArrayAsync(Token)).ShouldBeEmpty();
    }

    private static async Task<HttpResponseMessage> AskAsync(HttpClient client, EntityTagHeaderValue tag)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, PublicPath);
        request.Headers.IfNoneMatch.Add(tag);
        return await client.SendAsync(request, Token);
    }

    private static Task<bool> ArrivesAsync(HolesService holes, int value) => Eventually.IsTrueAsync(
        async () => (await holes.ReadAsync(Token)).WholeNumber(HolesService.WarningDistance) == value,
        Token);

    private static async Task ChangeAsync(HttpClient admin, string value)
    {
        SettingView? setting = null;
        (await Eventually.IsTrueAsync(
            async () =>
            {
                var all = await (await admin.GetAsync(Path, Token)).ReadAsync<SettingView[]>();
                setting = all.SingleOrDefault(candidate => candidate.Key == HolesService.WarningDistance);
                return setting is not null;
            },
            Token)).ShouldBeTrue();
        var change = new ChangeSetting(setting!.Key, value, setting.Version, "Test");
        (await admin.PutAsJsonAsync(Path, change, AccountsApp.Format, Token)).EnsureSuccessStatusCode();
    }
}
