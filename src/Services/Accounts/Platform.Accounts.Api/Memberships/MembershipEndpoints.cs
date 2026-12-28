using Platform.Accounts.Application.Memberships;
using Platform.Application;
using Platform.Domain;
using Platform.ServiceDefaults.Http;

namespace Platform.Accounts.Api.Memberships;

internal static class MembershipEndpoints
{
    private const string Path = "/account/types";
    private const string AdminPath = "/admin/memberships";

    public static void MapMemberships(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapQuery<ReadOwnTypes, IReadOnlyList<OwnType>>(Path);
        endpoints.MapCommand<AskForType, Unit>(HttpMethod.Post, Path);
        endpoints.MapCommand<SwitchType, Unit>(HttpMethod.Put, $"{Path}/current");
        endpoints.MapQuery<ListWaitingMemberships, Page<MembershipView>>(AdminPath);
        endpoints.MapCommand<DecideMembership, Unit>(HttpMethod.Post, $"{AdminPath}/decide");
        endpoints.MapCommand<RemoveMembership, Unit>(HttpMethod.Post, $"{AdminPath}/remove");
    }
}
