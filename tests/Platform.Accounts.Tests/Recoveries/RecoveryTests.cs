using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Platform.Accounts.Application.Access;
using Platform.Accounts.Application.Accounts;
using Platform.Accounts.Application.Codes;
using Platform.Accounts.Application.Recoveries;
using Platform.Accounts.Domain.Accounts;
using Platform.Accounts.Domain.Codes;
using Platform.Accounts.Domain.Recoveries;
using Platform.Accounts.Tests.Running;
using Platform.Application;
using Platform.Contacts;
using Platform.Messages;
using Platform.Testing;

namespace Platform.Accounts.Tests.Recoveries;

public sealed class RecoveryTests(AccountsApp app) : IClassFixture<AccountsApp>
{
    private const string AdminPath = "/admin/recoveries";
    private static readonly TimeSpan _wait = TimeSpan.FromHours(24);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_new_phone_with_the_same_number_signs_the_old_phone_out()
    {
        var number = Guest.NewNumber();
        var old = await SignUpAsync(number);
        using var oldClient = old.Tokens.Use(app);
        var fresh = await Guest.CreateAsync(app);

        var recovered = await (await fresh.SignUpAsync(number, "SALMA")).ReadTokensAsync();

        recovered.Account.ShouldBe(old.Tokens.Account);
        await ShouldBeSignedOutAsync(oldClient);
        (await Guest.RefreshAsync(oldClient, old.Tokens.Refresh)).IsSuccessStatusCode.ShouldBeFalse();
    }

