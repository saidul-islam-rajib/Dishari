using Platform.Domain;

namespace Platform.Identity.Domain.Rules;

public readonly record struct VehicleRuleId(Guid Value) : IEntityId<VehicleRuleId>
{
    public static VehicleRuleId From(Guid value) => new(value);
}

public static class RuleErrorCodes
{
    public const string UnknownVehicle = "papers.unknown_vehicle";
    public const string UnknownPaper = "papers.unknown_paper";
    public const string UnknownRefusal = "papers.unknown_refusal";
}

public sealed record PaperNeed(string Paper, DateOnly? From = null)
{
    public bool IsNeeded(DateOnly today) => From is not { } from || from <= today;
}

public sealed record VehicleNeeds(string Vehicle, int Seats, bool IsOffered, IReadOnlyList<PaperNeed> Papers);

public sealed class VehicleRule : AggregateRoot<VehicleRuleId>
{
    public VehicleRule(VehicleRuleId id, VehicleNeeds needs, DateTimeOffset now)
        : base(id)
    {
        ArgumentNullException.ThrowIfNull(needs);
        Vehicle = needs.Vehicle;
        Take(needs, now);
    }

    private VehicleRule()
    {
    }

    public string Vehicle { get; private set; } = string.Empty;

    public int Seats { get; private set; }

    public bool IsOffered { get; private set; }

    public IReadOnlyList<PaperNeed> Papers { get; private set; } = [];

    public int Version { get; private set; } = 1;

    public DateTimeOffset ChangedAt { get; private set; }

    public void Change(VehicleNeeds needs, DateTimeOffset now)
    {
        Take(needs, now);
        Version++;
    }

    public VehicleNeeds ToNeeds() => new(Vehicle, Seats, IsOffered, Papers);

    private void Take(VehicleNeeds needs, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(needs);
        ChangedAt = now;
        Seats = needs.Seats;
        IsOffered = needs.IsOffered;
        Papers = [.. needs.Papers];
    }
}
