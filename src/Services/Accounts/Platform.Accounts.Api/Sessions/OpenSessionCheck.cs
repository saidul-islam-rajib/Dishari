using System.Security.Claims;
using Platform.Accounts.Application.Sessions;
using Platform.Accounts.Domain.Sessions;
using Platform.Application;

namespace Platform.Accounts.Api.Sessions;

internal static class OpenSessionCheck
{
    public static void UseOpenSessions(this IApplicationBuilder app)
    {
        app.UseAuthentication();
        app.Use(async (context, next) =>
        {
            var user = context.RequestServices.GetRequiredService<ICurrentUser>();

            if (user.SessionId is { } session
                && !await context.RequestServices.GetRequiredService<ISessionStore>()
                    .IsOpenAsync(new SessionId(session), context.RequestAborted))
            {
                context.User = new ClaimsPrincipal(new ClaimsIdentity());
            }

            await next(context);
        });
    }
}
