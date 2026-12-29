using Platform.Evidence.Domain.Reports;

namespace Platform.Evidence.Tests.Reports;

public sealed class SupportTests
{
    private static readonly DateTimeOffset _start = new(2026, 12, 1, 6, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Nobody_known_counts_as_nobody() =>
        Support.Of([], TimeSpan.FromMinutes(30)).ShouldBe(new Support(0, 0));

    [Theory]
    [InlineData(30, 1)]
    [InlineData(31, 2)]
    public void A_later_report_is_a_new_trip_only_after_the_limit(int minutes, int trips)
    {
        var rider = Guid.NewGuid();
        Report[] reports = [Create(rider, minutes: minutes), Create(rider), Create(Guid.NewGuid())];
        Support.Of(reports, TimeSpan.FromMinutes(30)).ShouldBe(new Support(2, trips + 1));
    }

    [Fact]
    public void Exact_places_count_more_in_the_middle()
    {
        var middle = Support.FindMiddle(
            [Create(Guid.NewGuid(), latitude: 23.8, accuracy: 5), Create(Guid.NewGuid(), latitude: 23.9, accuracy: 10)]);
        middle.Latitude.ShouldBe(23.82, 0.0001);
        Support.FindMiddle([Create(Guid.NewGuid(), latitude: 23.8, accuracy: 0)]).Latitude.ShouldBe(23.8, 0.0001);
    }

    private static Report Create(Guid rider, int minutes = 0, double latitude = 23.8, double accuracy = 5) => new(
        new ReportId(Guid.NewGuid()),
        rider,
        new Sighting
        {
            Type = "pothole",
            Latitude = latitude,
            Longitude = 90.4,
            AccuracyMetres = accuracy,
            SeenAt = _start.AddMinutes(minutes),
        },
        [],
        _start);
}
