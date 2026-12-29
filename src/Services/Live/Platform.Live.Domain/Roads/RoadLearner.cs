using Platform.Dangers;
using Platform.Live.Domain.Dangers;

namespace Platform.Live.Domain.Roads;

public sealed record RideFix(double Latitude, double Longitude, double AccuracyMetres, double Seconds, bool Pretended = false)
{
    public Place Place => new(Latitude, Longitude);
}

public sealed record RidePart(RoadKind Road, RoadHeight Height, IReadOnlyList<RideFix> Fixes, KeptLane? Kept = null);

public sealed record LearnedRoads(IReadOnlyList<RoadLine> New, IReadOnlyList<RoadLine> Better);

public sealed class RoadLearner(RoadLimits limits, Area area)
{
    private const double KmhInMetresPerSecond = 3.6;
    private const int SmoothTimes = 2;
    private const int ApartTimes = 10;

    private double SmallestStep => limits.StepMetres / 2;

    public LearnedRoads Learn(
        IReadOnlyList<RidePart> parts,
        IReadOnlyList<RoadLine> known,
        Func<Guid> nextId,
        DateTimeOffset at)
    {
        ArgumentNullException.ThrowIfNull(parts);
        ArgumentNullException.ThrowIfNull(known);
        ArgumentNullException.ThrowIfNull(nextId);
        List<RoadLine> added = [];
        HashSet<RoadLine> better = [];

        foreach (var part in parts)
        {
            foreach (var ridden in Clean(part.Fixes).Where(piece => piece.Count > 1))
            {
                var plane = new Plane(ridden[0]);
                var track = MoveToMiddle(Straighten(new Track([.. ridden.Select(plane.ToFlat)])), part.Kept);

                if (track.Length < limits.ShortestMetres)
                {
                    continue;
                }

                var lines = known.Concat(added)
                    .Where(line => line.Road == part.Road && line.Height == part.Height)
                    .Select(line => new KnownTrack(line, new Track([.. line.Points.Select(plane.ToFlat)])))
                    .ToArray();
                var matches = FindMatches(track, lines);

                foreach (var line in lines.Where(line => matches.Any(match => match?.Line == line)))
                {
                    Improve(line, track, part.Kept, plane, at);
                    better.Add(line.Line);
                }

                added.AddRange(FindNew(track, matches).Select(points => RoadLine.Create(
                    new RoadLineId(nextId()), part.Road, part.Height, ToPlaces(points, plane), at, LanesOf(part.Kept, 1))));
            }
        }

        better.ExceptWith(added);
        return new LearnedRoads(added, [.. better]);
    }

    private sealed record KnownTrack(RoadLine Line, Track Track);

    private sealed record Match(KnownTrack? Line, Flat Point);

    private IEnumerable<List<Place>> Clean(IReadOnlyList<RideFix> fixes)
    {
        List<Place> piece = [];
        RideFix? last = null;
        double? believedAt = null;

        foreach (var fix in fixes.Where(IsGood).OrderBy(fix => fix.Seconds))
        {
            if (last is not null && fix.Seconds - believedAt > limits.LongestGapSeconds)
            {
                yield return piece;
                piece = [];
                last = null;
            }

            if (last is not null)
            {
                var metres = last.Place.MetresTo(fix.Place);
                var seconds = fix.Seconds - last.Seconds;

                if (metres * KmhInMetresPerSecond > limits.FastestKmh * seconds)
                {
                    continue;
                }

                believedAt = fix.Seconds;

                if (metres < SmallestStep)
                {
                    continue;
                }
            }

            piece.Add(fix.Place);
            last = fix;
            believedAt = fix.Seconds;
        }

        yield return piece;
    }

    private bool IsGood(RideFix fix) =>
        !fix.Pretended
        && fix.Place.IsReal
        && double.IsFinite(fix.Seconds)
        && fix.AccuracyMetres >= 0
        && fix.AccuracyMetres <= limits.WidestMetres
        && area.Holds(fix.Place);

    private Track Straighten(Track ridden)
    {
        var track = ridden;

        for (var count = 0; count < SmoothTimes; count++)
        {
            track = track.Smooth();
        }

        return track.Resample(limits.StepMetres);
    }

