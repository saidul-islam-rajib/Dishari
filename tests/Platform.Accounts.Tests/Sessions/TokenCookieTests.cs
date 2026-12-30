using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;
using Platform.Accounts.Application.Accounts;
using Platform.Accounts.Infrastructure.Sessions;
using Platform.Accounts.Tests.Running;
using Platform.Accounts.Tests.Staff;
using Platform.Testing;

namespace Platform.Accounts.Tests.Sessions;

public sealed class TokenCookieTests(AccountsApp app) : IClassFixture<AccountsApp>
{
    private static readonly WebApplicationFactoryClientOptions _browser = new()
    {
        BaseAddress = new Uri("https://localhost"),
        HandleCookies = true,
    };

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_browser_keeps_its_refresh_token_where_scripts_cannot_read_it()
    {
        using var browser = app.CreateClient(_browser);

        using var signedIn = await SignInAsync(browser);
        using var renewed = await RefreshAsync(browser);
        using var again = await RefreshAsync(browser);

        foreach (var response in new[] { signedIn, renewed, again })
        {
            var tokens = await response.ReadTokensAsync();
            tokens.Access.ShouldNotBeNullOrEmpty();
            tokens.Refresh.ShouldBeNull();
            var cookie = response.Headers.GetValues("Set-Cookie").ShouldHaveSingleItem();
            cookie.ShouldStartWith($"{TokenCookie.Name}=");
            cookie.ShouldContain("httponly", Case.Insensitive);
            cookie.ShouldContain("secure", Case.Insensitive);
            cookie.ShouldContain("samesite=strict", Case.Insensitive);
        }
    }

    [Fact]
    public async Task Without_a_cookie_there_is_nothing_to_renew()
    {
        using var browser = app.CreateClient(_browser);

        using var response = await RefreshAsync(browser);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task A_closed_session_removes_the_cookie()
    {
        using var browser = app.CreateClient(_browser);
        var tokens = await (await SignInAsync(browser)).ReadTokensAsync();
        using var signedIn = tokens.Use(app);
        (await signedIn.PostAsync("/sessions/sign-out", new StringContent("{}", null, "application/json"), Token))
            .EnsureSuccessStatusCode();

        using var response = await RefreshAsync(browser);

        response.IsSuccessStatusCode.ShouldBeFalse();
        using var next = await RefreshAsync(browser);
        next.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task A_phone_still_gets_its_refresh_token_and_no_cookie()
    {
        var guest = await Guest.CreateAsync(app);

        using var response = await guest.SignUpAsync(Guest.NewNumber());

        (await response.ReadTokensAsync()).Refresh.ShouldNotBeNullOrEmpty();
        response.Headers.Contains("Set-Cookie").ShouldBeFalse();
    }

    [Fact]
    public async Task People_see_their_own_name_and_number()
    {
        var person = await app.SignUpAsync();

        var own = await (await person.Client.GetAsync("/account", Token)).ReadAsync<OwnAccount>();

        own.ShouldBe(new OwnAccount(person.Account, "Salma", person.Number, Email: null, false));
        using var guest = app.CreateClient();
        (await guest.GetAsync("/account", Token)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    private async Task<HttpResponseMessage> SignInAsync(HttpClient browser)
    {
        var person = await app.HireAsync();
        app.Clock.Move(TimeSpan.FromSeconds(30));
        return await Guest.ExchangeAsync(browser, new Dictionary<string, string?>
        {
            ["grant_type"] = TokenRegistration.StaffGrant,
            ["keep"] = TokenCookie.KeepValue,
            ["number"] = person.Number,
            ["password"] = StaffSamples.Password,
            ["code"] = app.CreateCode(person.Secret!),
        });
    }

    private static Task<HttpResponseMessage> RefreshAsync(HttpClient browser) =>
        Guest.ExchangeAsync(browser, new Dictionary<string, string?>
        {
            ["grant_type"] = "refresh_token",
            ["keep"] = TokenCookie.KeepValue,
        });
}
