using Platform.Rides.Application.Prices;
using Platform.Rides.Application.Trips;
using Platform.Testing;

namespace Platform.Rides.Tests.Running;

internal static class Customers
{
    private const string Number = "+8801000000001";

    public static HttpClient SignInCustomer(this RidesApp app, out Guid account)
    {
        var client = app.SignInWithAccount(out account);
        PretendSignIn.GiveNumber(client, Number);
        return client;
    }

    public static Task<QuoteView> AskAsync(this HttpClient customer) =>
        customer.DoAsync<QuoteView>("/prices", new AskPrices(Guid.CreateVersion7(), [Town.Pickup, Town.Goal]));

    public static BookTrip Book(QuoteView quote) => new()
    {
        Id = Guid.CreateVersion7(),
        QuoteId = quote.Id,
        Choice = quote.Choices[0].Key,
    };

    public static async Task<CustomerTrip> BookAsync(this HttpClient customer) =>
        await customer.DoAsync<CustomerTrip>("/trips", Book(await customer.AskAsync()));
}
