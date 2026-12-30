using Platform.Domain;

namespace Platform.Identity.Domain.Riders;

public readonly record struct VehicleId(Guid Value) : IEntityId<VehicleId>
{
    public static VehicleId From(Guid value) => new(value);
}

public sealed record VehicleDetails
{
    public required string Kind { get; init; }

    public required string Brand { get; init; }

    public required string Model { get; init; }

    public required string Color { get; init; }

    public required int Year { get; init; }

    public required bool IsOwn { get; init; }

    public required byte[] PlateContent { get; init; }

    public required byte[] PlateIndex { get; init; }
}

public sealed class Vehicle : AggregateRoot<VehicleId>
{
    public Vehicle(VehicleId id, Guid accountId, VehicleDetails details, DateTimeOffset now)
        : base(id)
    {
        AccountId = accountId;
        AddedAt = now;
        Take(details);
    }

    private Vehicle()
    {
    }

    public Guid AccountId { get; private set; }

    public string Kind { get; private set; } = string.Empty;

    public string Brand { get; private set; } = string.Empty;

    public string Model { get; private set; } = string.Empty;

    public string Color { get; private set; } = string.Empty;

    public int Year { get; private set; }

    public bool IsOwn { get; private set; }

    public byte[] PlateContent { get; private set; } = [];

    public byte[] PlateIndex { get; private set; } = [];

    public DateTimeOffset AddedAt { get; private set; }

    public void Change(VehicleDetails details) => Take(details);

    public bool LooksLike(VehicleDetails details)
    {
        ArgumentNullException.ThrowIfNull(details);
        return (Kind, Brand, Model, Year, IsOwn) == (details.Kind, details.Brand, details.Model, details.Year, details.IsOwn)
            && PlateIndex.AsSpan().SequenceEqual(details.PlateIndex);
    }

    private void Take(VehicleDetails details)
    {
        ArgumentNullException.ThrowIfNull(details);
        Kind = details.Kind;
        Brand = details.Brand;
        Model = details.Model;
        Color = details.Color;
        Year = details.Year;
        IsOwn = details.IsOwn;
        PlateContent = details.PlateContent;
        PlateIndex = details.PlateIndex;
    }
}
