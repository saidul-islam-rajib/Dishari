using Platform.Domain;
using Platform.ServiceDefaults.Http;
using Platform.Support.Application.Alerts;

namespace Platform.Support.Api.Alerts;

internal static class AlertEndpoints
{
    private const string Path = "/alerts";
    private const string TeamPath = "/admin/alerts";
    private const string DutyPath = "/admin/duty";

    public static void MapAlerts(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapCommand<RaiseAlert, AlertView>(HttpMethod.Post, Path);
        endpoints.MapQuery<ReadOwnAlert, AlertView>($"{Path}/{{id:guid}}");
        endpoints.MapQuery<ListAlerts, IReadOnlyList<AlertRow>>(TeamPath);
        endpoints.MapQuery<ReadAlert, AlertForTeam>($"{TeamPath}/{{id:guid}}");
        endpoints.MapCommand<TakeAlert, AlertForTeam>(HttpMethod.Post, $"{TeamPath}/take");
        endpoints.MapCommand<NoteAlertCall, AlertForTeam>(HttpMethod.Post, $"{TeamPath}/call");
        endpoints.MapCommand<CloseAlert, AlertForTeam>(HttpMethod.Post, $"{TeamPath}/close");
        endpoints.MapCommand<StartPractice, Unit>(HttpMethod.Post, $"{TeamPath}/practice");
        endpoints.MapQuery<ReadDuty, DutyView>(DutyPath);
        endpoints.MapCommand<BeginDuty, Unit>(HttpMethod.Post, $"{DutyPath}/begin");
        endpoints.MapCommand<EndDuty, Unit>(HttpMethod.Post, $"{DutyPath}/end");
    }
}
