using System.Net;
using Platform.Application;
using Platform.Dangers;
using Platform.Support.Contracts.Events;
using Platform.Testing;
using Platform.Tracking.Application;
using Platform.Tracking.Application.Meetings;
using Platform.Tracking.Application.Shares;
using Platform.Tracking.Domain.Meetings;
using Platform.Tracking.Infrastructure.Shares;
using Platform.Tracking.Tests.Meetings;
using Platform.Tracking.Tests.Running;

namespace Platform.Tracking.Tests.Shares;

public sealed class ShareTests(Containers containers)
{
    private const string Path = "/trips/links";
    private static readonly Place _rider = new(23.001, 90);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task A_link_shows_the_ride_to_somebody_without_an_account_until_it_ends(bool isFinished)
    {
        await using var app = new TrackingApp(containers);
        using var ride = await Pair.MeetAsync(app);
        using var sister = app.CreateClient();
        var link = await ride.Customer.DoAsync<NewShare>(Path, new ShareTrip(ride.TripId));
        await ride.StartAsync(1);
        await ride.Rider.DoAsync<LiveTrip>("/trips/place", ride.At(_rider));

        var seen = await sister.DoAsync<SharedTrip>($"{Path}/see", See(link));

        (seen.State, seen.Rider!.Place).ShouldBe((MeetingState.Riding, _rider));
        (await ride.Customer.SeeAsync<OwnShare[]>($"/trips/{ride.TripId}/links")).ShouldHaveSingleItem().SeenAt.ShouldNotBeNull();
        await (isFinished ? ride.FinishAsync(2) : ride.CancelAsync(2));
        (await sister.TryAsync($"{Path}/see", See(link))).ShouldBe([ShareErrorCodes.Over]);
        (await ride.Customer.TryAsync(Path, new ShareTrip(ride.TripId))).ShouldBe([MeetingErrorCodes.Unknown]);
    }

    [Fact]
    public async Task A_link_taken_back_or_guessed_shows_nothing()
    {
        await using var app = new TrackingApp(containers);
        using var ride = await Pair.MeetAsync(app);
        using var stranger = app.SignIn();
        var link = await ride.Customer.DoAsync<NewShare>(Path, new ShareTrip(ride.TripId));

        (await stranger.TryAsync($"{Path}/stop", new StopShare(link.Id))).ShouldBe([ShareErrorCodes.Unknown]);
        (await stranger.TryAsync(Path, new ShareTrip(ride.TripId))).ShouldBe([MeetingErrorCodes.Unknown]);
        (await stranger.SeeAsync<OwnShare[]>($"/trips/{ride.TripId}/links")).ShouldBeEmpty();
        (await ride.Customer.TryAsync($"{Path}/stop", new StopShare(link.Id))).ShouldBeEmpty();

        (await stranger.TryAsync($"{Path}/see", See(link))).ShouldBe([ShareErrorCodes.Over]);
        (await stranger.TryAsync($"{Path}/see", new SeeSharedTrip("guess"))).ShouldBe([ShareErrorCodes.Over]);
        (await stranger.TryAsync($"{Path}/see", new SeeSharedTrip(null))).ShouldBe([ShareErrorCodes.Over]);
    }

    [Fact]
    public async Task One_person_shares_a_ride_with_only_so_many_links()
    {
        await using var app = new TrackingApp(containers);
        await app.SetAsync(TrackingSettings.MostLinks, "1");
        using var ride = await Pair.MeetAsync(app);
        await ride.Customer.DoAsync<NewShare>(Path, new ShareTrip(ride.TripId));

        (await ride.Customer.TryAsync(Path, new ShareTrip(ride.TripId))).ShouldBe([ShareErrorCodes.TooMany]);
        (await ride.Rider.TryAsync(Path, new ShareTrip(ride.TripId))).ShouldBeEmpty();
    }

    [Fact]
    public async Task A_link_that_Support_made_works_and_counts_once()
    {
        await using var app = new TrackingApp(containers);
        using var ride = await Pair.MeetAsync(app);
        using var sister = app.CreateClient();
        var code = LinkCode.Create();
        var wanted = new TripShareWanted(
            Guid.CreateVersion7(), ride.TripId, ride.CustomerId, Convert.ToBase64String(LinkCode.Hash(code)), app.Clock.GetUtcNow());

        await ride.HearAsync<TripShareWantedConsumer, TripShareWanted>(wanted);
        await ride.HearAsync<TripShareWantedConsumer, TripShareWanted>(wanted);

        (await sister.DoAsync<SharedTrip>($"{Path}/see", new SeeSharedTrip(code))).State.ShouldBe(MeetingState.Coming);
        (await ride.Customer.SeeAsync<OwnShare[]>($"/trips/{ride.TripId}/links")).Length.ShouldBe(1);
    }

    [Fact]
    public async Task A_guest_can_not_share()
    {
        await using var app = new TrackingApp(containers);
        using var guest = app.CreateClient();

        (await guest.TryAsync(Path, new ShareTrip(Guid.CreateVersion7()))).ShouldBe([RequestErrorCodes.SignInRequired]);
        (await guest.GetAsync($"/trips/{Guid.CreateVersion7()}/links", Token)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    private static SeeSharedTrip See(NewShare share) => new(share.Link.Split('#')[1]);
}
