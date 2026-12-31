using Platform.Domain;
using Platform.ServiceDefaults.Http;
using Platform.Support.Application.Tickets;
using Platform.Support.Domain.Tickets;

namespace Platform.Support.Api.Tickets;

internal static class TicketEndpoints
{
    private const string Path = "/tickets";
    private const string TeamPath = "/admin/tickets";

    public static void MapTickets(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapQuery<ListOwnTickets, IReadOnlyList<OwnTicket>>(Path);
        endpoints.MapQuery<ReadOwnTicket, OwnTicket>($"{Path}/{{id:guid}}");
        endpoints.MapCommand<StartTicket, OwnTicket>(HttpMethod.Post, Path);
        endpoints.MapCommand<WriteToSupport, OwnTicket>(HttpMethod.Post, $"{Path}/write");
        endpoints.MapCommand<CloseOwnTicket, OwnTicket>(HttpMethod.Post, $"{Path}/close");
        endpoints.MapQuery<ListComplaints, IReadOnlyList<ComplaintChoice>>("/ride-complaints");
        endpoints.MapCommand<AskSecondLook, OwnTicket>(HttpMethod.Post, $"{Path}/look-again");
        endpoints.MapQuery<ListTickets, IReadOnlyList<TicketRow>>(TeamPath);
        endpoints.MapQuery<ReadTicket, TicketForTeam>($"{TeamPath}/{{id:guid}}");
        endpoints.MapQuery<ListTicketMembers, IReadOnlyList<TicketMember>>($"{TeamPath}/members");
        endpoints.MapCommand<AnswerTicket, Unit>(HttpMethod.Post, $"{TeamPath}/answer");
        endpoints.MapCommand<NoteTicketCall, Unit>(HttpMethod.Post, $"{TeamPath}/call");
        endpoints.MapCommand<GiveTicket, Unit>(HttpMethod.Post, $"{TeamPath}/give");
        endpoints.MapCommand<CloseTicket, Unit>(HttpMethod.Post, $"{TeamPath}/close");
        endpoints.MapCommand<ChangeSupportName, Unit>(HttpMethod.Post, $"{TeamPath}/name");
    }
}
