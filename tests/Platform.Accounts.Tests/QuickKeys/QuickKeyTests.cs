using System.Net;
using System.Security.Cryptography;
using Platform.Accounts.Application;
using Platform.Accounts.Application.Phones;
using Platform.Accounts.Application.QuickKeys;
using Platform.Accounts.Application.Sessions;
using Platform.Accounts.Domain.Phones;
using Platform.Accounts.Domain.QuickKeys;
using Platform.Accounts.Infrastructure.Sessions;
using Platform.Accounts.Tests.Running;
using Platform.Testing;

namespace Platform.Accounts.Tests.QuickKeys;

public sealed class QuickKeyTests(AccountsApp app) : IClassFixture<AccountsApp>
{
    private const string Path = "/quick-keys";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_phone_opens_the_account_without_a_code_even_with_a_second_step()
    {
        var owner = await app.SignUpAsync();
        await app.TurnOnSecondLockAsync(owner.Client);
        using var key = await KeepAsync(owner);
        (await owner.Client.SendAsync(HttpMethod.Post, "/sessions/sign-out", new SignOut(null))).EnsureSuccessStatusCode();

        var opened = await (await SignInAsync(owner.Guest, key)).ReadTokensAsync();

        opened.Account.ShouldBe(owner.Account);
        using var client = opened.Use(app);
        (await client.GetAsync("/account", Token)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Only_the_right_key_answers_and_each_question_works_once()
    {
        var owner = await app.SignUpAsync();
        using var key = await KeepAsync(owner);
        using var other = ECDsa.Create(ECCurve.NamedCurves.nistP256);

        var question = await AskAsync(owner.Guest);
        (await AnswerAsync(owner.Guest, Sign(other, question))).ShouldBe([QuickKeyErrorCodes.WrongAnswer]);
        (await AnswerAsync(owner.Guest, Sign(key, question))).ShouldBe([QuickKeyErrorCodes.WrongAnswer]);

        foreach (var broken in new[] { null, "", "not base64!", "AAAA" })
        {
            await AskAsync(owner.Guest);
            (await AnswerAsync(owner.Guest, broken)).ShouldBe([QuickKeyErrorCodes.WrongAnswer]);
        }

        var late = await AskAsync(owner.Guest);
        app.Clock.Move(TimeSpan.FromSeconds(120));
        (await AnswerAsync(owner.Guest, Sign(key, late))).ShouldBe([QuickKeyErrorCodes.WrongAnswer]);
        (await SignInAsync(owner.Guest, key)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Another_phone_cannot_use_the_key()
    {
        var owner = await app.SignUpAsync();
        using var key = await KeepAsync(owner);
        var thief = await Guest.CreateAsync(app);

        (await (await PostAsync(thief.Client, "question", new AskQuickQuestion(thief.Phone))).ReadCodesAsync())
            .ShouldBe([QuickKeyErrorCodes.Unknown]);
        (await (await PostAsync(thief.Client, "question", new AskQuickQuestion(owner.Guest.Phone with { Secret = "guess" }))).ReadCodesAsync())
            .ShouldBe([PhoneErrorCodes.NotRecognised]);
    }

    [Fact]
    public async Task Signing_in_on_a_new_phone_removes_the_key_of_the_old_one()
    {
        var owner = await app.SignUpAsync();
        using var key = await KeepAsync(owner);
        (await owner.Guest.SignUpAsync(owner.Number)).EnsureSuccessStatusCode();
        (await SignInAsync(owner.Guest, key)).EnsureSuccessStatusCode();

        (await (await Guest.CreateAsync(app)).SignUpAsync(owner.Number)).EnsureSuccessStatusCode();

        await ShouldBeGoneAsync(owner.Guest);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Signing_out_everywhere_keeps_only_the_key_of_this_phone(bool keepThisPhone)
    {
        var owner = await app.SignUpAsync();
        using var key = await KeepAsync(owner);

        (await owner.Client.SendAsync(HttpMethod.Post, "/sessions/sign-out-everywhere", new SignOutEverywhere(keepThisPhone)))
            .EnsureSuccessStatusCode();

        if (keepThisPhone)
        {
            (await AskAsync(owner.Guest)).Length.ShouldBe(32);
        }
        else
        {
            await ShouldBeGoneAsync(owner.Guest);
        }
    }

    [Fact]
    public async Task A_new_key_takes_the_place_of_the_old_one_and_can_be_dropped()
    {
        var owner = await app.SignUpAsync();
        using var old = await KeepAsync(owner);
        using var key = await KeepAsync(owner);

        (await AnswerAsync(owner.Guest, Sign(old, await AskAsync(owner.Guest)))).ShouldBe([QuickKeyErrorCodes.WrongAnswer]);
        (await SignInAsync(owner.Guest, key)).EnsureSuccessStatusCode();

        for (var time = 0; time < 2; time++)
        {
            (await PostAsync(owner.Guest.Client, "drop", new DropQuickKey(owner.Guest.Phone))).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        }

        await ShouldBeGoneAsync(owner.Guest);
        (await (await PostAsync(owner.Guest.Client, "drop", new DropQuickKey(null))).ReadCodesAsync()).ShouldBe([PhoneErrorCodes.NotRecognised]);
    }

    [Fact]
    public async Task Only_a_proper_key_of_a_signed_in_person_is_kept()
    {
        var owner = await app.SignUpAsync();
        using var larger = ECDsa.Create(ECCurve.NamedCurves.nistP384);
        using var right = ECDsa.Create(ECCurve.NamedCurves.nistP256);

        foreach (var broken in new[] { null, [], [1, 2, 3], larger.ExportSubjectPublicKeyInfo(), [.. right.ExportSubjectPublicKeyInfo(), 0] })
        {
            (await (await owner.Client.SendAsync(HttpMethod.Post, Path, new KeepQuickKey(owner.Guest.Phone, broken))).ReadCodesAsync())
                .ShouldBe([QuickKeyErrorCodes.WrongKey]);
        }

        var request = new KeepQuickKey(owner.Guest.Phone, right.ExportSubjectPublicKeyInfo());
        (await (await owner.Client.SendAsync(HttpMethod.Post, Path, request with { Phone = null })).ReadCodesAsync())
            .ShouldBe([PhoneErrorCodes.NotRecognised]);
        (await owner.Guest.Client.SendAsync(HttpMethod.Post, Path, request)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task An_admin_can_switch_it_off()
    {
        var owner = await app.SignUpAsync();
        using var key = await KeepAsync(owner);
        await app.ChangeSettingAsync(AccountSettings.QuickSignIn, "false");

        try
        {
            (await (await PostAsync(owner.Guest.Client, "question", new AskQuickQuestion(owner.Guest.Phone))).ReadCodesAsync())
                .ShouldBe([QuickKeyErrorCodes.SwitchedOff]);
            (await AnswerAsync(owner.Guest, "AAAA")).ShouldBe([QuickKeyErrorCodes.SwitchedOff]);
            (await (await owner.Client.SendAsync(
                HttpMethod.Post, Path, new KeepQuickKey(owner.Guest.Phone, key.ExportSubjectPublicKeyInfo()))).ReadCodesAsync())
                .ShouldBe([QuickKeyErrorCodes.SwitchedOff]);
        }
        finally
        {
            await app.ChangeSettingAsync(AccountSettings.QuickSignIn, "true");
        }
    }

    private static string Sign(ECDsa key, byte[] question) =>
        Convert.ToBase64String(key.SignData(question, HashAlgorithmName.SHA256, DSASignatureFormat.Rfc3279DerSequence));

    private static Task<HttpResponseMessage> PostAsync<T>(HttpClient client, string action, T body) =>
        client.SendAsync(HttpMethod.Post, $"{Path}/{action}", body);

    private static async Task<ECDsa> KeepAsync(Person person)
    {
        var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        (await person.Client.SendAsync(
            HttpMethod.Post, Path, new KeepQuickKey(person.Guest.Phone, key.ExportSubjectPublicKeyInfo()))).EnsureSuccessStatusCode();
        return key;
    }

    private static async Task<byte[]> AskAsync(Guest guest) =>
        (await (await PostAsync(guest.Client, "question", new AskQuickQuestion(guest.Phone))).ReadAsync<QuickQuestion>()).Question;

    private static async Task<HttpResponseMessage> SignInAsync(Guest guest, ECDsa key) =>
        await ExchangeAsync(guest, Sign(key, await AskAsync(guest)));

    private static async Task<string[]> AnswerAsync(Guest guest, string? answer) =>
        [.. await (await ExchangeAsync(guest, answer)).ReadCodesAsync()];

    private static Task<HttpResponseMessage> ExchangeAsync(Guest guest, string? answer) =>
        Guest.ExchangeAsync(guest.Client, new Dictionary<string, string?>
        {
            ["grant_type"] = TokenRegistration.QuickKeyGrant,
            ["phone_id"] = guest.Phone.PhoneId.ToString(),
            ["phone_secret"] = guest.Phone.Secret,
            ["answer"] = answer,
        });

    private static async Task ShouldBeGoneAsync(Guest guest) =>
        (await (await PostAsync(guest.Client, "question", new AskQuickQuestion(guest.Phone))).ReadCodesAsync())
            .ShouldBe([QuickKeyErrorCodes.Unknown]);
}
