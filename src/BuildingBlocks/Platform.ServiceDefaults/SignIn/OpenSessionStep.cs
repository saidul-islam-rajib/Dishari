using System.Security.Claims;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Platform.Application;

namespace Platform.ServiceDefaults.SignIn;

public static class OpenSessionStep
{
    public static void UseOpenSessions(this IApplicationBuilder app)
    {
        app.UseAuthentication();
        app.Use(async (HttpContext context, RequestDelegate next) =>
        {
            var user = context.RequestServices.GetRequiredService<ICurrentUser>();

            if (user.SessionId is { } session
                && !await context.RequestServices.GetRequiredService<IOpenSessions>().IsOpenAsync(session, context.RequestAborted))
            {
                context.User = new ClaimsPrincipal(new ClaimsIdentity());
            }

            await next(context);
        });
    }
}
