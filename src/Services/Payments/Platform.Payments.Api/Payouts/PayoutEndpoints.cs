using Platform.Application;
using Platform.Payments.Application.Payouts;
using Platform.ServiceDefaults.Http;

namespace Platform.Payments.Api.Payouts;

internal static class PayoutEndpoints
{
    private const string Path = "/payouts";
    private const string PlacePath = "/payout-places";
    private const string TeamPath = "/admin/payouts";

    public static void MapPayouts(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapQuery<ReadOwnMoney, OwnMoney>(Path);
        endpoints.MapPost($"{Path}/ask", async (IDispatcher dispatcher, CancellationToken token) =>
            (await dispatcher.SendAsync<AskPayout, OwnMoney>(new AskPayout(), token)).ToResponse());
        endpoints.MapCommand<AddPayoutPlace, OwnPlaces>(HttpMethod.Post, PlacePath);
        endpoints.MapCommand<RemovePayoutPlace, OwnPlaces>(HttpMethod.Post, $"{PlacePath}/remove");
        endpoints.MapQuery<ListPayouts, Page<PayoutRow>>(TeamPath);
        endpoints.MapCommand<ApprovePayout, PayoutRow>(HttpMethod.Post, $"{TeamPath}/approve");
        endpoints.MapCommand<StopPayout, PayoutRow>(HttpMethod.Post, $"{TeamPath}/stop");
    }
}
