using System.Globalization;
using Platform.Support.Domain.Tickets;

namespace Platform.Support.Tests.Tickets;

public sealed class SupportHoursTests
{
    private static readonly TimeZoneInfo _zone = TimeZoneInfo.FindSystemTimeZoneById("Asia/Dhaka");

    [Theory]
    [InlineData(9, 21, "2027-01-10T10:00", 8, "2027-01-10T18:00")]
    [InlineData(9, 21, "2027-01-10T18:00", 8, "2027-01-11T14:00")]
    [InlineData(9, 21, "2027-01-10T23:00", 8, "2027-01-11T17:00")]
    [InlineData(9, 21, "2027-01-10T05:00", 12, "2027-01-10T21:00")]
    [InlineData(9, 21, "2027-01-10T21:00", 1, "2027-01-11T10:00")]
    [InlineData(9, 21, "2027-01-10T10:00", 30, "2027-01-12T16:00")]
    [InlineData(20, 2, "2027-01-10T19:00", 5, "2027-01-11T01:00")]
    [InlineData(20, 2, "2027-01-10T01:30", 1, "2027-01-10T20:30")]
    [InlineData(0, 24, "2027-01-10T22:00", 8, "2027-01-11T06:00")]
    [InlineData(9, 9, "2027-01-10T22:00", 8, "2027-01-11T06:00")]
    [InlineData(12, 24, "2027-01-10T23:00", 2, "2027-01-11T13:00")]
    public void Only_support_hours_count(int opens, int closes, string from, int hours, string expected) =>
        new SupportHours(opens, closes, _zone).Add(At(from), TimeSpan.FromHours(hours)).ShouldBe(At(expected));

    [Theory]
    [InlineData(9, 21, "2027-01-10T09:00", true)]
    [InlineData(9, 21, "2027-01-10T21:00", false)]
    [InlineData(20, 2, "2027-01-10T01:59", true)]
    [InlineData(20, 2, "2027-01-10T12:00", false)]
    [InlineData(5, 5, "2027-01-10T12:00", true)]
    public void The_hours_are_those_of_the_country(int opens, int closes, string at, bool isOpen) =>
        new SupportHours(opens, closes, _zone).IsOpen(At(at)).ShouldBe(isOpen);

    private static DateTimeOffset At(string local) =>
        new(DateTime.Parse(local, CultureInfo.InvariantCulture), _zone.BaseUtcOffset);
}
