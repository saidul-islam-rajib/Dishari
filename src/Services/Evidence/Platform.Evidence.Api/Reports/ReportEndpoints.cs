using Platform.Application;
using Platform.Evidence.Application.Reports;
using Platform.ServiceDefaults.Http;

namespace Platform.Evidence.Api.Reports;

internal static class ReportEndpoints
{
    public static void MapReports(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapCommand<SendReport, ReportView>(HttpMethod.Post, "/reports");
        endpoints.MapQuery<ListOwnReports, Page<ReportView>>("/reports");
    }
}
