using Microsoft.Extensions.DependencyInjection;
using Platform.AccountsDecisions.Contracts.Events;
using Platform.Dangers;
using Platform.Domain;
using Platform.Rides.Application;
using Platform.Rides.Application.Routes;
using Platform.Rides.Domain.Routes;
using Platform.Rides.Tests.Running;
using Platform.Settings;

namespace Platform.Rides.Tests.Routes;

public sealed class RouteTests(Containers containers)
{
    private static readonly Place _start = new(10, 10);
    private static readonly Place _end = new(10.02, 10.03);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task The_same_question_always_gets_the_same_answer()
    {
        await using var app = new RidesApp(containers);
        var first = await FindAsync(app, RoadUser.Bike, _start, _end);
        var second = await FindAsync(app, RoadUser.Bike, _start, _end);

        first.Count.ShouldBe(2);
        first.Select(route => (route.Metres, route.Seconds)).ShouldBe(second.Select(route => (route.Metres, route.Seconds)));
        first[0].Seconds.ShouldBeLessThan(first[1].Seconds);
        first.ShouldAllBe(route => route.Line[0] == _start && route.Line[route.Line.Count - 1] == _end);
        ((double)first[0].Metres).ShouldBeGreaterThan(_start.MetresTo(_end));
    }

    [Fact]
    public async Task A_bike_and_a_car_have_their_own_time_on_the_same_way()
    {
        await using var app = new RidesApp(containers);
        var bike = await FindAsync(app, RoadUser.Bike, _start, _end);
        var car = await FindAsync(app, RoadUser.Car, _start, _end);
        bike[0].Metres.ShouldBe(car[0].Metres);
        bike[0].Seconds.ShouldBeLessThan(car[0].Seconds);
    }

    [Fact]
    public async Task Every_stop_lies_on_the_way()
    {
        await using var app = new RidesApp(containers);
        var stop = new Place(10.05, 10);
        var routes = await FindAsync(app, RoadUser.Car, _start, stop, _end);
        routes.ShouldAllBe(route => route.MetresFrom(stop) < 1);
        routes[0].Metres.ShouldBeGreaterThan((await FindAsync(app, RoadUser.Car, _start, _end))[0].Metres);
    }

    [Fact]
    public async Task The_longest_way_is_a_setting()
    {
        await using var app = new RidesApp(containers);
        (await AskAsync(app, RoadUser.Car, _start, new Place(-60, 100))).Errors.ShouldHaveSingleItem().Code.ShouldBe(RouteErrorCodes.NoWay);
        await app.UseAsync(async services =>
        {
            await services.GetRequiredService<IKnownSettings>().KeepAsync(
                new SettingValueChanged("rides", RideSettings.LongestKilometres, "1", 2), Token);
            return true;
        });
        (await AskAsync(app, RoadUser.Car, _start, _end)).Errors.ShouldHaveSingleItem().Code.ShouldBe(RouteErrorCodes.NoWay);
    }

    [Fact]
    public async Task The_same_place_twice_is_a_way_without_length()
    {
        await using var app = new RidesApp(containers);
        var route = (await FindAsync(app, RoadUser.Bike, _start, _start)).ShouldHaveSingleItem();
        (route.Metres, route.Seconds).ShouldBe((0, 0));
    }

    [Fact]
    public async Task A_map_company_that_does_not_answer_gives_a_clear_error()
    {
        (await FailAsync(new HttpRequestException())).ShouldBe((RouteErrorCodes.NoAnswer, ErrorKind.Unavailable));
        (await FailAsync(new TimeoutException())).ShouldBe((RouteErrorCodes.NoAnswer, ErrorKind.Unavailable));
        (await FailAsync(new TaskCanceledException())).ShouldBe((RouteErrorCodes.NoAnswer, ErrorKind.Unavailable));
        await Should.ThrowAsync<InvalidOperationException>(() => FailAsync(new InvalidOperationException()));
    }

    [Fact]
    public async Task A_stopped_request_is_not_a_missing_answer()
    {
        using var stopped = new CancellationTokenSource();
        await stopped.CancelAsync();
        await Should.ThrowAsync<OperationCanceledException>(() =>
            new RouteFinder(new BrokenMap(new OperationCanceledException())).FindAsync([_start, _end], RoadUser.Bike, stopped.Token));
    }

    [Theory]
    [InlineData(0, 0.005, 0)]
    [InlineData(0.001, 0.005, 111)]
    [InlineData(0, 0.011, 111)]
    [InlineData(0, -0.001, 111)]
    public void The_distance_from_the_way_is_measured_to_its_nearest_point(double latitude, double longitude, double metres)
    {
        var route = new Route(1000, 100, [new Place(0, 0), new Place(0, 0.01)]);
        route.MetresFrom(new Place(latitude, longitude)).ShouldBe(metres, 1);
    }

    [Fact]
    public void Lengths_are_read_in_kilometres_and_minutes()
    {
        var route = new Route(1500, 90, [_start]);
        (route.Kilometres(), route.Minutes()).ShouldBe((1.5m, 1.5m));
        route.MetresFrom(_start).ShouldBe(0);
        new Route(0, 0, [_start, _start]).MetresFrom(_start).ShouldBe(0);
    }

    private static async Task<(string Code, ErrorKind Kind)> FailAsync(Exception failure)
    {
        var error = (await new RouteFinder(new BrokenMap(failure)).FindAsync([_start, _end], RoadUser.Bike, Token)).Errors.ShouldHaveSingleItem();
        return (error.Code, error.Kind);
    }

    private static async Task<IReadOnlyList<Route>> FindAsync(RidesApp app, RoadUser user, params Place[] stops) =>
        (await AskAsync(app, user, stops)).Value;

    private static Task<Result<IReadOnlyList<Route>>> AskAsync(RidesApp app, RoadUser user, params Place[] stops) =>
        app.UseAsync(services => services.GetRequiredService<RouteFinder>().FindAsync(stops, user, Token));

    private sealed class BrokenMap(Exception failure) : IMapCompany
    {
        public Task<IReadOnlyList<Route>> FindAsync(IReadOnlyList<Place> stops, RoadUser user, CancellationToken cancellationToken) =>
            Task.FromException<IReadOnlyList<Route>>(failure);
    }
}
