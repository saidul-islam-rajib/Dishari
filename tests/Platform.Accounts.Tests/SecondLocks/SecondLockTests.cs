using System.Net;
using System.Net.Http.Json;
using Platform.Accounts.Application;
using Platform.Accounts.Application.Codes;
using Platform.Accounts.Application.SecondLocks;
using Platform.Accounts.Domain.Accounts;
using Platform.Accounts.Domain.Codes;
using Platform.Accounts.Domain.SecondLocks;
using Platform.Accounts.Infrastructure.Sessions;
using Platform.Accounts.Tests.Running;
using Platform.Accounts.Tests.Staff;
using Platform.Testing;

namespace Platform.Accounts.Tests.SecondLocks;

public sealed class SecondLockTests(AccountsApp app) : IClassFixture<AccountsApp>
{
    private const string Path = "/account/second-lock";
    private static readonly TimeSpan _step = TimeSpan.FromSeconds(30);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_message_alone_no_longer_opens_a_protected_account()
    {
        var owner = await app.SignUpAsync();
        var (key, _) = await TurnOnAsync(owner);
        var thief = await Guest.CreateAsync(app);

        (await (await SignInAsync(thief, owner)).ReadCodesAsync()).ShouldBe([SecondLockErrorCodes.Needed]);
        (await (await SignInAsync(thief, owner, "000000")).ReadCodesAsync()).ShouldBe([SecondLockErrorCodes.Wrong]);

        app.Clock.Move(_step);
        var opened = await (await SignInAsync(thief, owner, app.CreateCode(key))).ReadTokensAsync();
        opened.Account.ShouldBe(owner.Account);
    }

