using System.Net;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Platform.Application;
using Platform.Orders.Contracts.Events;
using Platform.Payments.Application.Payouts;
using Platform.Payments.Infrastructure.Persistence;
using Platform.Payments.Tests.Running;
using Platform.ServiceDefaults.Http;
using Platform.Testing;

namespace Platform.Payments.Tests.OwnParts;

public sealed class OwnPartTests(Containers containers)
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_person_gets_their_own_money_and_nobody_elses()
    {
        await using var app = new PaymentsApp(containers) { Heard = new HeardEvents() };
        await app.OpenCompanyAsync();
        var trip = app.Trip(new OrderParts(20_000, 0, 2_000, 0, 0), isCash: false);
        await app.PayAsync(trip.PayerId, trip.OrderId, 20_000);
        await app.FinishAsync(trip);
        using var rider = SignIn(app, trip.EarnerId);
        using var payer = SignIn(app, trip.PayerId);
        using var other = app.SignIn();
        await rider.DoAsync<OwnPlaces>("/payout-places", new AddPayoutPlace("bkash", "01712345678", "Rahim Uddin", null));

        var parts = await ReadAsync(rider);
        parts.GetProperty("payoutPlaces")[0].GetProperty("receiver").GetProperty("number").GetString().ShouldBe("01712345678");
        parts.GetProperty("earnedTrips")[0].GetProperty("fee").GetInt64().ShouldBe(2_000);
        parts.GetProperty("paidTrips").GetArrayLength().ShouldBe(0);
        (await ReadAsync(payer)).GetProperty("payments")[0].GetProperty("paisa").GetInt64().ShouldBe(20_000);
        (await ReadAsync(other)).EnumerateObject().ShouldAllBe(part => part.Value.GetArrayLength() == 0);
    }

    [Fact]
    public async Task A_guest_gets_nothing()
    {
        await using var app = new PaymentsApp(containers);
        using var guest = app.CreateClient();

        (await guest.GetAsync(OwnPartEndpoints.Path, Token)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Every_table_that_names_a_person_is_part_of_the_download()
    {
        await using var app = new PaymentsApp(containers);

        var missing = await app.UseAsync(services => Task.FromResult(PersonalFields.FindMissing(
            services.GetRequiredService<PaymentsContext>().Model.GetEntityTypes().Select(entity => entity.ClrType),
            services.GetRequiredService<IOwnParts>().Entities)));

        missing.ShouldBeEmpty();
    }

    private static HttpClient SignIn(PaymentsApp app, Guid account)
    {
        var client = app.CreateClient();
        app.SignedIn.Use(client, account);
        return client;
    }

    private static async Task<JsonElement> ReadAsync(HttpClient client) =>
        (await client.SeeAsync<JsonElement>(OwnPartEndpoints.Path)).GetProperty("parts");
}
