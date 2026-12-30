using Platform.Domain;
using Platform.ServiceDefaults.Http;
using Platform.Support.Application.Offices;

namespace Platform.Support.Api.Offices;

internal static class OfficeEndpoints
{
    private const string Offices = "/offices";
    private const string Visits = "/office-visits";
    private const string TeamOffices = "/admin/offices";
    private const string TeamVisits = "/admin/office-visits";

    public static void MapOffices(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapQuery<ListOpenOffices, IReadOnlyList<OpenOffice>>(Offices);
        endpoints.MapQuery<ListFreeTimes, IReadOnlyList<DateTimeOffset>>($"{Offices}/{{id:guid}}/times");
        endpoints.MapQuery<ListOwnVisits, IReadOnlyList<OwnVisit>>(Visits);
        endpoints.MapCommand<BookVisit, OwnVisit>(HttpMethod.Post, Visits);
        endpoints.MapCommand<MoveVisit, OwnVisit>(HttpMethod.Post, $"{Visits}/move");
        endpoints.MapCommand<CancelVisit, OwnVisit>(HttpMethod.Post, $"{Visits}/cancel");
        endpoints.MapQuery<ListOffices, IReadOnlyList<OfficeForTeam>>(TeamOffices);
        endpoints.MapCommand<SaveOffice, OfficeForTeam>(HttpMethod.Put, TeamOffices);
        endpoints.MapQuery<ListVisits, IReadOnlyList<VisitForTeam>>(TeamVisits);
        endpoints.MapCommand<RefuseVisit, Unit>(HttpMethod.Post, $"{TeamVisits}/cancel");
        endpoints.MapCommand<FinishVisit, Unit>(HttpMethod.Post, $"{TeamVisits}/finish");
    }
}
