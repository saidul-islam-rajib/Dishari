using Platform.Domain;

namespace Platform.Rides.Domain.Trips;

public readonly record struct CheckCaseId(Guid Value) : IEntityId<CheckCaseId>
{
    public static CheckCaseId From(Guid value) => new(value);
}

public sealed record CheckRule(string Name, TimeOnly From, TimeOnly To, long LeastPaisa, int RidesBelow);

public sealed class CheckCase : AggregateRoot<CheckCaseId>
{
    public CheckCase(CheckCaseId id, CheckRule rule)
        : base(id) => Rule = rule;

    private CheckCase()
    {
    }

    public CheckRule Rule { get; private set; } = null!;

    public int Version { get; private set; } = 1;

    public void Change(CheckRule rule)
    {
        Rule = rule;
        Version++;
    }

    public bool Fits(TimeOnly at, long paisa, int rides) =>
        (Rule.From == Rule.To || at.IsBetween(Rule.From, Rule.To)) && paisa >= Rule.LeastPaisa && rides < Rule.RidesBelow;
}
