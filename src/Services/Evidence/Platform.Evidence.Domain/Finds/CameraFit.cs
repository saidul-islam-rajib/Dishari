namespace Platform.Evidence.Domain.Finds;

public sealed class CameraFit(FindRules rules, HoleTracker tracker)
{
    private const double TiltStep = 0.25;
    private const int Rounds = 2;

    private static readonly bool[] _ways = [false, true];

    public (RoadCamera Camera, IReadOnlyList<HoleTrack> Tracks) Find(SeenFilm film)
    {
        ArgumentNullException.ThrowIfNull(film);
        return _ways
            .SelectMany(looksBack => rules.TriedTiltDegrees
                .OrderBy(tilt => Math.Abs(tilt - rules.UsualTiltDegrees))
                .Select(tilt => Fit(film, RoadCamera.Usual(rules, film.Width, film.Height, tilt, looksBack))))
            .MaxBy(found => found.Tracks.Sum(track => track.Sightings.Count));
    }

    private (RoadCamera Camera, IReadOnlyList<HoleTrack> Tracks) Fit(SeenFilm film, RoadCamera camera)
    {
        var tracks = tracker.Follow(film, camera);

        for (var round = 0; round < Rounds && tracks.Count > 0; round++)
        {
            camera = FitTurn(FitHeight(camera, tracks), tracks);
            tracks = tracker.Follow(film, camera);
        }

        return (camera, tracks);
    }

    private RoadCamera FitHeight(RoadCamera camera, IReadOnlyList<HoleTrack> tracks)
    {
        var steps = (int)((rules.MostTiltDegrees - rules.LeastTiltDegrees) / TiltStep);
        var (_, height, tilt) = Enumerable.Range(0, steps + 1)
            .Select(step => rules.LeastTiltDegrees + (step * TiltStep))
            .Select(degrees => Try(camera, tracks, degrees))
            .MinBy(tried => tried.Fault);
        return camera with { Height = height, Tilt = double.DegreesToRadians(tilt) };
    }

    private (double Fault, double Height, double Tilt) Try(
        RoadCamera camera, IReadOnlyList<HoleTrack> tracks, double degrees)
    {
        var way = camera.LooksBack ? -1 : 1;
        var tilt = double.DegreesToRadians(degrees);
        var parts = new List<(double Weight, double Reach, double Passed)>();

        foreach (var track in tracks)
        {
            var seen = track.Sightings
                .Select(sighting => (Weight: track.WeightOf(sighting), Reach: camera.ReachOf(sighting.Box, tilt), sighting.Passed))
                .ToArray();

            if (seen.Any(sighting => sighting.Reach is not > 0))
            {
                return (double.PositiveInfinity, camera.Height, degrees);
            }

            var weights = seen.Sum(sighting => sighting.Weight);
            var reach = seen.Sum(sighting => sighting.Weight * sighting.Reach!.Value) / weights;
            var passed = seen.Sum(sighting => sighting.Weight * sighting.Passed) / weights;
            parts.AddRange(seen.Select(sighting =>
                (sighting.Weight, way * (sighting.Reach!.Value - reach), sighting.Passed - passed)));
        }

        var trust = Math.Pow(rules.MetreDoubt / rules.HeightDoubtMetres, 2);
        var height = Math.Clamp(
            ((trust * rules.UsualHeightMetres) - parts.Sum(part => part.Weight * part.Reach * part.Passed))
                / (trust + parts.Sum(part => part.Weight * part.Reach * part.Reach)),
            rules.LowestHeightMetres,
            rules.HighestHeightMetres);
        var fault = parts.Sum(part => part.Weight * Math.Pow(part.Passed + (height * part.Reach), 2))
            + (trust * Math.Pow(height - rules.UsualHeightMetres, 2))
            + Math.Pow(rules.MetreDoubt * (degrees - rules.UsualTiltDegrees) / rules.TiltDoubtDegrees, 2);
        return (fault, height, degrees);
    }

    private RoadCamera FitTurn(RoadCamera camera, IReadOnlyList<HoleTrack> tracks)
    {
        var (shared, spread) = (0d, 0d);

        foreach (var track in tracks)
        {
            var seen = track.Sightings
                .Select(sighting => (Weight: track.WeightOf(sighting), Ahead: Math.Abs(sighting.Spot.Ahead), sighting.Spot.Side))
                .ToArray();
            var weights = seen.Sum(sighting => sighting.Weight);
            var ahead = seen.Sum(sighting => sighting.Weight * sighting.Ahead) / weights;
            var side = seen.Sum(sighting => sighting.Weight * sighting.Side) / weights;
            shared += seen.Sum(sighting => sighting.Weight * (sighting.Ahead - ahead) * (sighting.Side - side));
            spread += seen.Sum(sighting => sighting.Weight * Math.Pow(sighting.Ahead - ahead, 2));
        }

        var trust = Math.Pow(rules.MetreDoubt / Math.Tan(double.DegreesToRadians(rules.TurnDoubtDegrees)), 2);
        return camera with { Turn = camera.Turn - ((camera.LooksBack ? -1 : 1) * shared / (spread + trust)) };
    }
}
