using Platform.Accounts.Application.Roles;
using Platform.Domain;
using Platform.ServiceDefaults.Http;

namespace Platform.Accounts.Api.Roles;

internal static class RoleEndpoints
{
    private const string Path = "/admin/roles";
    private const string OwnPath = "/account/permissions";

    public static void MapRoles(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapQuery<ListOwnPermissions, IReadOnlyList<string>>(OwnPath);
        endpoints.MapQuery<ListRoles, RoleList>(Path);
        endpoints.MapCommand<CreateRole, RoleView>(HttpMethod.Post, Path);
        endpoints.MapCommand<ChangeRole, RoleView>(HttpMethod.Put, Path);
        endpoints.MapCommand<DeleteRole, Unit>(HttpMethod.Post, $"{Path}/delete");
        endpoints.MapCommand<GiveRole, Unit>(HttpMethod.Post, $"{Path}/give");
        endpoints.MapCommand<TakeRole, Unit>(HttpMethod.Post, $"{Path}/take");
    }
}
