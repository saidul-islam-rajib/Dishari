using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Platform.Accounts.Contracts.Events;
using Platform.Application;
using Platform.Dangers;
using Platform.Persistence;
using Platform.Testing;
using Platform.Tracking.Application;
using Platform.Tracking.Application.Access;
using Platform.Tracking.Application.Meetings;
using Platform.Tracking.Application.Paths;
using Platform.Tracking.Domain.Paths;
using Platform.Tracking.Infrastructure.Meetings;
using Platform.Tracking.Infrastructure.Persistence;
using Platform.Tracking.Tests.Meetings;
using Platform.Tracking.Tests.Running;

namespace Platform.Tracking.Tests.Paths;

public sealed class PathTests(Containers containers)
{
    private const string Open = "/admin/trips/path";
    private const int Points = 25;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task The_whole_path_from_start_to_end_is_kept_once()
    {
        await using var app = new TrackingApp(containers);
        await app.SetAsync(TrackingSettings.PathPartPoints, "10");
        using var ride = await Pair.MeetAsync(app);
        await ride.Rider.DoAsync<LiveTrip>("/trips/place", ride.At(new Place(22.9999, 90)));
        using var team = app.SignIn(Permissions.ReadPaths);
        await RideAsync(app, ride);

        (await OpenAsync(team, ride)).Points.Count.ShouldBe(Points);
        await ride.FinishAsync(60);
        var path = await OpenAsync(team, ride);

        path.Points.Count.ShouldBe(Points);
        path.Points.Select(point => point.At).ShouldBeInOrder();
        path.Metres.ShouldBe(PathLength(), 1);
        (await CountAsync(app)).ShouldBe(3);
    }

    [Fact]
    public async Task Only_a_member_with_the_right_and_a_reason_opens_a_path()
    {
        await using var app = new TrackingApp(containers);
        using var ride = await Pair.MeetAsync(app);
        using var team = app.SignIn(Permissions.ReadPaths);

        (await ride.Customer.TryAsync(Open, new OpenTripPath(ride.TripId, "Complaint"))).ShouldBe([RequestErrorCodes.NotAllowed]);
        (await team.TryAsync(Open, new OpenTripPath(ride.TripId, null))).ShouldNotBeEmpty();
        (await team.TryAsync(Open, new OpenTripPath(ride.TripId, "Complaint"))).ShouldBe([PathErrorCodes.Unknown]);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task An_old_path_and_the_path_of_a_deleted_person_are_deleted(bool isOld)
    {
        await using var app = new TrackingApp(containers);
        using var ride = await Pair.MeetAsync(app);
        await RideAsync(app, ride);
        await ride.FinishAsync(60);
        (await CountAsync(app)).ShouldBe(1);

        if (isOld)
        {
            app.Clock.Move(TimeSpan.FromDays(401));
            await app.UseAsync(async services =>
            {
                foreach (var cleaner in services.GetServices<ICleaner>())
                {
                    await cleaner.CleanAsync(Token);
                }

                return true;
            });
        }
        else
        {
            await ride.HearAsync<LeavingConsumer, AccountDeleted>(new AccountDeleted(ride.CustomerId, app.Clock.GetUtcNow()));
        }

        (await CountAsync(app)).ShouldBe(0);
    }

    private static double PathLength() => new Place(23, 90).MetresTo(new Place(23 + ((Points - 1) * 0.0005), 90));

    private static async Task RideAsync(TrackingApp app, Pair ride)
    {
        await ride.StartAsync(0);

        for (var step = 0; step < Points; step++)
        {
            app.Clock.Move(TimeSpan.FromSeconds(5));
            await ride.Rider.DoAsync<LiveTrip>("/trips/place", ride.At(new Place(23 + (step * 0.0005), 90)));
        }
    }

    private static Task<TripPath> OpenAsync(HttpClient team, Pair ride) => team.DoAsync<TripPath>(Open, new OpenTripPath(ride.TripId, "Complaint"));

    private static Task<int> CountAsync(TrackingApp app) =>
        app.UseAsync(services => services.GetRequiredService<TrackingContext>().Set<PathPart>().CountAsync(Token));
}
