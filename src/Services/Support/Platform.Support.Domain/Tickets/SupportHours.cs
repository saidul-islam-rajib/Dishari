namespace Platform.Support.Domain.Tickets;

public sealed record SupportHours(int OpensAt, int ClosesAt, TimeZoneInfo Zone)
{
    private const int HoursADay = 24;

    private bool IsAlwaysOpen => OpensAt % HoursADay == ClosesAt % HoursADay;

    public bool IsOpen(DateTimeOffset at) => IsOpen(TimeZoneInfo.ConvertTime(at, Zone).DateTime);

    public DateTimeOffset Add(DateTimeOffset from, TimeSpan work)
    {
        if (IsAlwaysOpen)
        {
            return from + work;
        }

        var at = TimeZoneInfo.ConvertTime(from, Zone).DateTime;
        var left = work;

        while (true)
        {
            if (!IsOpen(at))
            {
                at = Next(at, OpensAt);
            }

            var closes = Next(at, ClosesAt);

            if (at + left <= closes)
            {
                return new DateTimeOffset(at + left, Zone.GetUtcOffset(at + left)).ToUniversalTime();
            }

            left -= closes - at;
            at = closes;
        }
    }

    private bool IsOpen(DateTime at) => IsAlwaysOpen
        || (OpensAt < ClosesAt ? at.Hour >= OpensAt && at.Hour < ClosesAt : at.Hour >= OpensAt || at.Hour < ClosesAt);

    private static DateTime Next(DateTime at, int hour)
    {
        var today = at.Date.AddHours(hour);
        return today > at ? today : today.AddDays(1);
    }
}
