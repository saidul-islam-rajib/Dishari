using Platform.Accounts.Application.RideNumbers;
using Platform.ServiceDefaults.Http;

namespace Platform.Accounts.Api.RideNumbers;

internal static class RideNumberEndpoints
{
    public static void MapRideNumbers(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapCommand<ShowNumber, NumberChoice>(HttpMethod.Post, "/account/number-for-riders");
        endpoints.MapQuery<ReadRideNumber, RideNumber>("/rides/{id}/number");
    }
}
