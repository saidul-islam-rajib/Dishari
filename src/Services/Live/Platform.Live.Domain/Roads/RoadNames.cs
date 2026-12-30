using Platform.Dangers;
using Platform.Live.Domain.Dangers;

namespace Platform.Live.Domain.Roads;

public sealed class RoadNames(IEnumerable<RoadLine> lines, double withinMetres)
{
    private const double AnyWay = 360;

    private readonly RoadLine[] _named = [.. lines.Where(line => line.Name is not null)];

    public string? Find(Place place, RoadKind road, RoadHeight height)
    {
        ArgumentNullException.ThrowIfNull(place);
        var plane = new Plane(place);
        return _named
            .Where(line => line.Road == road && line.Height == height)
            .Select(line => (line.Name, Spot: new Track([.. line.Points.Select(plane.ToFlat)])
                .FindNearest(default, default, withinMetres, AnyWay)))
            .Where(line => line.Spot is not null)
            .OrderBy(line => line.Spot!.Value.Metres)
            .FirstOrDefault().Name;
    }
}
