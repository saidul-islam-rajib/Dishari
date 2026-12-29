using Platform.Application;
using Platform.Evidence.Application.Visits;
using Platform.ServiceDefaults.Http;

namespace Platform.Evidence.Api.Visits;

internal static class VisitEndpoints
{
    public static void MapVisits(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapCommand<SendVisit, VisitKept>(HttpMethod.Post, "/visits");
        endpoints.MapQuery<ListVisits, Page<VisitView>>("/admin/holes/{holeId:guid}/visits");
    }
}
