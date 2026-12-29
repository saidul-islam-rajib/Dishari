using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using Platform.Accounts.Application.Access;
using Platform.Accounts.Application.Settings;
using Platform.Accounts.Domain.Settings;
using Platform.Accounts.Tests.Running;
using Platform.Application;
using Platform.Testing;

namespace Platform.Accounts.Tests.Settings;

public sealed class SettingHistoryTests(AccountsApp app) : IClassFixture<AccountsApp>
{
    private const string Path = "/admin/settings";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Undo_restores_the_earlier_value_and_undoing_that_brings_the_change_back()
    {
        var key = await DefineAsync();
        using var admin = SignIn();
        await ChangeAsync(admin, key, "200", 1);

        var undone = await (await UndoAsync(admin, key, change: 2, version: 2)).ReadAsync<SettingView>();
        var again = await (await UndoAsync(admin, key, change: 3, version: 3)).ReadAsync<SettingView>();

        undone.Value.ShouldBe("150");
        again.Value.ShouldBe("200");
        var history = await ReadHistoryAsync(admin, key);
        history.Items.Select(change => (change.Version, change.Value, change.Undoes))
            .ShouldBe([(4, "200", 3), (3, "150", 2), (2, "200", null), (1, "150", null)]);
        history.Items.Take(3).ShouldAllBe(change => change.ChangedBy != null && change.Reason == "Test");
        history.Items[^1].ChangedBy.ShouldBeNull();
        history.Items.ShouldAllBe(change => change.ChangedByName == null);
    }

    [Fact]
    public async Task The_history_names_the_person()
    {
        var key = await DefineAsync();
        var owner = await app.SignUpOwnerAsync();
        await ChangeAsync(owner.Client, key, "200", 1);

        var latest = (await ReadHistoryAsync(owner.Client, key)).Items[0];

        latest.ChangedBy.ShouldBe(owner.Account);
        latest.ChangedByName.ShouldNotBeNullOrEmpty();
    }

    [Fact]
    public async Task An_older_change_can_be_undone_too()
    {
        var key = await DefineAsync();
        using var admin = SignIn();
        await ChangeAsync(admin, key, "200", 1);
        await ChangeAsync(admin, key, "300", 2);

        (await (await UndoAsync(admin, key, change: 2, version: 3)).ReadAsync<SettingView>()).Value.ShouldBe("150");
    }

    [Fact]
    public async Task Undo_respects_limits_that_changed_since()
    {
        var key = await DefineAsync();
        using var admin = SignIn();
        await ChangeAsync(admin, key, "400", 1);
        await ChangeAsync(admin, key, "200", 2);
        await DefineAsync(key, maximum: 300);

        var response = await UndoAsync(admin, key, change: 3, version: 3);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await response.ReadCodesAsync()).ShouldBe([SettingErrorCodes.TooLarge]);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(2)]
    [InlineData(99)]
    public async Task There_must_be_something_to_undo(int change)
    {
        var key = await DefineAsync();
        using var admin = SignIn();

        (await (await UndoAsync(admin, key, change, version: 1)).ReadCodesAsync())
            .ShouldBe([SettingErrorCodes.NothingToUndo]);
    }

    [Fact]
    public async Task Undo_needs_a_known_setting_a_current_page_and_a_permission()
    {
        var key = await DefineAsync();
        using var admin = SignIn();
        using var viewer = app.SignIn(Permissions.ViewSettings);

        (await (await UndoAsync(admin, "none.here", 2, 1)).ReadCodesAsync()).ShouldBe([SettingErrorCodes.Unknown]);
        (await (await UndoAsync(admin, key, 1, 9)).ReadCodesAsync()).ShouldBe([RequestErrorCodes.ChangedMeanwhile]);
        (await UndoAsync(viewer, key, 1, 1)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task When_admins_save_together_only_one_succeeds()
    {
        var key = await DefineAsync();
        using var admin = SignIn();
        var values = Enumerable.Range(201, 6).Select(value => $"{value}").ToArray();

        var responses = await Task.WhenAll(values.Select(value => SendAsync(admin, key, value, 1)));

        responses.Count(response => response.IsSuccessStatusCode).ShouldBe(1);
        responses.Where(response => !response.IsSuccessStatusCode)
            .ShouldAllBe(response => response.StatusCode == HttpStatusCode.Conflict);
        (await ReadHistoryAsync(admin, key)).Items.Count.ShouldBe(2);
    }

    [Fact]
    public async Task History_comes_in_pages()
    {
        var key = await DefineAsync();
        using var admin = SignIn();
        await ChangeAsync(admin, key, "200", 1);
        await ChangeAsync(admin, key, "201", 2);

        var first = await ReadHistoryAsync(admin, key, "?size=2");
        var last = await ReadHistoryAsync(admin, key, "?size=2&before=2");

        first.Items.Select(change => change.Version).ShouldBe([3, 2]);
        first.HasMore.ShouldBeTrue();
        last.Items.Select(change => change.Version).ShouldBe([1]);
        last.HasMore.ShouldBeFalse();
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(PageSize.Maximum, true)]
    [InlineData(PageSize.Maximum + 1, false)]
    public async Task A_page_has_a_limited_size(int size, bool accepted)
    {
        var key = await DefineAsync();
        using var admin = SignIn();

        (await admin.GetAsync($"{Path}/{key}/history?size={size}", Token)).IsSuccessStatusCode.ShouldBe(accepted);
    }

    [Fact]
    public async Task An_unknown_setting_has_no_history()
    {
        using var admin = SignIn();

        (await admin.GetAsync($"{Path}/none.here/history", Token)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    private HttpClient SignIn() => app.SignIn(Permissions.ViewSettings, Permissions.ChangeSettings);

    private async Task<string> DefineAsync(string? key = null, decimal maximum = 500)
    {
        key ??= $"test.k{Guid.NewGuid():N}";
        var defined = await app.UseAsync(services =>
            services.GetRequiredService<SettingDefiner>().DefineAsync("test", [SettingSamples.Declare(key, maximum: maximum)], Token));
        defined.Succeeded.ShouldBeTrue();
        return key;
    }

    private static Task<HttpResponseMessage> SendAsync(HttpClient client, string key, string value, int version) =>
        client.PutAsJsonAsync(Path, new ChangeSetting(key, value, version, "Test"), AccountsApp.Format, Token);

    private static async Task ChangeAsync(HttpClient client, string key, string value, int version) =>
        (await SendAsync(client, key, value, version)).EnsureSuccessStatusCode();

    private static Task<HttpResponseMessage> UndoAsync(HttpClient client, string key, int change, int version) =>
        client.PostAsJsonAsync(
            $"{Path}/undo", new UndoSettingChange(key, change, version, "Test"), AccountsApp.Format, Token);

    private static async Task<Page<SettingChangeView>> ReadHistoryAsync(HttpClient client, string key, string query = "") =>
        await (await client.GetAsync($"{Path}/{key}/history{query}", Token)).ReadAsync<Page<SettingChangeView>>();
}
