using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using Platform.Accounts.Application;
using Platform.Accounts.Application.Sessions;
using Platform.Accounts.Domain.Sessions;
using Platform.Accounts.Infrastructure.Cleaning;
using Platform.Accounts.Infrastructure.Sessions;
using Platform.Accounts.Tests.Running;
using Platform.Application;
using Platform.Testing;

namespace Platform.Accounts.Tests.Sessions;

public sealed class SessionTests(AccountsApp app) : IClassFixture<AccountsApp>
{
    private const string Path = "/sessions";
    private static readonly TimeSpan _accessLifetime = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan _leeway = TimeSpan.FromSeconds(15);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_signed_in_phone_sees_its_session()
    {
        var tokens = await SignInAsync(Guest.NewNumber());
        using var client = tokens.Use(app);

        var session = (await ReadAsync(client)).ShouldHaveSingleItem();

        session.Id.ShouldBe(tokens.Session);
        session.IsCurrent.ShouldBeTrue();
        tokens.ExpiresIn.ShouldBeInRange(295, 300);
    }

    [Fact]
    public async Task The_token_carries_the_number_that_was_confirmed_and_nothing_for_an_email_account()
    {
        var person = await app.SignUpAsync();
        var writer = await app.SignUpByEmailAsync();

        ReadNumber(person.Tokens.Access).ShouldBe(person.Number);
        ReadNumber(writer.Tokens.Access).ShouldBeNull();

        static string? ReadNumber(string token)
        {
            var content = Encoding.UTF8.GetString(Base64UrlEncoder.DecodeBytes(token.Split('.')[1]));
            using var document = JsonDocument.Parse(content);
            return document.RootElement.TryGetProperty("phone_number", out var number) ? number.GetString() : null;
        }
    }

    [Fact]
    public async Task A_signed_out_phone_loses_access_at_once()
    {
        var tokens = await SignInAsync(Guest.NewNumber());
        using var client = tokens.Use(app);

        (await PostAsync(client, "sign-out", new SignOut(null))).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await client.GetAsync(Path, Token)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        await ShouldBeEndedAsync(tokens.Refresh);
    }

