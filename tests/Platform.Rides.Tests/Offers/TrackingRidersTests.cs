using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.Logging.Abstractions;
using Platform.Dangers;
using Platform.Rides.Infrastructure.Offers;
using Platform.Tracking.Contracts.Nearby;

namespace Platform.Rides.Tests.Offers;

public sealed class TrackingRidersTests
{
    private static readonly Place _place = new(10.05, 10.05);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Tracking_is_asked_for_riders_around_the_pickup()
    {
        var account = Guid.NewGuid();
        using var tracking = new PretendTracking(async (request, token) =>
        {
            request.RequestUri!.AbsolutePath.ShouldBe("/inside/riders-nearby");
            (await request.Content!.ReadFromJsonAsync<AskRidersNearby>(token)).ShouldBe(new AskRidersNearby(10.05, 10.05, 500));
            return new HttpResponseMessage { Content = JsonContent.Create(new[] { new RiderNearby(account, 10.06, 10.07, true) }) };
        });

        var rider = (await AskAsync(tracking)).ShouldHaveSingleItem();

        (rider.AccountId, rider.Place, rider.IsStanding).ShouldBe((account, new Place(10.06, 10.07), true));
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError, "")]
    [InlineData(HttpStatusCode.NotFound, "")]
    [InlineData(HttpStatusCode.OK, "no list")]
    [InlineData(HttpStatusCode.OK, "null")]
    public async Task A_wrong_answer_means_that_nobody_is_known_nearby(HttpStatusCode code, string body)
    {
        using var tracking = new PretendTracking((_, _) => Task.FromResult(
            new HttpResponseMessage(code) { Content = new StringContent(body, null, "application/json") }));

        (await AskAsync(tracking)).ShouldBeEmpty();
    }

    [Fact]
    public async Task A_lost_or_slow_tracking_means_that_nobody_is_known_nearby()
    {
        using var lost = new PretendTracking((_, _) => throw new HttpRequestException("lost"));
        using var slow = new PretendTracking(async (_, token) =>
        {
            await Task.Delay(Timeout.Infinite, token);
            return new HttpResponseMessage();
        });

        (await AskAsync(lost)).ShouldBeEmpty();
        (await AskAsync(slow)).ShouldBeEmpty();
    }

    private static async Task<IReadOnlyList<Rides.Application.Offers.NearbyRider>> AskAsync(PretendTracking tracking)
    {
        using var client = new HttpClient(tracking, disposeHandler: false)
        {
            BaseAddress = new Uri("http://tracking.test"),
            Timeout = TimeSpan.FromMilliseconds(500),
        };
        return await new TrackingRiders(client, NullLogger<TrackingRiders>.Instance).FindAsync(_place, 500, Token);
    }

    private sealed class PretendTracking(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> answer) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            answer(request, cancellationToken);
    }
}
