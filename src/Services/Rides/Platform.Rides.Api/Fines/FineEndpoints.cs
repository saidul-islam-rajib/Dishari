using Platform.Domain;
using Platform.Rides.Application.Fines;
using Platform.ServiceDefaults.Http;

namespace Platform.Rides.Api.Fines;

internal static class FineEndpoints
{
    private const string Own = "/fines";
    private const string Team = "/admin/fines";
    private const string Cancels = "/admin/ride-cancels";
    private const string Pauses = "/admin/ride-pauses";

    public static void MapFines(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapQuery<ReadOwnFines, OwnFines>(Own);
        endpoints.MapCommand<QuestionFine, OwnFine>(HttpMethod.Post, $"{Own}/question");
        endpoints.MapQuery<ListFines, IReadOnlyList<TeamFine>>(Team);
        endpoints.MapCommand<AnswerFine, TeamFine>(HttpMethod.Post, $"{Team}/answer");
        endpoints.MapQuery<ListCancels, IReadOnlyList<TeamCancel>>(Cancels);
        endpoints.MapCommand<DecideCancel, TeamCancel>(HttpMethod.Post, $"{Cancels}/decide");
        endpoints.MapQuery<ListPauses, IReadOnlyList<TeamPause>>(Pauses);
        endpoints.MapCommand<LiftPause, Unit>(HttpMethod.Post, $"{Pauses}/lift");
    }
}
