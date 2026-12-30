using System.Net.Http.Json;
using Platform.Dangers;
using Platform.Live.Application.Access;
using Platform.Live.Application.Roads;
using Platform.Live.Domain.Dangers;
using Platform.Live.Domain.Roads;
using Platform.Live.Tests.Running;
using Platform.Testing;

namespace Platform.Live.Tests.Roads;

internal static class RoadSamples
{
    public const string Lines = "/admin/road-lines";
    public const string Landmarks = "/admin/landmarks";
    public static readonly Place Start = new(23.78, 90.4);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public static Place Move(this Place place, double east, double north)
    {
        const double MetresPerDegree = 111_195.08;
        return new Place(
            place.Latitude + (north / MetresPerDegree),
            place.Longitude + (east / MetresPerDegree / Math.Cos(double.DegreesToRadians(place.Latitude))));
    }

    public static RidePart Ride(
        IEnumerable<Place> places,
        RoadKind road = RoadKind.Main,
        RoadHeight height = RoadHeight.Ground,
        double accuracy = 4,
        double startsAt = 0) =>
        new(road, height, [.. places.Select((place, second) =>
            new RideFix(place.Latitude, place.Longitude, accuracy, startsAt + second))]);

    public static IEnumerable<Place> North(double metres = 500, double east = 0, double from = 0, double error = 0, int seed = 1)
    {
        var random = new Random(seed);

        for (var north = 0.0; north <= metres; north += 10)
        {
            yield return Start.Move(
                east + (error * ((2 * random.NextDouble()) - 1)), from + north + (error * ((2 * random.NextDouble()) - 1)));
        }
    }

    public static HttpClient SignInRoadTeam(this LiveApp app) =>
        app.SignIn(Permissions.ViewDangers, Permissions.ChangeDangers, Permissions.ChangeRoads);

    public static Task<HttpResponseMessage> TryLearnAsync(this HttpClient team, Guid id, params RidePart[] parts) =>
        team.PostAsJsonAsync($"{Lines}/learn", new LearnRoads(id, parts, "Test"), Responses.Format, Token);

    public static async Task<RoadRideView> LearnAsync(this HttpClient team, params RidePart[] parts) =>
        await (await team.TryLearnAsync(Guid.CreateVersion7(), parts)).ReadAsync<RoadRideView>();

    public static async Task<RoadLineView[]> ReadLinesAsync(this HttpClient team) =>
        await (await team.GetAsync(Lines, Token)).ReadAsync<RoadLineView[]>();
}
