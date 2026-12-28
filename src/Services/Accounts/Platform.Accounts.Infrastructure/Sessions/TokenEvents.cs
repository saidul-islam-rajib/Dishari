using Microsoft.Extensions.DependencyInjection;
using OpenIddict.Abstractions;
using OpenIddict.Server;
using Platform.Accounts.Application.Sessions;
using Platform.Application;
using Platform.Domain;
using static OpenIddict.Abstractions.OpenIddictConstants;
using static OpenIddict.Server.OpenIddictServerEvents;
using static OpenIddict.Server.OpenIddictServerHandlers;

namespace Platform.Accounts.Infrastructure.Sessions;

internal sealed class RememberSession : IOpenIddictServerHandler<ValidateTokenContext>
{
    public const string Property = "platform.session";

    public static OpenIddictServerHandlerDescriptor Descriptor { get; } =
        OpenIddictServerHandlerDescriptor.CreateBuilder<ValidateTokenContext>()
            .UseSingletonHandler<RememberSession>()
            .SetOrder(Protection.ValidateExpirationDate.Descriptor.Order - 1)
            .Build();

    public ValueTask HandleAsync(ValidateTokenContext context)
    {
        if (context.Principal?.GetTokenType() == TokenTypeIdentifiers.RefreshToken
            && context.Principal.GetClaim(TokenClaims.Session) is { } session)
        {
            context.Transaction.Properties[Property] = session;
        }

        return ValueTask.CompletedTask;
    }
}

internal sealed class CloseSessionOnMisuse(IServiceScopeFactory scopes) : IOpenIddictServerHandler<ProcessErrorContext>
{
    public static OpenIddictServerHandlerDescriptor Descriptor { get; } =
        OpenIddictServerHandlerDescriptor.CreateBuilder<ProcessErrorContext>()
            .UseSingletonHandler<CloseSessionOnMisuse>()
            .SetOrder(int.MinValue)
            .Build();

    public async ValueTask HandleAsync(ProcessErrorContext context)
    {
        if (context.Request?.IsRefreshTokenGrantType() != true
            || !context.Transaction.Properties.TryGetValue(RememberSession.Property, out var remembered)
            || !Guid.TryParse(remembered as string, out var session))
        {
            return;
        }

        await using var scope = scopes.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IDispatcher>()
            .SendAsync<CloseMisusedSession, Unit>(new CloseMisusedSession(session), context.CancellationToken);
    }
}

public static class TokenClaims
{
    public const string Session = "sid";
}
