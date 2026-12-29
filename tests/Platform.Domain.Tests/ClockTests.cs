using System.Globalization;
using Microsoft.Extensions.Time.Testing;

namespace Platform.Domain.Tests;

public sealed class ClockTests
{
    [Theory]
    [InlineData("2026-12-28T17:59:59Z", "Asia/Dhaka", "2026-12-28", "2026-12-28T00:00:00+06:00")]
    [InlineData("2026-12-28T18:00:00Z", "Asia/Dhaka", "2026-12-29", "2026-12-29T00:00:00+06:00")]
    [InlineData("2026-12-31T18:00:00Z", "Asia/Dhaka", "2027-01-01", "2027-01-01T00:00:00+06:00")]
    [InlineData("2026-12-28T00:00:00Z", "UTC", "2026-12-28", "2026-12-28T00:00:00+00:00")]
    [InlineData("2026-12-28T04:59:59Z", "America/New_York", "2026-12-27", "2026-12-27T00:00:00-05:00")]
    [InlineData("2026-09-06T12:00:00Z", "America/Santiago", "2026-09-06", "2026-09-06T01:00:00-03:00")]
    [InlineData("2026-11-01T12:00:00Z", "America/Havana", "2026-11-01", "2026-11-01T00:00:00-04:00")]
    public void The_day_starts_at_local_midnight(string now, string zone, string date, string start)
    {
        var clock = new FakeTimeProvider(DateTimeOffset.Parse(now, CultureInfo.InvariantCulture));
        var timeZone = TimeZoneInfo.FindSystemTimeZoneById(zone);

        clock.GetDate(timeZone).ShouldBe(DateOnly.Parse(date, CultureInfo.InvariantCulture));
        clock.GetStartOfDay(timeZone).ShouldBe(DateTimeOffset.Parse(start, CultureInfo.InvariantCulture));
    }

    [Fact]
    public void Every_date_has_a_start_in_its_zone()
    {
        var zone = TimeZoneInfo.FindSystemTimeZoneById("Asia/Dhaka");

        new DateOnly(2028, 2, 29).GetStart(zone).ShouldBe(new DateTimeOffset(2028, 2, 29, 0, 0, 0, TimeSpan.FromHours(6)));
        Should.Throw<ArgumentNullException>(() => new DateOnly(2028, 2, 29).GetStart(null!));
    }

    [Fact]
    public void Missing_arguments_are_refused()
    {
        Should.Throw<ArgumentNullException>(() => ClockExtensions.GetDate(null!, TimeZoneInfo.Utc));
        Should.Throw<ArgumentNullException>(() => TimeProvider.System.GetDate(null!));
    }

    [Fact]
    public void Identifiers_are_unique_and_follow_time()
    {
        var clock = new FakeTimeProvider(DateTimeOffset.UnixEpoch.AddYears(50));
        var source = new TimeOrderedIdentifierSource(clock);
        var identifiers = new List<Guid>();

        for (var count = 0; count < 100; count++)
        {
            identifiers.Add(source.Next());
            clock.Advance(TimeSpan.FromMilliseconds(1));
        }

        identifiers.Distinct().Count().ShouldBe(100);
        identifiers.Select(identifier => identifier.ToString()).ShouldBeInOrder(SortDirection.Ascending, StringComparer.Ordinal);
    }
}
