using Platform.Dangers;
using Platform.Rides.Domain.Prices;
using Platform.Rides.Domain.Routes;
using Platform.Rides.Domain.Trips;

namespace Platform.Rides.Tests.Trips;

public sealed class FairPartTests
{
    private static readonly Route _route = new(2000, 300, [new Place(10, 10), new Place(10.01, 10), new Place(10.01, 10.01)]);
    private static readonly Price _price = new(
        [new(PricePartKind.Start, 3_000), new(PricePartKind.Distance, 7_000), new(PricePartKind.Waiting, 400)]);

    [Theory]
    [InlineData(10, 10, 0)]
    [InlineData(9.9, 10, 0)]
    [InlineData(10.005, 10, 0.25)]
    [InlineData(10.01, 10, 0.5)]
    [InlineData(10.02, 10.005, 0.75)]
    [InlineData(10.01, 10.01, 1)]
    [InlineData(10.01, 10.5, 1)]
    public void The_driven_part_is_measured_along_the_road(double latitude, double longitude, double share) =>
        _route.ShareAt(new Place(latitude, longitude)).ShouldBe(share, 0.01);

    [Fact]
    public void A_road_without_length_has_no_part()
    {
        (_route with { Line = [new Place(10, 10)] }).ShareAt(new Place(10, 10)).ShouldBe(0);
        (_route with { Line = [new Place(10, 10), new Place(10, 10)] }).ShareAt(new Place(10, 10)).ShouldBe(0);
    }

    [Theory]
    [InlineData(0, false, 400)]
    [InlineData(0, true, 3_400)]
    [InlineData(0.5, true, 5_400)]
    [InlineData(1, false, 10_400)]
    [InlineData(2, false, 10_400)]
    [InlineData(-1, false, 400)]
    public void Waiting_is_always_paid_and_the_rest_by_the_driven_part(double share, bool keepsStart, long paisa) =>
        _price.PartFor(share, keepsStart).ShouldBe(paisa);

    [Theory]
    [InlineData(0, 0)]
    [InlineData(5, 0)]
    [InlineData(5.99, 0)]
    [InlineData(6, 200)]
    [InlineData(15, 2_000)]
    [InlineData(90, 2_000)]
    [InlineData(-3, 0)]
    public void Waiting_is_free_at_first_and_has_a_highest_price(double minutes, long paisa) =>
        new WaitingRule(5, 10, 200).CostOf(TimeSpan.FromMinutes(minutes)).ShouldBe(paisa);
}
