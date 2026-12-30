using System.Net;
using System.Net.Http.Json;
using Platform.Application;
using Platform.Live.Application.Access;
using Platform.Live.Application.Rides;
using Platform.Live.Domain.Rides;
using Platform.Live.Tests.Running;
using Platform.Testing;

namespace Platform.Live.Tests.Rides;

public sealed class RideSpeedTests(Containers containers)
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task The_team_sees_that_riders_with_a_warning_slow_down_more()
    {
        await using var app = new LiveApp(containers);
        using var phone = app.CreateClient();
        using var team = app.SignIn(Permissions.ViewDangers);
        var speeds = new PassSpeeds { Warned = Drops(12, 14, 16), Late = Drops(6), Silent = Drops(1, 2, 3) };

        foreach (var (vehicle, model) in new[] { (Vehicle.Motorbike, "One"), (Vehicle.Scooter, "Two"), (Vehicle.Bicycle, "Three"), (Vehicle.Motorbike, "One") })
        {
            await SendAsync(phone, speeds, vehicle, Seat.Driver, model);
        }

        await SendAsync(phone, new PassSpeeds { Warned = Drops(100, 100) }, Vehicle.Bus, Seat.Passenger, "Four");
        var early = await ReadAsync(team);
        early.Comparison.ShouldBe(new SpeedComparison(SpeedEffect.TooEarly, null, null));
        (early.LeastPasses, early.LeastKinds).ShouldBe((100, 3));

        for (var ride = 0; ride < 30; ride++)
        {
            await SendAsync(phone, speeds, Vehicle.Motorbike, Seat.Driver, "One");
        }

        var known = await ReadAsync(team);
        known.Comparison.Effect.ShouldBe(SpeedEffect.Slower);
        known.Comparison.Difference!.Value.ShouldBe(12, 0.001);
        known.HasEnoughKinds.ShouldBeTrue();
        (known.Warned.Passes, known.Late.Passes, known.Silent.Passes).ShouldBe((102, 34, 102));
        known.Warned.SpeedKmh!.Value.ShouldBe(40, 0.001);
        known.Vehicles.Select(kind => (kind.Name, kind.Rides)).ShouldBe([("Motorbike", 32), ("Bicycle", 1), ("Scooter", 1)]);
        known.Phones.Select(kind => kind.Name).ShouldBe(["One", "Three", "Two"]);
    }

    [Fact]
    public async Task One_kind_of_phone_and_rides_without_speeds_are_said_openly()
    {
        await using var app = new LiveApp(containers);
        using var phone = app.CreateClient();
        using var team = app.SignIn(Permissions.ViewDangers);
        (await ReadAsync(team)).Vehicles.ShouldBeEmpty();

        await SendAsync(phone, new PassSpeeds(), Vehicle.Motorbike, Seat.Driver, "One");
        await SendAsync(phone, new PassSpeeds(), null, Seat.Driver, null);

        var known = await ReadAsync(team);
        known.HasEnoughKinds.ShouldBeFalse();
        known.Warned.ShouldBe(new SpeedGroup(0, null, null));
        known.Vehicles.ShouldHaveSingleItem().Rides.ShouldBe(1);
        known.Phones.ShouldHaveSingleItem().Name.ShouldBe("One");

        app.Clock.Move(TimeSpan.FromDays(7 * 9));
        (await ReadAsync(team)).Phones.ShouldBeEmpty();
    }

    [Fact]
    public async Task Impossible_speeds_and_long_phone_names_are_refused()
    {
        await using var app = new LiveApp(containers);
        using var phone = app.CreateClient();
        SpeedSums[] wrong =
        [
            new() { Passes = -1 },
            new() { Passes = 10_001 },
            new() { Passes = 1, Speed = 251 },
            new() { Passes = 1, Speed = -1 },
            new() { Passes = 1, Drop = -251 },
            new() { Passes = 1, DropSquares = -1 },
            new() { Passes = 1, DropSquares = 62_501 },
            new() { Drop = 1 },
        ];

        foreach (var sums in wrong)
        {
            (await PostAsync(phone, new PassSpeeds { Silent = sums }, null, null, null)).ShouldBe([RequestErrorCodes.OutOfRange]);
        }

        (await PostAsync(phone, new PassSpeeds { Late = null! }, null, null, null)).ShouldBe([RequestErrorCodes.OutOfRange]);
        (await PostAsync(phone, null, null, null, null)).ShouldBe([RequestErrorCodes.OutOfRange]);
        (await PostAsync(phone, new PassSpeeds(), null, null, new string('a', 65))).ShouldBe([RequestErrorCodes.TooLong]);
    }

    [Fact]
    public async Task Only_the_team_reads_the_speeds()
    {
        await using var app = new LiveApp(containers);
        using var guest = app.CreateClient();
        using var other = app.SignIn(Permissions.ChangeRoads);

        (await guest.GetAsync("/admin/ride-speeds", Token)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await other.GetAsync("/admin/ride-speeds", Token)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public void The_answer_follows_the_difference_and_how_sure_it_is()
    {
        var strong = Drops(9, 10, 11);
        var none = Drops(0, 1, 2);
        var wild = Drops(-30, 0, 33);

        SpeedComparison.Of(strong, none, 3).Effect.ShouldBe(SpeedEffect.Slower);
        SpeedComparison.Of(none, strong, 3).Effect.ShouldBe(SpeedEffect.Faster);
        SpeedComparison.Of(wild, none, 3).Effect.ShouldBe(SpeedEffect.NoDifference);
        SpeedComparison.Of(strong, none, 4).Effect.ShouldBe(SpeedEffect.TooEarly);
        SpeedComparison.Of(Drops(9), Drops(1), 1).Effect.ShouldBe(SpeedEffect.TooEarly);
        SpeedComparison.Of(strong, strong, 3).Difference.ShouldBe(0);
        SpeedComparison.Of(strong, none, 3).Margin!.Value.ShouldBe(1.96 * Math.Sqrt(2.0 / 3), 0.001);
        Drops(2, 2, 2).ErrorSquare().ShouldBe(0);
        (Drops(1) + Drops(2)).ShouldBe(Drops(1, 2));
    }

    private static SpeedSums Drops(params double[] drops) => new()
    {
        Passes = drops.Length,
        Speed = 40 * drops.Length,
        Drop = drops.Sum(),
        DropSquares = drops.Sum(drop => drop * drop),
    };

    private static async Task<RideSpeeds> ReadAsync(HttpClient team) =>
        await (await team.GetAsync("/admin/ride-speeds", Token)).ReadAsync<RideSpeeds>();

    private static async Task SendAsync(HttpClient phone, PassSpeeds speeds, Vehicle? vehicle, Seat? seat, string? model) =>
        (await PostAsync(phone, speeds, vehicle, seat, model)).ShouldBeEmpty();

    private static async Task<string[]> PostAsync(HttpClient phone, PassSpeeds? speeds, Vehicle? vehicle, Seat? seat, string? model)
    {
        var counts = new RideCounts { Minutes = 60, Speeds = speeds! };
        using var answer = await phone.PostAsJsonAsync(
            "/ride-reports", new SendRideReport(Guid.CreateVersion7(), "android", "1.0.0", counts, vehicle, seat, model), Token);
        return answer.IsSuccessStatusCode ? [] : [.. await answer.ReadCodesAsync()];
    }
}
