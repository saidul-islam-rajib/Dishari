using Microsoft.Extensions.DependencyInjection;
using Platform.Dangers;
using Platform.Rides.Application.Offers;
using Platform.Rides.Application.Work;
using Platform.Testing;

namespace Platform.Rides.Tests.Running;

internal static class Rides
{
    public const string OfferPath = "/work/offer";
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
}
