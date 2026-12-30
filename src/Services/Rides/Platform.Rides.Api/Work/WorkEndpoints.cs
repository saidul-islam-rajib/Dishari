using Platform.Domain;
using Platform.Rides.Application.Work;
using Platform.ServiceDefaults.Http;

namespace Platform.Rides.Api.Work;

internal static class WorkEndpoints
{
    private const string OwnWorkPath = "/work";
    private const string Notices = "/admin/ride-notices";

    public static void MapWork(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapQuery<ReadWork, OwnWork>(OwnWorkPath);
        endpoints.MapCommand<GoOnline, OwnWork>(HttpMethod.Post, $"{OwnWorkPath}/online");
        endpoints.MapCommand<StayOnline, OwnWork>(HttpMethod.Post, $"{OwnWorkPath}/still-online");
        endpoints.MapCommand<GoOffline, OwnWork>(HttpMethod.Post, $"{OwnWorkPath}/offline");
        endpoints.MapCommand<ChooseWork, OwnWork>(HttpMethod.Post, $"{OwnWorkPath}/choices");
        endpoints.MapCommand<HeadHome, OwnWork>(HttpMethod.Post, $"{OwnWorkPath}/home");
        endpoints.MapCommand<ShowStreetCode, ShownStreetCode>(HttpMethod.Post, $"{OwnWorkPath}/street-code");
        endpoints.MapQuery<ListNotices, IReadOnlyList<NoticeForTeam>>(Notices);
        endpoints.MapCommand<AddNotice, NoticeForTeam>(HttpMethod.Post, Notices);
        endpoints.MapCommand<EndNotice, Unit>(HttpMethod.Post, $"{Notices}/end");
    }
}
