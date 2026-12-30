using Platform.Application;
using Platform.Domain;
using Platform.ServiceDefaults.Http;
using Platform.Tracking.Application.Meetings;

namespace Platform.Tracking.Api.Meetings;

internal static class MeetingEndpoints
{
    private const string Path = "/trips";

    public static void MapMeetings(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapQuery<ReadLiveTrip, LiveTrip>($"{Path}/{{id:guid}}/live");
        endpoints.MapQuery<ReadTripRoad, TripRoadView>($"{Path}/{{id:guid}}/road");
        endpoints.MapPost($"{Path}/place", async (SendTripPlace request, IDispatcher dispatcher, CancellationToken cancellationToken) =>
            (await dispatcher.SendAsync<SendTripPlace, LiveTrip>(request, cancellationToken)).ToResponse());
        endpoints.MapPost($"{Path}/place/stop", async (StopTripPlace request, IDispatcher dispatcher, CancellationToken cancellationToken) =>
            (await dispatcher.SendAsync<StopTripPlace, Unit>(request, cancellationToken)).ToResponse());
    }
}
