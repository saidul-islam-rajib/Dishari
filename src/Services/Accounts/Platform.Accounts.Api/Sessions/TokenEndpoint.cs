using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore;
using Microsoft.AspNetCore.Authentication;
using OpenIddict.Abstractions;
using OpenIddict.Server.AspNetCore;
using Platform.Accounts.Application;
using Platform.Accounts.Application.Codes;
using Platform.Accounts.Application.Phones;
using Platform.Accounts.Application.Sessions;
using Platform.Accounts.Infrastructure.Sessions;
using Platform.Application;
using Platform.Domain;
using Platform.ServiceDefaults.Http;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace Platform.Accounts.Api.Sessions;

internal static class TokenEndpoint
{
    public static void MapTokens(this IEndpointRouteBuilder endpoints) =>
        endpoints.MapPost($"/{TokenRegistration.TokenPath}", ExchangeAsync);

    private static async Task<IResult> ExchangeAsync(
        HttpContext context,
        IDispatcher dispatcher,
        ISettings settings,
        CancellationToken cancellationToken)
    {
        var request = context.GetOpenIddictServerRequest()!;
        var session = request.IsRefreshTokenGrantType()
            ? await ContinueAsync(context, dispatcher, cancellationToken)
            : await ConfirmAsync(request, dispatcher, cancellationToken);

        return session.Succeeded
            ? Results.SignIn(
                CreatePrincipal(session.Value, await settings.ReadAsync(cancellationToken)),
                authenticationScheme: OpenIddictServerAspNetCoreDefaults.AuthenticationScheme)
            : session.ToResponse();
    }

    private static async Task<Result<OpenSession>> ContinueAsync(
        HttpContext context,
        IDispatcher dispatcher,
        CancellationToken cancellationToken)
    {
        var ticket = await context.AuthenticateAsync(OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
        var session = Guid.Parse(ticket.Principal!.GetClaim(TokenClaims.Session)!, CultureInfo.InvariantCulture);
        return await dispatcher.SendAsync<ContinueSession, OpenSession>(new ContinueSession(session), cancellationToken);
    }

    private static Task<Result<OpenSession>> ConfirmAsync(
        OpenIddictRequest request,
        IDispatcher dispatcher,
        CancellationToken cancellationToken) => dispatcher.SendAsync<ConfirmCode, OpenSession>(
            new ConfirmCode(
                new PhoneProof(ReadId(request, "phone_id"), (string?)request["phone_secret"]),
                ReadId(request, "request_id"),
                request.Code,
                (string?)request["name"],
                (bool?)request["not_my_account"] ?? false),
            cancellationToken);

    private static Guid ReadId(OpenIddictRequest request, string name) =>
        Guid.TryParse((string?)request[name], out var id) ? id : Guid.Empty;

    private static ClaimsPrincipal CreatePrincipal(OpenSession session, SettingValues settings)
    {
        var identity = new ClaimsIdentity(OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
        identity.SetClaim(Claims.Subject, session.AccountId.ToString());
        identity.SetClaim(TokenClaims.Session, session.SessionId.ToString());
        identity.SetDestinations(_ => [Destinations.AccessToken]);

        var principal = new ClaimsPrincipal(identity);
        principal.SetScopes(Scopes.OfflineAccess);
        principal.SetAccessTokenLifetime(settings.Seconds(AccountSettings.AccessSeconds));
        principal.SetRefreshTokenLifetime(TimeSpan.FromDays(settings.WholeNumber(AccountSettings.SessionDays)));
        return principal;
    }
}
