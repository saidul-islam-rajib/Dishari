using Platform.Evidence.Domain.Rides;

namespace Platform.Evidence.Domain.Finds;

public sealed record FilmHole(
    string Type, double Certainty, TrackPoint Point, double WidthMetres, IReadOnlyList<Sighting> Sightings)
{
    public IReadOnlyList<Sighting> Best(FindRules rules)
    {
        ArgumentNullException.ThrowIfNull(rules);
        return [.. Sightings
            .OrderBy(sighting => sighting.Box.IsCut(rules.EdgeShare))
            .ThenBy(sighting => Math.Abs(Math.Abs(sighting.Spot.Ahead) - rules.ClearAheadMetres))
            .Take(rules.PicturesAHole)];
    }
}

public sealed class FilmHoles(FindRules rules, long longestGapMs)
{
    public IReadOnlyList<FilmHole> Find(SeenFilm film, IReadOnlyList<TrackPoint> points)
    {
        var line = new RideLine(points, longestGapMs, rules.DirectionMetres);
        var (_, tracks) = new CameraFit(rules, new HoleTracker(rules, line)).Find(film);
        return [.. tracks.OrderBy(track => track.Metres).Select(track => new FilmHole(
            track.FindType(),
            track.Sightings.Average(sighting => sighting.Certainty),
            line.Move(track.Metres, track.Side),
            track.Width,
            track.Sightings))];
    }
}
