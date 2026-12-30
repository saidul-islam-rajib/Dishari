using Platform.Application;
using Platform.Payments.Application.Charges;
using Platform.Payments.Domain.Charges;
using Platform.ServiceDefaults.Http;

namespace Platform.Payments.Api.Charges;

internal static class ChargeEndpoints
{
    private const string Path = "/charges";
    private const string OnePath = "/charges/{kind}/{orderId:guid}";

    public static void MapCharges(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet(OnePath, async (string kind, Guid orderId, IDispatcher dispatcher, CancellationToken token) =>
            (await dispatcher.SendAsync<ReadCharge, ChargeView>(new ReadCharge(kind, orderId), token)).ToResponse());
        endpoints.MapPost($"{OnePath}/look", async (string kind, Guid orderId, IDispatcher dispatcher, CancellationToken token) =>
            (await dispatcher.SendAsync<LookAtCharge, ChargeView>(new LookAtCharge(kind, orderId), token)).ToResponse());
        endpoints.MapCommand<PayCharge, ChargeView>(HttpMethod.Post, $"{Path}/pay");
        endpoints.MapPost("/notices/{number:guid}", async (Guid number, ChargeAsker asker, CancellationToken token) =>
        {
            await asker.HearAsync(new ChargeTryId(number), token);
            return Results.Accepted();
        });
    }
}
