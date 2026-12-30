using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore;
using Microsoft.AspNetCore.Authentication;
using OpenIddict.Abstractions;
using OpenIddict.Server.AspNetCore;
using Platform.Accounts.Application;
using Platform.Accounts.Application.Codes;
using Platform.Accounts.Application.Phones;
using Platform.Accounts.Application.QuickKeys;
using Platform.Accounts.Application.SecondLocks;
using Platform.Accounts.Application.Sessions;
using Platform.Accounts.Application.Staff;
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
        var session = request.GrantType switch
        {
            GrantTypes.RefreshToken => await ContinueAsync(context, dispatcher, cancellationToken),
            TokenRegistration.StaffGrant => await SignInStaffAsync(request, dispatcher, cancellationToken),
            TokenRegistration.QuickKeyGrant => await SignInQuicklyAsync(request, dispatcher, cancellationToken),
            _ => await ConfirmAsync(request, dispatcher, cancellationToken),
        };

        if (!session.Succeeded)
        {
            TokenCookie.RemoveFrom(context);
            return session.ToResponse();
        }

        var number = await dispatcher.SendAsync<ReadSessionNumber, SessionNumber>(
            new ReadSessionNumber(session.Value.AccountId), cancellationToken);
        return Results.SignIn(
            CreatePrincipal(session.Value, number.Value.Number, await settings.ReadAsync(cancellationToken)),
            authenticationScheme: OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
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
                ReadPhone(request),
                ReadId(request, "request_id"),
                request.Code,
                (string?)request["name"],
                (bool?)request["not_my_account"] ?? false,
                new SecondCode(
                    (string?)request["second_code"],
                    request["second_request_id"] is null ? null : ReadId(request, "second_request_id"))),
            cancellationToken);

    private static Task<Result<OpenSession>> SignInStaffAsync(
        OpenIddictRequest request,
        IDispatcher dispatcher,
        CancellationToken cancellationToken) => dispatcher.SendAsync<SignInStaff, OpenSession>(
            new SignInStaff(
                request["phone_id"] is null ? null : ReadPhone(request),
                (string?)request["number"],
                request.Password,
                request.Code),
            cancellationToken);

    private static Task<Result<OpenSession>> SignInQuicklyAsync(
        OpenIddictRequest request,
        IDispatcher dispatcher,
        CancellationToken cancellationToken) => dispatcher.SendAsync<SignInQuickly, OpenSession>(
            new SignInQuickly(ReadPhone(request), ReadBytes((string?)request["answer"])),
            cancellationToken);

    private static byte[]? ReadBytes(string? text)
    {
        var bytes = new byte[text?.Length ?? 0];
        return Convert.TryFromBase64String(text ?? string.Empty, bytes, out var length) ? bytes[..length] : null;
    }

    private static PhoneProof ReadPhone(OpenIddictRequest request) =>
        new(ReadId(request, "phone_id"), (string?)request["phone_secret"]);

    private static Guid ReadId(OpenIddictRequest request, string name) =>
        Guid.TryParse((string?)request[name], out var id) ? id : Guid.Empty;

    private static ClaimsPrincipal CreatePrincipal(OpenSession session, string? number, SettingValues settings)
    {
        var identity = new ClaimsIdentity(OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
        identity.SetClaim(Claims.Subject, session.AccountId.ToString());
        identity.SetClaim(TokenClaims.Session, session.SessionId.ToString());
        identity.SetClaim(RequestUser.TwoStepsClaim, session.TwoSteps.ToString());
        identity.SetClaim(RequestUser.PhoneNumberClaim, number);
        identity.SetDestinations(_ => [Destinations.AccessToken]);

        var principal = new ClaimsPrincipal(identity);
        principal.SetScopes(Scopes.OfflineAccess);
        principal.SetAccessTokenLifetime(settings.Seconds(AccountSettings.AccessSeconds));
        principal.SetRefreshTokenLifetime(session.TwoSteps
            ? TimeSpan.FromHours(settings.WholeNumber(AccountSettings.StaffSessionHours))
            : TimeSpan.FromDays(settings.WholeNumber(AccountSettings.SessionDays)));
        return principal;
    }
}
