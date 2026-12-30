namespace Platform.Evidence.Domain.Finds;

public sealed record Sighting(long AtMs, double Passed, SeenBox Box, IReadOnlyList<SeenFind> Finds, RoadSpot Spot)
{
    public double Metres => Passed + Spot.Ahead;

    public double Certainty => Finds.Max(find => find.Certainty);
}

public sealed class HoleTrack(FindRules rules, Sighting first)
{
    private readonly List<Sighting> _sightings = [first];

    public IReadOnlyList<Sighting> Sightings => _sightings;

    public double Metres => Average(sighting => sighting.Metres);

    public double Side => Average(sighting => sighting.Spot.Side);

    public double Width => Average(sighting => sighting.Spot.Width);

    public bool IsSure =>
        _sightings.Count >= rules.FewestLooks
        && _sightings[^1].Passed - _sightings[0].Passed >= rules.LeastSeenMetres
        && Math.Abs(FindDrift()) <= rules.MostDrift;

    public void Add(Sighting sighting) => _sightings.Add(sighting);

    public double? DistanceTo(Sighting sighting)
    {
        ArgumentNullException.ThrowIfNull(sighting);

        if (sighting.Passed - _sightings[^1].Passed > rules.LongestGapMetres)
        {
            return null;
        }

        var ahead = Math.Abs(sighting.Metres - Metres)
            / (rules.AheadGateMetres + (rules.AheadGateShare * Math.Abs(sighting.Spot.Ahead)));
        var side = Math.Abs(sighting.Spot.Side - Side) / rules.SideGateMetres;
        return ahead > 1 || side > 1 ? null : double.Hypot(ahead, side);
    }

    public string FindType() => _sightings
        .SelectMany(sighting => sighting.Finds)
        .GroupBy(find => find.Type)
        .OrderByDescending(finds => finds.Sum(find => find.Certainty))
        .ThenBy(finds => finds.Key, StringComparer.Ordinal)
        .First()
        .Key;

    public double WeightOf(Sighting sighting)
    {
        ArgumentNullException.ThrowIfNull(sighting);
        var clear = 1 / (1 + Math.Pow(sighting.Spot.Ahead / rules.ClearAheadMetres, 4));
        return sighting.Box.IsCut(rules.EdgeShare) ? clear * rules.EdgeShare : clear;
    }

    private double Average(Func<Sighting, double> value)
    {
        var weights = _sightings.Sum(WeightOf);
        return _sightings.Sum(sighting => WeightOf(sighting) * value(sighting)) / weights;
    }

    private double FindDrift()
    {
        var passed = _sightings.Average(sighting => sighting.Passed);
        var metres = _sightings.Average(sighting => sighting.Metres);
        return _sightings.Sum(sighting => (sighting.Passed - passed) * (sighting.Metres - metres))
            / _sightings.Sum(sighting => Math.Pow(sighting.Passed - passed, 2));
    }
}

public sealed class HoleTracker(FindRules rules, RideLine line)
{
    public IReadOnlyList<HoleTrack> Follow(SeenFilm film, RoadCamera camera)
    {
        ArgumentNullException.ThrowIfNull(film);
        ArgumentNullException.ThrowIfNull(camera);
        var tracks = new List<HoleTrack>();
        var last = double.NegativeInfinity;

        foreach (var look in film.Looks.OrderBy(look => look.AtMs))
        {
            if (line.MetresAt(look.AtMs) is { } passed && passed - last >= rules.LeastStepMetres)
            {
                last = passed;
                Add(tracks, [.. See(look, passed, camera)]);
            }
        }

        return [.. tracks.Where(track => track.IsSure)];
    }

    private void Add(List<HoleTrack> tracks, IReadOnlyList<Sighting> seen)
    {
        var left = seen.ToHashSet();
        var free = tracks.ToHashSet();
        var pairs = tracks
            .SelectMany(track => seen.Select(sighting => (Track: track, Sighting: sighting, Distance: track.DistanceTo(sighting))))
            .Where(pair => pair.Distance is not null)
            .OrderBy(pair => pair.Distance)
            .ToArray();

        foreach (var (track, sighting, _) in pairs)
        {
            if (left.Contains(sighting) && free.Remove(track))
            {
                left.Remove(sighting);
                track.Add(sighting);
            }
        }

        tracks.AddRange(seen.Where(left.Contains).Select(sighting => new HoleTrack(rules, sighting)));
    }

    private IEnumerable<Sighting> See(SeenLook look, double passed, RoadCamera camera)
    {
        var groups = new List<List<SeenFind>>();

        foreach (var find in look.Finds.OrderByDescending(find => find.Certainty))
        {
            if (groups.FirstOrDefault(group => group[0].Box.SharedWith(find.Box) >= rules.SameSpotShare) is { } same)
            {
                same.Add(find);
            }
            else
            {
                groups.Add([find]);
            }
        }

        foreach (var group in groups)
        {
            if (camera.Locate(group[0].Box) is { } spot && Math.Abs(spot.Ahead) <= rules.MostAheadMetres)
            {
                var side = spot.Side - line.SideOfRoad(passed, spot.Ahead);
                yield return new Sighting(look.AtMs, passed, group[0].Box, group, spot with { Side = side });
            }
        }
    }
}