    [Fact]
    public async Task One_phone_or_all_other_phones_can_be_signed_out()
    {
        await app.ChangeSettingAsync(AccountSettings.OnePhone, "false");
        var number = Guest.NewNumber();
        var first = await SignInAsync(number);
        var second = await SignInAsync(number);
        var third = await SignInAsync(number);
        using var client = first.Use(app);

        (await PostAsync(client, "sign-out", new SignOut(second.Session))).EnsureSuccessStatusCode();
        (await ReadAsync(client)).Select(session => session.Id).ShouldBe([first.Session, third.Session], ignoreOrder: true);

        (await PostAsync(client, "sign-out-everywhere", new SignOutEverywhere(KeepThisPhone: true))).EnsureSuccessStatusCode();
        (await ReadAsync(client)).ShouldHaveSingleItem().Id.ShouldBe(first.Session);

        (await PostAsync(client, "sign-out-everywhere", new SignOutEverywhere(KeepThisPhone: false))).EnsureSuccessStatusCode();
        (await client.GetAsync(Path, Token)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Another_persons_session_cannot_be_ended()
    {
        var own = await SignInAsync(Guest.NewNumber());
        var other = await SignInAsync(Guest.NewNumber());
        using var client = own.Use(app);
        using var otherClient = other.Use(app);

        foreach (var session in new[] { other.Session, Guid.NewGuid(), Guid.Empty })
        {
            var response = await PostAsync(client, "sign-out", new SignOut(session));
            (await response.ReadCodesAsync()).ShouldBe([SessionErrorCodes.Unknown]);
        }

        (await otherClient.GetAsync(Path, Token)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task An_expired_pass_is_refused_and_a_new_one_works()
    {
        var tokens = await SignInAsync(Guest.NewNumber());
        using var old = tokens.Use(app);
        app.Clock.Move(_accessLifetime + _leeway);

        (await old.GetAsync(Path, Token)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        var renewed = await (await RefreshAsync(tokens.Refresh)).ReadTokensAsync();
        renewed.Session.ShouldBe(tokens.Session);
        using var client = renewed.Use(app);
        (await client.GetAsync(Path, Token)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task A_stolen_refresh_token_used_again_ends_the_session()
    {
        var tokens = await SignInAsync(Guest.NewNumber());
        var renewed = await (await RefreshAsync(tokens.Refresh)).ReadTokensAsync();
        using var client = renewed.Use(app);
        app.Clock.Move(_leeway * 2);

        await ShouldBeEndedAsync(tokens.Refresh);

        (await client.GetAsync(Path, Token)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        await ShouldBeEndedAsync(renewed.Refresh);
        (await app.ReadAsync(context => context.Sessions.SingleAsync(
            session => session.Id == new SessionId(tokens.Session), Token))).EndedBy.ShouldBe(SessionEnd.TokenMisused);
    }

    [Fact]
    public async Task A_repeated_refresh_after_a_lost_answer_still_works()
    {
        var tokens = await SignInAsync(Guest.NewNumber());

        (await RefreshAsync(tokens.Refresh)).EnsureSuccessStatusCode();
        (await RefreshAsync(tokens.Refresh)).EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task A_phone_unused_for_long_is_signed_out()
    {
        var tokens = await SignInAsync(Guest.NewNumber());
        app.Clock.Move(TimeSpan.FromDays(91));

        await ShouldBeEndedAsync(tokens.Refresh);
    }

    [Fact]
    public async Task Changed_tokens_are_refused()
    {
        var tokens = await SignInAsync(Guest.NewNumber());
        var parts = tokens.Access.Split('.');
        var payload = Base64UrlEncoder.Decode(parts[1]).Replace(tokens.Account.ToString(), Guid.NewGuid().ToString(), StringComparison.Ordinal);

        foreach (var changed in new[]
        {
            $"{parts[0]}.{Base64UrlEncoder.Encode(payload)}.{parts[2]}",
            $"{parts[0]}.{parts[1]}.",
            tokens.Refresh,
            "nothing",
        })
        {
            using var client = (tokens with { Access = changed }).Use(app);
            (await client.GetAsync(Path, Token)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        }

        await ShouldBeEndedAsync("nothing");
        await ShouldBeEndedAsync(tokens.Access);
        await ShouldBeEndedAsync(null);
        using var untouched = tokens.Use(app);
        (await untouched.GetAsync(Path, Token)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Signing_in_again_on_one_phone_replaces_its_session()
    {
        var guest = await Guest.CreateAsync(app);
        var first = await (await guest.SignUpAsync(Guest.NewNumber())).ReadTokensAsync();
        var second = await (await guest.SignUpAsync(Guest.NewNumber())).ReadTokensAsync();
        using var old = first.Use(app);
        using var current = second.Use(app);

        (await old.GetAsync(Path, Token)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await current.GetAsync(Path, Token)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task An_unknown_grant_is_refused()
    {
        using var client = app.CreateClient();

        var response = await Guest.ExchangeAsync(client, new Dictionary<string, string?> { ["grant_type"] = "password" });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task A_session_that_never_existed_cannot_continue()
    {
        var result = await app.UseAsync(services => services.GetRequiredService<IDispatcher>()
            .SendAsync<ContinueSession, OpenSession>(new ContinueSession(Guid.NewGuid()), Token));

        result.Errors.ShouldHaveSingleItem().Code.ShouldBe(SessionErrorCodes.Ended);
    }

    [Fact]
    public async Task Used_tokens_are_cleaned_after_a_while()
    {
        var tokens = await SignInAsync(Guest.NewNumber());
        await RefreshAsync(tokens.Refresh);
        var before = await CountTokensAsync();
        app.Clock.Move(TimeSpan.FromDays(2));

        await app.Services.GetRequiredService<CleaningService>().CleanAsync(Token);

        (await CountTokensAsync()).ShouldBeLessThan(before);
    }

    [Fact]
    public void Wrong_keys_are_refused()
    {
        var good = new TokenOptions { SigningKeys = { TestKeys.Signing }, EncryptionKeys = { TestKeys.Encryption } };
        var wrongCurve = new TokenOptions { SigningKeys = { TestKeys.CreateSigning(ECCurve.NamedCurves.nistP384) } };
        var unreadable = new TokenOptions { SigningKeys = { "key", TestKeys.Encryption } };
        var shortKey = new TokenOptions { EncryptionKeys = { TestKeys.Create(31) } };

        good.Validate(new(good)).ShouldBeEmpty();
        wrongCurve.Validate(new(wrongCurve)).ShouldHaveSingleItem();
        unreadable.Validate(new(unreadable)).ShouldHaveSingleItem();
        shortKey.Validate(new(shortKey)).ShouldHaveSingleItem();
    }

    private static Task<HttpResponseMessage> PostAsync<T>(HttpClient client, string action, T body) =>
        client.PostAsJsonAsync($"{Path}/{action}", body, AccountsApp.Format, Token);

    private static async Task<SessionView[]> ReadAsync(HttpClient client) =>
        await (await client.GetAsync(Path, Token)).ReadAsync<SessionView[]>();

    private async Task<Tokens> SignInAsync(string number) =>
        await (await (await Guest.CreateAsync(app)).SignUpAsync(number)).ReadTokensAsync();

    private async Task<HttpResponseMessage> RefreshAsync(string? token)
    {
        using var client = app.CreateClient();
        return await Guest.RefreshAsync(client, token);
    }

    private async Task ShouldBeEndedAsync(string? refreshToken)
    {
        var response = await RefreshAsync(refreshToken);
        response.StatusCode.ShouldBeOneOf(HttpStatusCode.BadRequest, HttpStatusCode.Unauthorized);
    }

    private Task<int> CountTokensAsync() => app.UseAsync(async services =>
        (int)await services.GetRequiredService<OpenIddict.Abstractions.IOpenIddictTokenManager>().CountAsync(Token));
}