    private Match?[] FindMatches(Track track, IReadOnlyList<KnownTrack> lines)
    {
        var apart = (int)Math.Ceiling(limits.SameMetres * ApartTimes / limits.StepMetres);
        var matches = new Match?[track.Points.Count];

        for (var index = 0; index < matches.Length; index++)
        {
            var point = track.Points[index];
            var way = track.WayAt(index);
            matches[index] = lines
                .Select(line => (Line: line, Found: line.Track.FindNearest(point, way, limits.SameMetres, limits.SameDegrees)))
                .Where(match => match.Found is not null)
                .OrderBy(match => match.Found!.Value.Metres)
                .Select(match => new Match(match.Line, match.Found!.Value.Point))
                .FirstOrDefault() ?? MatchItself(track, index, way, index - apart);
        }

        return matches;
    }

    private Match? MatchItself(Track track, int index, Flat way, int until)
    {
        for (var earlier = 0; earlier < until; earlier++)
        {
            if ((track.Points[earlier] - track.Points[index]).Length <= limits.SameMetres
                && way.DegreesTo(track.WayAt(earlier)) <= limits.SameDegrees)
            {
                return new Match(null, track.Points[earlier]);
            }
        }

        return null;
    }

    private Track MoveToMiddle(Track track, KeptLane? kept) =>
        kept is null ? track : track.MoveRight(kept.ShareToMiddle * limits.LaneMetres);

    private RoadLanes? LanesOf(KeptLane? kept, int rides) =>
        kept is null ? null : new RoadLanes(kept.Lanes, limits.LaneMetres, rides);

    private void Improve(KnownTrack known, Track ridden, KeptLane? kept, Plane plane, DateTimeOffset at)
    {
        var line = known.Line;
        var isWhole = IsWhole(known, ridden);

        if (kept is not null && line.Lanes?.Count != kept.Lanes && isWhole)
        {
            line.Learn(ToPlaces(Join(known, ridden, 0), plane), at, LanesOf(kept, 1));
        }
        else if (line.Lanes is not { } lanes)
        {
            line.Learn(ToPlaces(Join(known, ridden, line.Rides), plane), at);
        }
        else if (kept?.Lanes == lanes.Count)
        {
            line.Learn(
                ToPlaces(Join(known, ridden, lanes.Rides), plane),
                at,
                isWhole ? lanes with { Rides = lanes.Rides + 1 } : lanes);
        }
        else
        {
            line.Learn(line.Points, at, lanes);
        }
    }

    private bool IsWhole(KnownTrack line, Track ridden)
    {
        var old = line.Track.Resample(limits.StepMetres);
        var found = old.Points.Where((point, index) =>
            ridden.FindNearest(point, old.WayAt(index), limits.SameMetres, limits.SameDegrees) is not null).Count();
        return found >= old.Points.Count * limits.WholeLineShare;
    }

    private Track Join(KnownTrack line, Track ridden, int ridesBefore)
    {
        var old = line.Track.Resample(limits.StepMetres);
        var weight = 1.0 / (Math.Min(ridesBefore, limits.MostRidesCounted) + 1);
        return new Track(
        [
            .. old.Points.Select((point, index) =>
                ridden.FindNearest(point, old.WayAt(index), limits.SameMetres, limits.SameDegrees) is { } found
                    ? point + ((found.Point - point) * weight)
                    : point),
        ]);
    }

    private IEnumerable<Track> FindNew(Track track, Match?[] matches)
    {
        for (var from = 0; from < matches.Length; from++)
        {
            if (matches[from] is not null)
            {
                continue;
            }

            var to = from;

            while (to + 1 < matches.Length && matches[to + 1] is null)
            {
                to++;
            }

            IEnumerable<Flat> before = from > 0 ? [matches[from - 1]!.Point] : [];
            IEnumerable<Flat> after = to + 1 < matches.Length ? [matches[to + 1]!.Point] : [];
            var found = new Track([.. before, .. track.Points.Skip(from).Take(to - from + 1), .. after]);

            if (found.Length >= limits.ShortestMetres)
            {
                yield return found;
            }

            from = to;
        }
    }

    private Place[] ToPlaces(Track track, Plane plane) =>
        [.. track.Tidy(limits.TidyMetres).Points.Select(plane.ToPlace)];
}
