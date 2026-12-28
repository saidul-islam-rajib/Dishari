using Platform.Accounts.Application.Staff;
using Platform.Application;
using Platform.Domain;
using Platform.ServiceDefaults.Http;

namespace Platform.Accounts.Api.Staff;

internal static class StaffEndpoints
{
    private const string Path = "/staff";
    private const string AdminPath = "/admin/staff";

    public static void MapStaff(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapCommand<SetUpFirstOwner, Invitation>(HttpMethod.Post, $"{Path}/first-owner");
        endpoints.MapCommand<ReadInvitation, SecondStepSetup>(HttpMethod.Post, $"{Path}/invitation");
        endpoints.MapCommand<JoinStaff, SpareCodes>(HttpMethod.Post, $"{Path}/join");
        endpoints.MapQuery<ListStaff, Page<StaffView>>(AdminPath);
        endpoints.MapCommand<InviteStaff, Invitation>(HttpMethod.Post, AdminPath);
        endpoints.MapCommand<BlockStaff, Unit>(HttpMethod.Post, $"{AdminPath}/block");
        endpoints.MapCommand<ResetStaff, Invitation>(HttpMethod.Post, $"{AdminPath}/reset");
    }
}
