namespace Platform.Evidence.Domain.Viewing;

public sealed record NightHours(int From, int To)
{
    public DateTimeOffset? FindStart(DateTimeOffset local)
    {
        var isNight = From <= To
            ? local.Hour >= From && local.Hour < To
            : local.Hour >= From || local.Hour < To;

        if (!isNight)
        {
            return null;
        }

        var midnight = local - local.TimeOfDay;
        return (local.Hour >= From ? midnight : midnight.AddDays(-1)).AddHours(From);
    }
}