    [Fact]
    public async Task The_message_code_still_works_after_the_second_code_was_asked_for()
    {
        var owner = await app.SignUpAsync();
        var (key, _) = await TurnOnAsync(owner);
        var request = await owner.Guest.RequestAsync(owner.Number);
        app.Clock.Move(_step);

        (await (await ConfirmAsync(owner.Guest, request)).ReadCodesAsync()).ShouldBe([SecondLockErrorCodes.Needed]);
        (await ConfirmAsync(owner.Guest, request, app.CreateCode(key))).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task A_code_from_the_app_never_works_twice_and_an_old_one_never_works()
    {
        var owner = await app.SignUpAsync();
        var (key, _) = await TurnOnAsync(owner);
        var usedToTurnOn = app.CreateCode(key);

        (await (await SignInAsync(owner.Guest, owner, usedToTurnOn)).ReadCodesAsync()).ShouldBe([SecondLockErrorCodes.Wrong]);
        app.Clock.Move(_step);
        var fresh = app.CreateCode(key);
        (await SignInAsync(owner.Guest, owner, fresh)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await (await SignInAsync(owner.Guest, owner, fresh)).ReadCodesAsync()).ShouldBe([SecondLockErrorCodes.Wrong]);
        app.Clock.Move(_step * 5);
        (await (await SignInAsync(await Guest.CreateAsync(app), owner, fresh)).ReadCodesAsync())
            .ShouldBe([SecondLockErrorCodes.Wrong]);
    }

    [Fact]
    public async Task Each_spare_code_helps_once_when_the_app_is_lost()
    {
        var owner = await app.SignUpAsync();
        var (_, spare) = await TurnOnAsync(owner);
        spare.Distinct().Count().ShouldBe(10);
        var newPhone = await Guest.CreateAsync(app);

        var tokens = await (await SignInAsync(newPhone, owner, spare[0])).ReadTokensAsync();
        using var client = tokens.Use(app);

        (await ReadAsync(client)).SpareCodesLeft.ShouldBe(9);
        (await (await SignInAsync(newPhone, owner, spare[0])).ReadCodesAsync()).ShouldBe([SecondLockErrorCodes.Wrong]);
        (await SendAsync(client, "off", new TurnOffSecondLock(spare[1]))).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await SignInAsync(newPhone, owner)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Too_many_wrong_codes_make_even_the_right_one_wait()
    {
        var owner = await app.SignUpAsync();
        var (key, _) = await TurnOnAsync(owner);

        foreach (var expected in Enumerable.Repeat(SecondLockErrorCodes.Wrong, 4).Append(SecondLockErrorCodes.Paused))
        {
            (await (await SendAsync(owner.Client, "off", new TurnOffSecondLock("000000"))).ReadCodesAsync()).ShouldBe([expected]);
        }

        app.Clock.Move(_step);
        (await (await SignInAsync(owner.Guest, owner, app.CreateCode(key))).ReadCodesAsync()).ShouldBe([SecondLockErrorCodes.Paused]);
        app.Clock.Move(TimeSpan.FromMinutes(15));
        (await SignInAsync(owner.Guest, owner, app.CreateCode(key))).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task A_code_to_the_backup_number_helps_after_a_lost_phone()
    {
        var owner = await app.SignUpAsync();
        await TurnOnAsync(owner);
        await app.ChangeSettingAsync(AccountSettings.CodesPerHour, "10");
        var backup = Guest.NewNumber();
        (await NameBackupAsync(owner, backup)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await ReadAsync(owner.Client)).BackupNumber.ShouldBe(backup);
        var newPhone = await Guest.CreateAsync(app);

        var stranger = await newPhone.RequestAsync(Guest.NewNumber(), CodePurpose.Backup);
        (await (await SignInAsync(newPhone, owner, await newPhone.ReadCodeAsync(stranger), stranger)).ReadCodesAsync())
            .ShouldBe([SecondLockErrorCodes.Wrong]);
        var helper = await newPhone.RequestAsync(backup, CodePurpose.Backup);
        var code = await newPhone.ReadCodeAsync(helper);
        (await (await SignInAsync(newPhone, owner, "0", helper)).ReadCodesAsync()).ShouldBe([CodeErrorCodes.Wrong]);
        (await (await SignInAsync(newPhone, owner, code, helper)).ReadTokensAsync()).Account.ShouldBe(owner.Account);
        (await (await SignInAsync(newPhone, owner, code, helper)).ReadCodesAsync()).ShouldBe([CodeErrorCodes.Used]);
    }

    [Fact]
    public async Task The_backup_must_be_another_number_and_needs_the_second_step()
    {
        var owner = await app.SignUpAsync();
        (await (await NameBackupAsync(owner, Guest.NewNumber())).ReadCodesAsync()).ShouldBe([SecondLockErrorCodes.IsOff]);
        await TurnOnAsync(owner);

        (await (await NameBackupAsync(owner, owner.Number)).ReadCodesAsync()).ShouldBe([SecondLockErrorCodes.OwnNumber]);
        var request = await owner.Guest.RequestAsync(Guest.NewNumber(), CodePurpose.Backup);
        (await (await owner.Client.SendAsync(HttpMethod.Put, $"{Path}/backup", new NameBackupNumber(owner.Guest.Phone, request, "0")))
            .ReadCodesAsync()).ShouldBe([CodeErrorCodes.Wrong]);
    }

    [Fact]
    public async Task Nothing_is_protected_before_the_first_right_code()
    {
        var owner = await app.SignUpAsync();
        (await (await SendAsync(owner.Client, "on", new TurnOnSecondLock("000000"))).ReadCodesAsync()).ShouldBe([SecondLockErrorCodes.IsOff]);
        (await (await SendAsync(owner.Client, "off", new TurnOffSecondLock("000000"))).ReadCodesAsync()).ShouldBe([SecondLockErrorCodes.IsOff]);
        var first = await PrepareAsync(owner);
        first.Address.ShouldStartWith("otpauth://totp/");

        foreach (var code in new[] { null, " ", "000000" })
        {
            (await (await SendAsync(owner.Client, "on", new TurnOnSecondLock(code))).ReadCodesAsync()).ShouldBe([SecondLockErrorCodes.Wrong]);
        }

        (await ReadAsync(owner.Client)).IsOn.ShouldBeFalse();
        var tokens = await (await SignInAsync(owner.Guest, owner)).ReadTokensAsync();
        owner = owner with { Tokens = tokens, Client = tokens.Use(app) };
        (await PrepareAsync(owner)).Key.ShouldNotBe(first.Key);
        await TurnOnAsync(owner);
        (await (await owner.Client.PostAsJsonAsync(Path, new PrepareSecondLock(), AccountsApp.Format, Token)).ReadCodesAsync())
            .ShouldBe([SecondLockErrorCodes.AlreadyOn]);
        (await (await SendAsync(owner.Client, "on", new TurnOnSecondLock("000000"))).ReadCodesAsync())
            .ShouldBe([SecondLockErrorCodes.AlreadyOn]);
    }

    [Fact]
    public async Task A_guest_reaches_none_of_it_and_a_new_owner_of_the_number_never_opens_the_account()
    {
        using var guest = app.CreateClient();
        (await guest.GetAsync(Path, Token)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        var owner = await app.SignUpAsync();
        await TurnOnAsync(owner);

        var other = await (await (await Guest.CreateAsync(app)).SignUpAsync(owner.Number, "Nila", notMine: true)).ReadTokensAsync();

        other.Account.ShouldNotBe(owner.Account);
    }

    private static async Task<SecondLockView> ReadAsync(HttpClient client) =>
        await (await client.GetAsync(Path, Token)).ReadAsync<SecondLockView>();

    private static Task<HttpResponseMessage> SendAsync<T>(HttpClient client, string action, T body) =>
        client.SendAsync(HttpMethod.Post, $"{Path}/{action}", body);

    private static async Task<SecondLockKey> PrepareAsync(Person person) =>
        await (await person.Client.PostAsJsonAsync(Path, new PrepareSecondLock(), AccountsApp.Format, Token)).ReadAsync<SecondLockKey>();

    private static async Task<HttpResponseMessage> NameBackupAsync(Person person, string number)
    {
        var request = await person.Guest.RequestAsync(number, CodePurpose.Backup);
        return await person.Client.SendAsync(
            HttpMethod.Put,
            $"{Path}/backup",
            new NameBackupNumber(person.Guest.Phone, request, await person.Guest.ReadCodeAsync(request)));
    }

    private static async Task<HttpResponseMessage> SignInAsync(Guest guest, Person person, string? second = null, Guid? secondRequest = null) =>
        await ConfirmAsync(guest, await guest.RequestAsync(person.Number), second, secondRequest);

    private static async Task<HttpResponseMessage> ConfirmAsync(Guest guest, Guid request, string? second = null, Guid? secondRequest = null) =>
        await Guest.ExchangeAsync(guest.Client, new Dictionary<string, string?>
        {
            ["grant_type"] = TokenRegistration.PhoneCodeGrant,
            ["phone_id"] = guest.Phone.PhoneId.ToString(),
            ["phone_secret"] = guest.Phone.Secret,
            ["request_id"] = request.ToString(),
            ["code"] = await guest.ReadCodeAsync(request),
            ["name"] = "Salma",
            ["second_code"] = second,
            ["second_request_id"] = secondRequest?.ToString(),
        });

    private Task<(string Key, IReadOnlyList<string> SpareCodes)> TurnOnAsync(Person person) =>
        app.TurnOnSecondLockAsync(person.Client);
}
