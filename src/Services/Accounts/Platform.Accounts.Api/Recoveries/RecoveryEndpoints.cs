using Platform.Accounts.Application.Accounts;
using Platform.Accounts.Application.Recoveries;
using Platform.Application;
using Platform.Domain;
using Platform.ServiceDefaults.Http;

namespace Platform.Accounts.Api.Recoveries;

internal static class RecoveryEndpoints
{
    private const string Path = "/recoveries";
    private const string AdminPath = "/admin/recoveries";
    private const string NumberPath = "/account/number";

    public static void MapRecoveries(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapCommand<ChangeNumber, Unit>(HttpMethod.Put, NumberPath);
        endpoints.MapCommand<RequestRecovery, RequestedRecovery>(HttpMethod.Post, Path);
        endpoints.MapQuery<ListOwnRecoveries, IReadOnlyList<OwnRecoveryView>>(Path);
        endpoints.MapCommand<ObjectToRecoveries, Unit>(HttpMethod.Post, $"{Path}/object");
        endpoints.MapQuery<ListRecoveries, Page<RecoveryView>>(AdminPath);
        endpoints.MapCommand<DecideRecovery, Unit>(HttpMethod.Post, $"{AdminPath}/decide");
    }
}
