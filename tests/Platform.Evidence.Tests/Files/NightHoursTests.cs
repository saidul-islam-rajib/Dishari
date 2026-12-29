using System.Globalization;
using Platform.Evidence.Domain.Viewing;

namespace Platform.Evidence.Tests.Files;

public sealed class NightHoursTests
{
    [Theory]
    [InlineData(23, 6, "2027-03-02T23:00:00+06:00", "2027-03-02T23:00:00+06:00")]
    [InlineData(23, 6, "2027-03-03T05:59:59+06:00", "2027-03-02T23:00:00+06:00")]
    [InlineData(23, 6, "2027-03-03T06:00:00+06:00", null)]
    [InlineData(23, 6, "2027-03-03T22:59:59+06:00", null)]
    [InlineData(1, 5, "2027-03-03T04:30:00+06:00", "2027-03-03T01:00:00+06:00")]
    [InlineData(1, 5, "2027-03-03T00:30:00+06:00", null)]
    [InlineData(4, 4, "2027-03-03T04:00:00+06:00", null)]
    public void The_night_has_a_start_only_while_it_lasts(int from, int to, string now, string? start) =>
        new NightHours(from, to).FindStart(Read(now)).ShouldBe(start is null ? null : Read(start));

    private static DateTimeOffset Read(string text) => DateTimeOffset.Parse(text, CultureInfo.InvariantCulture);
}
