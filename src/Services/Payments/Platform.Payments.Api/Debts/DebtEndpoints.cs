using Platform.Application;
using Platform.Payments.Application.Charges;
using Platform.Payments.Application.Debts;
using Platform.ServiceDefaults.Http;

namespace Platform.Payments.Api.Debts;

internal static class DebtEndpoints
{
    private const string Path = "/fees-owed";

    public static void MapDebts(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapQuery<ReadFeesOwed, FeesOwed>(Path);
        endpoints.MapPost($"{Path}/pay", async (IDispatcher dispatcher, CancellationToken token) =>
            (await dispatcher.SendAsync<PayFeesOwed, ChargeView>(new PayFeesOwed(), token)).ToResponse());
    }
}
