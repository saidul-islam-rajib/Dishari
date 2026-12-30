using Platform.Application;
using Platform.Domain;
using Platform.Evidence.Application.Moves;
using Platform.Evidence.Application.Reports;
using Platform.Evidence.Application.Warnings;
using Platform.ServiceDefaults.Http;

namespace Platform.Evidence.Api.Reports;

internal static class ReportEndpoints
{
    public static void MapReports(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapCommand<SendReport, ReportView>(HttpMethod.Post, "/reports");
        endpoints.MapCommand<SayWarningWrong, Unit>(HttpMethod.Post, "/warnings/wrong");
        endpoints.MapCommand<SendSuddenMove, Unit>(HttpMethod.Post, "/sudden-moves");
        endpoints.MapQuery<ListOwnReports, Page<ReportView>>("/reports");
    }
}
