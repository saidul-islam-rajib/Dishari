using Microsoft.Extensions.DependencyInjection;
using Platform.Dangers;
using Platform.Rides.Application.Offers;
using Platform.Rides.Application.Trips;
using Platform.Rides.Application.Work;
using Platform.Rides.Domain.Trips;
using Platform.Testing;

namespace Platform.Rides.Tests.Running;

internal static class Rides
{
    public const string OfferPath = "/work/offer";
    public const string TripPath = "/trips";
    public const string WorkPath = "/work/trip";

    public static Place Near { get; } = new(10.051, 10.05);

    public static Place Farther { get; } = new(10.06, 10.05);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public static async Task<HttpClient> StartAsync(RidesApp app)
    {
        using var team = app.SignInTeam();
        await Town.OpenAsync(app, team);
        return app.SignInCustomer(out _);
    }

    public static async Task<(HttpClient Client, Guid Account)> AddRiderAsync(
        RidesApp app, Place place, bool? isWoman = null, string vehicle = "Motorbike")
    {
        var client = app.SignInWithAccount(out var account);
        await app.LearnRiderAsync(account, isWoman: isWoman, vehicle: vehicle);
        await client.DoAsync<OwnWork>("/work/online", new GoOnline());
        app.Nearby.Put(account, place);
        return (client, account);
    }

    public static async Task AcceptAsync(RidesApp app, HttpClient rider)
    {
        await LookAsync(app);
        var offer = (await rider.SeeAsync<OfferAnswer>(OfferPath)).Offer!;
        await rider.DoAsync<TripAnswer>(OfferPath, new AnswerOffer(offer.Id, true));
    }

    public static Task<bool> LookAsync(RidesApp app) => app.UseAsync(async services =>
    {
        await services.GetRequiredService<RiderSearch>().LookAsync(Token);
        return true;
    });

    public static async Task<(HttpClient Customer, HttpClient Rider, CustomerTrip Trip)> AcceptedAsync(
        RidesApp app, Place? place = null, TripWishes? wishes = null)
    {
        var customer = await StartAsync(app);
        var (rider, _) = await AddRiderAsync(app, place ?? Near);
        var trip = await customer.DoAsync<CustomerTrip>(TripPath, Customers.Book(await customer.AskAsync()) with { Wishes = wishes });
        await AcceptAsync(app, rider);
        return (customer, rider, trip);
    }

    public static async Task<(HttpClient Customer, HttpClient Rider, CustomerTrip Trip)> RidingAsync(RidesApp app)
    {
        var (customer, rider, trip) = await AcceptedAsync(app);
        await rider.DoAsync<RiderTrip>($"{WorkPath}/arrive", new ArriveAtPickup(trip.Id, null));
        await DriveOffAsync(customer, rider, trip.Id);
        return (customer, rider, trip);
    }

    public static async Task DriveOffAsync(HttpClient customer, HttpClient rider, Guid trip) =>
        (await rider.DoAsync<RiderTrip>($"{WorkPath}/start", new StartTrip(trip, await CodeAsync(customer, trip), null))).State.ShouldBe(TripState.Riding);

    public static async Task<string> CodeAsync(HttpClient customer, Guid trip) => (await SeeAsync(customer, trip)).Code!;

    public static Task<CustomerTrip> SeeAsync(HttpClient customer, Guid trip) => customer.SeeAsync<CustomerTrip>($"{TripPath}/{trip}");
}
