using Platform.Dangers;
using Platform.Live.Domain.DangerTypes;

namespace Platform.Live.Domain.Dangers;

public sealed class CoveredHoles(IReadOnlyDictionary<string, DangerTypeDefinition> types, int withinMetres)
{
    public IReadOnlyDictionary<DangerId, string> Find(IReadOnlyList<Danger> warning)
    {
        ArgumentNullException.ThrowIfNull(warning);
        var covers = warning.Where(danger => types[danger.Type].OverHole is not null).ToArray();
        var holes = covers.Length == 0 ? [] : warning.Where(danger => types[danger.Type].Sized);

        return holes
            .Select(hole => (hole.Id, Cover: covers.FirstOrDefault(cover => Covers(cover, hole))))
            .Where(found => found.Cover is not null)
            .ToDictionary(found => found.Id, found => types[found.Cover!.Type].OverHole!);
    }

    private bool Covers(Danger cover, Danger hole)
    {
        var over = cover.Facts.Details;
        var under = hole.Facts.Details;
        return over.Height == under.Height
            && over.Road == under.Road
            && (over.CoversDirectionOf(under) || under.CoversDirectionOf(over))
            && over.Place.MetresTo(under.Place) <= withinMetres;
    }
}
