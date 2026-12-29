using Platform.Accounts.Application.Ages;
using Platform.Domain;
using Platform.ServiceDefaults.Http;

namespace Platform.Accounts.Api.Ages;

internal static class AgeEndpoints
{
    private const string Path = "/account/age";
    private const string GuardianPath = "/account/guardian";
    private const string ChildrenPath = "/account/children";

    public static void MapAges(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapQuery<ReadOwnAge, AgeView>(Path);
        endpoints.MapCommand<StateAge, AgeView>(HttpMethod.Post, Path);
        endpoints.MapCommand<AcceptGuardian, AgeView>(HttpMethod.Post, GuardianPath);
        endpoints.MapQuery<ListChildren, IReadOnlyList<ChildView>>(ChildrenPath);
        endpoints.MapCommand<StopBeingGuardian, Unit>(HttpMethod.Post, $"{ChildrenPath}/stop");
    }
}
