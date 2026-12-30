namespace Platform.Payments.Domain.Checks;

public sealed class CheckedDay
{
    public CheckedDay(DateOnly day, int payments, int differences, DateTimeOffset now) =>
        (Day, Payments, Differences, CheckedAt) = (day, payments, differences, now);

    private CheckedDay()
    {
    }

    public DateOnly Day { get; private set; }

    public int Payments { get; private set; }

    public int Differences { get; private set; }

    public DateTimeOffset CheckedAt { get; private set; }
}

public sealed class MoneyStand
{
    public MoneyStand(Guid id) => Id = id;

    private MoneyStand()
    {
    }

    public Guid Id { get; private set; }

    public bool IsLow { get; private set; }

    public DateTimeOffset ChangedAt { get; private set; }

    public bool Change(bool isLow, DateTimeOffset now)
    {
        if (IsLow == isLow)
        {
            return false;
        }

        (IsLow, ChangedAt) = (isLow, now);
        return true;
    }
}
