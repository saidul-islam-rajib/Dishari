using Microsoft.AspNetCore;
using Microsoft.AspNetCore.Http;
using OpenIddict.Abstractions;
using OpenIddict.Server;
using OpenIddict.Server.AspNetCore;
using static OpenIddict.Server.AspNetCore.OpenIddictServerAspNetCoreHandlers;
using static OpenIddict.Server.OpenIddictServerEvents;

namespace Platform.Accounts.Infrastructure.Sessions;

public static class TokenCookie
{
    public const string Name = "__Host-refresh";
    public const string KeepParameter = "keep";
    public const string KeepValue = "cookie";

    internal static CookieOptions Options => new()
    {
        HttpOnly = true,
        Secure = true,
        SameSite = SameSiteMode.Strict,
        IsEssential = true,
    };

    public static void RemoveFrom(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (context.Request.Cookies.ContainsKey(Name))
        {
            context.Response.Cookies.Delete(Name, Options);
        }
    }

    internal static bool IsAsked(OpenIddictRequest? request) => (string?)request?[KeepParameter] == KeepValue;
}

internal sealed class ReadTokenCookie : IOpenIddictServerHandler<ExtractTokenRequestContext>
{
    public static OpenIddictServerHandlerDescriptor Descriptor { get; } =
        OpenIddictServerHandlerDescriptor.CreateBuilder<ExtractTokenRequestContext>()
            .UseSingletonHandler<ReadTokenCookie>()
            .SetOrder(ExtractPostRequest<ExtractTokenRequestContext>.Descriptor.Order + 1)
            .Build();

    public ValueTask HandleAsync(ExtractTokenRequestContext context)
    {
        if (context.Request?.IsRefreshTokenGrantType() == true
            && string.IsNullOrEmpty(context.Request.RefreshToken)
            && TokenCookie.IsAsked(context.Request))
        {
            context.Request.RefreshToken = context.Transaction.GetHttpRequest()?.Cookies[TokenCookie.Name];
        }

        return ValueTask.CompletedTask;
    }
}

internal sealed class WriteTokenCookie : IOpenIddictServerHandler<ApplyTokenResponseContext>
{
    public static OpenIddictServerHandlerDescriptor Descriptor { get; } =
        OpenIddictServerHandlerDescriptor.CreateBuilder<ApplyTokenResponseContext>()
            .UseSingletonHandler<WriteTokenCookie>()
            .SetOrder(int.MinValue)
            .Build();

    public ValueTask HandleAsync(ApplyTokenResponseContext context)
    {
        if (!TokenCookie.IsAsked(context.Request) || context.Transaction.GetHttpRequest() is not { } request)
        {
            return ValueTask.CompletedTask;
        }

        if (context.Response.RefreshToken is { } token)
        {
            request.HttpContext.Response.Cookies.Append(TokenCookie.Name, token, TokenCookie.Options);
            context.Response.RefreshToken = null;
        }
        else if (context.Request?.IsRefreshTokenGrantType() == true)
        {
            TokenCookie.RemoveFrom(request.HttpContext);
        }

        return ValueTask.CompletedTask;
    }
}
