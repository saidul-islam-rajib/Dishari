using System.Net;
using System.Net.Http.Json;
using Platform.Accounts.Application;
using Platform.Accounts.Application.Access;
using Platform.Accounts.Application.Codes;
using Platform.Accounts.Application.Settings;
using Platform.Accounts.Domain.Codes;
using Platform.Accounts.Tests.Running;
using Platform.Application;
using Platform.Testing;

namespace Platform.Accounts.Tests.Codes;

public sealed class SignUpRuleTests(AccountsApp app) : IClassFixture<AccountsApp>
{
    private const string Path = "/admin/settings";
    private const string Order = "WhatsApp, Sms, Email, Call";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData(true, false, false, false, "Number", Order, null)]
    [InlineData(false, false, false, true, "Either", Order, null)]
    [InlineData(false, true, true, false, "Email", "call,EMAIL,sms,whatsapp", null)]
    [InlineData(false, false, true, false, "Either", Order, CodeErrorCodes.LastChannel)]
    [InlineData(false, false, false, false, "Number", Order, CodeErrorCodes.LastChannel)]
    [InlineData(true, true, false, true, "Email", Order, CodeErrorCodes.EmailNeeded)]
    [InlineData(true, true, true, true, "Either", "WhatsApp, Sms, Email", CodeErrorCodes.WrongOrder)]
    [InlineData(true, true, true, true, "Either", "WhatsApp, Sms, Sms, Call", CodeErrorCodes.WrongOrder)]
    [InlineData(true, true, true, true, "Either", "WhatsApp, Sms, Email, Pigeon", CodeErrorCodes.WrongOrder)]
    [InlineData(true, true, true, true, "Either", "WhatsApp, Sms, Email, Call, Call", CodeErrorCodes.WrongOrder)]
    [InlineData(true, true, true, true, "Either", ",", CodeErrorCodes.WrongOrder)]
    public void Sign_up_always_stays_possible(
        bool whatsApp, bool sms, bool email, bool call, string with, string order, string? problem)
    {
        var values = new SettingValues(new Dictionary<string, string>
        {
            [AccountSettings.CodeByWhatsApp] = whatsApp.ToString(),
            [AccountSettings.CodeBySms] = sms.ToString(),
            [AccountSettings.CodeByEmail] = email.ToString(),
            [AccountSettings.CodeByCall] = call.ToString(),
            [AccountSettings.SignUpWith] = with,
            [AccountSettings.CodeOrder] = order,
        });

        new SignUpRule().Check(values).Errors.Select(error => error.Code).ShouldBe(problem is null ? [] : [problem]);
    }

    [Fact]
    public async Task The_last_way_is_not_switched_off_and_not_undone()
    {
        using var admin = app.SignIn(Permissions.ViewSettings, Permissions.ChangeSettings);
        await app.ChangeSettingAsync(AccountSettings.CodeBySms, "false");

        var refused = await SetAsync(admin, AccountSettings.CodeByWhatsApp, "false");
        refused.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await refused.ReadCodesAsync()).ShouldBe([CodeErrorCodes.LastChannel]);
        (await FindAsync(admin, AccountSettings.CodeByWhatsApp)).Value.ShouldBe("true");

        await app.ChangeSettingAsync(AccountSettings.CodeBySms, "true");
        await app.ChangeSettingAsync(AccountSettings.CodeByWhatsApp, "false");
        var sms = await FindAsync(admin, AccountSettings.CodeBySms);
        var undone = await admin.PostAsJsonAsync(
            $"{Path}/undo", new UndoSettingChange(sms.Key, sms.Version, sms.Version, "Undo"), AccountsApp.Format, Token);
        (await undone.ReadCodesAsync()).ShouldBe([CodeErrorCodes.LastChannel]);

        await app.ChangeSettingAsync(AccountSettings.CodeByWhatsApp, "true");
    }

    [Fact]
    public async Task Two_admins_at_the_same_time_leave_one_way_on()
    {
        using var admin = app.SignIn(Permissions.ViewSettings, Permissions.ChangeSettings);

        var answers = await Task.WhenAll(
            SetAsync(admin, AccountSettings.CodeByWhatsApp, "false"),
            SetAsync(admin, AccountSettings.CodeBySms, "false"));

        answers.Count(answer => answer.IsSuccessStatusCode).ShouldBe(1);
        (await answers.Single(answer => !answer.IsSuccessStatusCode).ReadCodesAsync()).ShouldBe([CodeErrorCodes.LastChannel]);
        await app.ChangeSettingAsync(AccountSettings.CodeBySms, "true");
        await app.ChangeSettingAsync(AccountSettings.CodeByWhatsApp, "true");
    }

    [Fact]
    public async Task Email_stays_on_while_it_is_the_only_way_to_sign_up()
    {
        using var admin = app.SignIn(Permissions.ViewSettings, Permissions.ChangeSettings);
        await app.ChangeSettingAsync(AccountSettings.SignUpWith, nameof(SignUpContact.Email));

        (await (await SetAsync(admin, AccountSettings.CodeByEmail, "false")).ReadCodesAsync()).ShouldBe([CodeErrorCodes.EmailNeeded]);

        await app.ChangeSettingAsync(AccountSettings.SignUpWith, nameof(SignUpContact.Either));
    }

    private static async Task<SettingView> FindAsync(HttpClient client, string key) =>
        (await (await client.GetAsync(Path, Token)).ReadAsync<SettingView[]>()).Single(setting => setting.Key == key);

    private static async Task<HttpResponseMessage> SetAsync(HttpClient client, string key, string value)
    {
        var setting = await FindAsync(client, key);
        return await client.PutAsJsonAsync(Path, new ChangeSetting(key, value, setting.Version, "Test"), AccountsApp.Format, Token);
    }
}
