using Platform.Domain;

namespace Platform.Payments.Domain.Debts;

public readonly record struct DebtStandId(Guid Value) : IEntityId<DebtStandId>
{
    public static DebtStandId From(Guid value) => new(value);
}

public static class DebtErrorCodes
{
    public const string NothingOwed = "fees_owed.nothing_owed";
}

public sealed class DebtStand : AggregateRoot<DebtStandId>
{
    public DebtStand(DebtStandId id)
        : base(id)
    {
    }

    private DebtStand()
    {
    }

    public bool IsOver { get; private set; }

    public DateTimeOffset ChangedAt { get; private set; }

    public bool Change(bool isOver, DateTimeOffset now)
    {
        if (IsOver == isOver)
        {
            return false;
        }

        (IsOver, ChangedAt) = (isOver, now);
        return true;
    }
}
