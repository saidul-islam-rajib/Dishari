using Platform.Domain;
using Platform.Identity.Application.Checks;
using Platform.Identity.Application.WorkPhotos;
using Platform.ServiceDefaults.Http;

namespace Platform.Identity.Api.WorkPhotos;

internal static class WorkPhotoEndpoints
{
    private const string Path = "/rider/work-photo";
    private const string TeamPath = "/admin/work-photos";

    public static void MapWorkPhotos(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapQuery<ReadOwnWorkPhoto, OwnWorkPhotoAnswer>(Path);
        endpoints.MapCommand<SendWorkPhoto, OwnWorkPhotoAnswer>(HttpMethod.Post, Path);
        endpoints.MapQuery<ListWorkPhotos, WorkPhotoList>(TeamPath);
        endpoints.MapCommand<AcceptWorkPhoto, Unit>(HttpMethod.Post, $"{TeamPath}/accept");
        endpoints.MapCommand<RefuseWorkPhoto, Unit>(HttpMethod.Post, $"{TeamPath}/refuse");
        endpoints.MapCommand<SwitchWorkPhoto, PersonForTeam>(HttpMethod.Post, $"{TeamPath}/switch");
    }
}
