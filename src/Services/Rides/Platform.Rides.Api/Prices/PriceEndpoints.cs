using Platform.Domain;
using Platform.Rides.Application.Prices;
using Platform.ServiceDefaults.Http;

namespace Platform.Rides.Api.Prices;

internal static class PriceEndpoints
{
    private const string TeamPrices = "/admin/ride-prices";

    public static void MapPrices(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapCommand<AskPrices, QuoteView>(HttpMethod.Post, "/prices");
        endpoints.MapQuery<ListPrices, PricesForTeam>(TeamPrices);
        endpoints.MapCommand<SavePrice, PriceForTeam>(HttpMethod.Post, TeamPrices);
        endpoints.MapCommand<SetBusy, PriceForTeam>(HttpMethod.Post, $"{TeamPrices}/busy");
        endpoints.MapCommand<SaveFixedPrice, FixedPriceForTeam>(HttpMethod.Post, $"{TeamPrices}/fixed");
        endpoints.MapCommand<RemoveFixedPrice, Unit>(HttpMethod.Post, $"{TeamPrices}/fixed/remove");
    }
}
