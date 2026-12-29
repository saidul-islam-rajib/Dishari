using System.Net.Http.Json;
using Platform.Accounts.Application.Access;
using Platform.Accounts.Application.Settings;
using Platform.Testing;

namespace Platform.Accounts.Tests.Running;

internal static class AdminActions
{
    private const string Path = "/admin/settings";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public static async Task ChangeSettingAsync(this AccountsApp app, string key, string value)
    {
        using var admin = app.SignIn(Permissions.ViewSettings, Permissions.ChangeSettings);
        var all = await (await admin.GetAsync(Path, Token)).ReadAsync<SettingView[]>();
        var setting = all.Single(candidate => candidate.Key == key);

        if (setting.Value != value)
        {
            await (await admin.PutAsJsonAsync(
                Path, new ChangeSetting(key, value, setting.Version, "Test"), AccountsApp.Format, Token)).ReadAsync<SettingView>();
        }
    }
}
