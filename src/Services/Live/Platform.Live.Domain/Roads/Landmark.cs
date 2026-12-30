using Platform.Dangers;
using Platform.Domain;

namespace Platform.Live.Domain.Roads;

public readonly record struct LandmarkId(Guid Value) : IEntityId<LandmarkId>
{
    public static LandmarkId From(Guid value) => new(value);
}

public sealed class Landmark : AggregateRoot<LandmarkId>
{
    public Landmark(LandmarkId id, string name, Place position)
        : base(id)
    {
        Name = name;
        Change(name, position);
    }

    private Landmark()
    {
    }

    public string Name { get; private set; } = string.Empty;

    public double Latitude { get; private set; }

    public double Longitude { get; private set; }

    public int Version { get; private set; }

    public Place Position => new(Latitude, Longitude);

    public void Change(string name, Place position)
    {
        ArgumentNullException.ThrowIfNull(position);
        Name = name;
        Latitude = position.Latitude;
        Longitude = position.Longitude;
        Version++;
    }
}
