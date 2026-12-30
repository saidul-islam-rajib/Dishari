namespace Platform.Rides.Domain.Areas;

public sealed record OpeningHours(DayOfWeek Day, TimeOnly From, TimeOnly To)
{
    internal bool EndsNextDay => To <= From;

    internal bool Holds(DateTime at)
    {
        var time = TimeOnly.FromDateTime(at);
        var isSameDay = at.DayOfWeek == Day && time >= From && (EndsNextDay || time < To);
        var isNextDay = EndsNextDay && at.AddDays(-1).DayOfWeek == Day && time < To;
        return isSameDay || isNextDay;
    }

    internal DateTime NextStart(DateTime after)
    {
        const int DaysInWeek = 7;
        var days = ((int)Day - (int)after.DayOfWeek + DaysInWeek) % DaysInWeek;
        var start = DateOnly.FromDateTime(after).AddDays(days).ToDateTime(From);
        return start > after ? start : start.AddDays(DaysInWeek);
    }
}
