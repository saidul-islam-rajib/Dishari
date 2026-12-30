using Platform.Domain;
using Platform.Rides.Application.Cancelling;
using Platform.ServiceDefaults.Http;

namespace Platform.Rides.Api.Cancelling;

internal static class CancelEndpoints
{
    private const string Path = "/trips/cancel";

    public static void MapCancelling(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapCommand<AskCancel, ShownCancel>(HttpMethod.Post, $"{Path}/ask");
        endpoints.MapCommand<CancelTrip, Unit>(HttpMethod.Post, Path);
    }
}