    [Fact]
    public async Task A_new_phone_must_know_the_name_on_the_account()
    {
        var number = Guest.NewNumber();
        var old = await SignUpAsync(number);
        using var oldClient = old.Tokens.Use(app);
        var stranger = await Guest.CreateAsync(app);
        var request = await stranger.RequestAsync(number);
        var code = await stranger.ReadCodeAsync(request);

        foreach (var name in new[] { null, "Nila", "Rima", "Rafi", "Jamal", "Karim" })
        {
            (await (await stranger.ConfirmAsync(request, code, name)).ReadCodesAsync()).ShouldBe([AccountErrorCodes.ConfirmOwner]);
        }

        (await (await stranger.ConfirmAsync(request, code)).ReadCodesAsync()).ShouldBe([CodeErrorCodes.TooManyTries]);
        (await oldClient.GetAsync("/sessions", Token)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task A_number_given_to_someone_else_never_opens_the_first_persons_account()
    {
        var number = Guest.NewNumber();
        var first = await SignUpAsync(number);
        using var firstClient = first.Tokens.Use(app);
        var next = await Guest.CreateAsync(app);

        var other = await (await next.SignUpAsync(number, "Nila", notMine: true)).ReadTokensAsync();

        other.Account.ShouldNotBe(first.Tokens.Account);
        await ShouldBeSignedOutAsync(firstClient);
        (await FindAsync(first.Tokens.Account)).NumberIndex.ShouldBeNull();
        (await FindAsync(other.Account)).Name.ShouldBe("Nila");
    }

    [Fact]
    public async Task A_signed_in_person_moves_to_a_new_number()
    {
        var owner = await SignUpAsync(Guest.NewNumber());
        using var client = owner.Tokens.Use(app);
        var newNumber = Guest.NewNumber();

        (await ChangeNumberAsync(client, owner.Guest, newNumber)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var again = await (await (await Guest.CreateAsync(app)).SignUpAsync(newNumber)).ReadTokensAsync();
        again.Account.ShouldBe(owner.Tokens.Account);
    }

    [Fact]
    public async Task A_number_in_use_cannot_be_taken()
    {
        var taken = Guest.NewNumber();
        await SignUpAsync(taken);
        var owner = await SignUpAsync(Guest.NewNumber());
        using var client = owner.Tokens.Use(app);
        using var guest = app.CreateClient();

        (await (await ChangeNumberAsync(client, owner.Guest, taken)).ReadCodesAsync()).ShouldBe([AccountErrorCodes.NumberInUse]);
        (await ChangeNumberAsync(guest, owner.Guest, Guest.NewNumber())).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        var request = await owner.Guest.RequestAsync(Guest.NewNumber());
        (await (await SendAsync(client, HttpMethod.Put, "/account/number", new ChangeNumber(owner.Guest.Phone, request, "0")))
            .ReadCodesAsync()).ShouldBe([CodeErrorCodes.Wrong]);
    }

    [Fact]
    public async Task An_approved_recovery_moves_the_account_and_the_old_phone_can_do_nothing()
    {
        var oldNumber = Guest.NewNumber();
        var newNumber = Guest.NewNumber();
        var old = await SignUpAsync(oldNumber);
        using var oldClient = old.Tokens.Use(app);
        await app.TurnOnSecondLockAsync(oldClient);
        using var admin = app.SignIn(Permissions.RecoverAccounts);
        var fresh = await Guest.CreateAsync(app);
        var recovery = await (await AskAsync(fresh, oldNumber, newNumber)).ReadAsync<RequestedRecovery>();

        await ShouldBeNotifiedAsync(oldNumber);
        (await (await DecideAsync(admin, recovery.RecoveryId, approve: true)).ReadCodesAsync()).ShouldBe([RecoveryErrorCodes.TooEarly]);
        app.Clock.Move(_wait);
        (await DecideAsync(admin, recovery.RecoveryId, approve: true)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        await ShouldBeSignedOutAsync(oldClient);
        var recovered = await (await fresh.SignUpAsync(newNumber)).ReadTokensAsync();
        recovered.Account.ShouldBe(old.Tokens.Account);
        (await (await DecideAsync(admin, recovery.RecoveryId, approve: true)).ReadCodesAsync()).ShouldBe([RecoveryErrorCodes.AlreadyDecided]);
    }

    [Fact]
    public async Task A_recovery_that_stops_halfway_changes_nothing()
    {
        var oldNumber = Guest.NewNumber();
        var old = await SignUpAsync(oldNumber);
        using var admin = app.SignIn(Permissions.RecoverAccounts);
        var fresh = await Guest.CreateAsync(app);
        var declined = await (await AskAsync(fresh, oldNumber, Guest.NewNumber())).ReadAsync<RequestedRecovery>();
        var forgotten = await (await AskAsync(fresh, oldNumber, Guest.NewNumber())).ReadAsync<RequestedRecovery>();

        (await DecideAsync(admin, declined.RecoveryId, approve: false)).EnsureSuccessStatusCode();
        app.Clock.Move(forgotten.ExpiresAt - forgotten.DecidableFrom + _wait);

        (await (await DecideAsync(admin, forgotten.RecoveryId, approve: true)).ReadCodesAsync()).ShouldBe([RecoveryErrorCodes.Expired]);
        var again = await (await old.Guest.SignUpAsync(oldNumber, name: null)).ReadTokensAsync();
        again.Account.ShouldBe(old.Tokens.Account);
    }

    [Fact]
    public async Task The_owner_sees_a_recovery_and_objects()
    {
        var number = Guest.NewNumber();
        var owner = await SignUpAsync(number);
        using var client = owner.Tokens.Use(app);
        using var admin = app.SignIn(Permissions.RecoverAccounts);
        var thief = await Guest.CreateAsync(app);
        var newNumber = Guest.NewNumber();
        var recovery = await (await AskAsync(thief, number, newNumber, "My phone fell in the river")).ReadAsync<RequestedRecovery>();

        (await ReadOwnAsync(client)).ShouldHaveSingleItem().Objected.ShouldBeFalse();
        (await SendAsync(client, HttpMethod.Post, "/recoveries/object", new ObjectToRecoveries())).EnsureSuccessStatusCode();
        (await ReadOwnAsync(client)).ShouldHaveSingleItem().Objected.ShouldBeTrue();

        var listed = (await ListAsync(admin)).Single(view => view.Id == recovery.RecoveryId);
        listed.ObjectedAt.ShouldNotBeNull();
        listed.AccountName.ShouldBe("Salma");
        listed.Note.ShouldBe("My phone fell in the river");
        listed.OldNumber.ShouldBe($"…{number[^2..]}");
        listed.NewNumber.ShouldBe($"…{newNumber[^2..]}");
    }

    [Fact]
    public async Task An_unknown_old_number_is_not_revealed_and_can_only_be_declined()
    {
        using var admin = app.SignIn(Permissions.RecoverAccounts);
        var guest = await Guest.CreateAsync(app);

        var recovery = await (await AskAsync(guest, Guest.NewNumber(), Guest.NewNumber())).ReadAsync<RequestedRecovery>();
        app.Clock.Move(_wait);

        (await (await DecideAsync(admin, recovery.RecoveryId, approve: true)).ReadCodesAsync()).ShouldBe([RecoveryErrorCodes.NoAccount]);
        (await DecideAsync(admin, recovery.RecoveryId, approve: false)).EnsureSuccessStatusCode();
        (await (await DecideAsync(admin, Guid.NewGuid(), approve: false)).ReadCodesAsync()).ShouldBe([RecoveryErrorCodes.Unknown]);
    }

    [Fact]
    public async Task Two_phones_that_recover_together_leave_one_owner()
    {
        var oldNumber = Guest.NewNumber();
        var numbers = new[] { Guest.NewNumber(), Guest.NewNumber() };
        var old = await SignUpAsync(oldNumber);
        using var admin = app.SignIn(Permissions.RecoverAccounts);
        var recoveries = new List<RequestedRecovery>();
        foreach (var number in numbers)
        {
            recoveries.Add(await (await AskAsync(await Guest.CreateAsync(app), oldNumber, number)).ReadAsync<RequestedRecovery>());
        }

        app.Clock.Move(_wait);

        var responses = await Task.WhenAll(recoveries.Select(recovery => DecideAsync(admin, recovery.RecoveryId, approve: true)));

        responses.ShouldContain(response => response.IsSuccessStatusCode);
        var index = (await FindAsync(old.Tokens.Account)).NumberIndex;
        var possible = await app.UseAsync(services => Task.FromResult(
            numbers.Select(services.GetRequiredService<IPersonalData>().Index).ToArray()));
        possible.Count(candidate => candidate.SequenceEqual(index!)).ShouldBe(1);
    }

    [Fact]
    public async Task A_new_number_that_was_taken_meanwhile_is_refused()
    {
        var oldNumber = Guest.NewNumber();
        var newNumber = Guest.NewNumber();
        await SignUpAsync(oldNumber);
        using var admin = app.SignIn(Permissions.RecoverAccounts);
        var recovery = await (await AskAsync(await Guest.CreateAsync(app), oldNumber, newNumber)).ReadAsync<RequestedRecovery>();
        await SignUpAsync(newNumber);
        app.Clock.Move(_wait);

        (await (await DecideAsync(admin, recovery.RecoveryId, approve: true)).ReadCodesAsync()).ShouldBe([AccountErrorCodes.NumberInUse]);
    }

    [Fact]
    public async Task Wrong_details_are_refused_without_wasting_the_code()
    {
        var guest = await Guest.CreateAsync(app);
        var request = await guest.RequestAsync(Guest.NewNumber());
        var code = await guest.ReadCodeAsync(request);

        async Task<string[]> TryAsync(RequestRecovery recovery) =>
            await (await SendAsync(guest.Client, HttpMethod.Post, "/recoveries", recovery)).ReadCodesAsync();

        (await TryAsync(new RequestRecovery(guest.Phone, request, code, "1", null, null)))
            .ShouldBe([PhoneNumberErrorCodes.Wrong, AccountErrorCodes.NameNeeded]);
        (await TryAsync(new RequestRecovery(guest.Phone, request, code, Guest.NewNumber(), "Salma", new string('a', 501))))
            .ShouldBe([RequestErrorCodes.TooLong]);
        (await TryAsync(new RequestRecovery(guest.Phone, request, "0", Guest.NewNumber(), "Salma", null)))
            .ShouldBe([CodeErrorCodes.Wrong]);
        (await guest.ConfirmAsync(request, code)).EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task Open_recoveries_come_in_pages_oldest_first()
    {
        using var admin = app.SignIn(Permissions.RecoverAccounts);
        var guest = await Guest.CreateAsync(app);
        var first = await (await AskAsync(guest, Guest.NewNumber(), Guest.NewNumber())).ReadAsync<RequestedRecovery>();
        var second = await (await AskAsync(guest, Guest.NewNumber(), Guest.NewNumber())).ReadAsync<RequestedRecovery>();

        (await ListAsync(admin, $"?size=1&after={first.RecoveryId}")).ShouldHaveSingleItem().Id.ShouldBe(second.RecoveryId);
        using var other = app.SignIn(Permissions.ViewSettings);
        (await other.GetAsync(AdminPath, Token)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    private async Task<(Guest Guest, Tokens Tokens)> SignUpAsync(string number)
    {
        var guest = await Guest.CreateAsync(app);
        return (guest, await (await guest.SignUpAsync(number)).ReadTokensAsync());
    }

    private static async Task<HttpResponseMessage> AskAsync(Guest guest, string oldNumber, string newNumber, string? note = null)
    {
        var request = await guest.RequestAsync(newNumber);
        var recovery = new RequestRecovery(
            guest.Phone, request, await guest.ReadCodeAsync(request), oldNumber, "Salma", note);
        return await SendAsync(guest.Client, HttpMethod.Post, "/recoveries", recovery);
    }

    private static async Task<HttpResponseMessage> ChangeNumberAsync(HttpClient client, Guest guest, string number)
    {
        var request = await guest.RequestAsync(number);
        return await SendAsync(
            client, HttpMethod.Put, "/account/number", new ChangeNumber(guest.Phone, request, await guest.ReadCodeAsync(request)));
    }

    private static Task<HttpResponseMessage> DecideAsync(HttpClient admin, Guid recovery, bool approve) =>
        SendAsync(admin, HttpMethod.Post, $"{AdminPath}/decide", new DecideRecovery(recovery, approve, "Checked by phone"));

    private static async Task<HttpResponseMessage> SendAsync<T>(HttpClient client, HttpMethod method, string path, T body)
    {
        using var request = new HttpRequestMessage(method, path)
        {
            Content = JsonContent.Create(body, options: AccountsApp.Format),
        };
        return await client.SendAsync(request, Token);
    }

    private static async Task<OwnRecoveryView[]> ReadOwnAsync(HttpClient client) =>
        await (await client.GetAsync("/recoveries", Token)).ReadAsync<OwnRecoveryView[]>();

    private static async Task<IReadOnlyList<RecoveryView>> ListAsync(HttpClient admin, string query = "") =>
        (await (await admin.GetAsync($"{AdminPath}{query}", Token)).ReadAsync<Page<RecoveryView>>()).Items;

    private static async Task ShouldBeSignedOutAsync(HttpClient client) =>
        (await client.GetAsync("/sessions", Token)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

    private async Task ShouldBeNotifiedAsync(string number) => (await Eventually.IsTrueAsync(
        () => Task.FromResult(app.Services.GetRequiredService<PretendInbox>().Messages.Any(message =>
            message.Address == number && message.Text.Contains("object", StringComparison.Ordinal))),
        Token)).ShouldBeTrue();

    private Task<Account> FindAsync(Guid id) =>
        app.ReadAsync(context => context.Accounts.AsNoTracking().SingleAsync(account => account.Id == new AccountId(id), Token));
}
