using Platform.Accounts.Application.Accounts;
using Platform.Accounts.Application.Sessions;
using Platform.Domain;
using Platform.ServiceDefaults.Http;

namespace Platform.Accounts.Api.Sessions;

internal static class SessionEndpoints
{
    private const string Path = "/sessions";

    public static void MapSessions(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapQuery<ReadOwnAccount, OwnAccount>("/account");
        endpoints.MapQuery<ListOwnSessions, IReadOnlyList<SessionView>>(Path);
        endpoints.MapCommand<SignOut, Unit>(HttpMethod.Post, $"{Path}/sign-out");
        endpoints.MapCommand<SignOutEverywhere, Unit>(HttpMethod.Post, $"{Path}/sign-out-everywhere");
    }
}
