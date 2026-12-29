namespace Platform.Live.Domain.Roads;

internal readonly record struct Nearest(Flat Point, double Metres);

internal sealed class Track(IReadOnlyList<Flat> points)
{
    public IReadOnlyList<Flat> Points => points;

    public double Length => points.Zip(points.Skip(1), (from, to) => (to - from).Length).Sum();

    public Flat WayAt(int index) =>
        points[Math.Min(index + 1, points.Count - 1)] - points[Math.Max(index - 1, 0)];

    public Nearest? FindNearest(Flat point, Flat way, double withinMetres, double withinDegrees)
    {
        Nearest? best = null;

        for (var index = 1; index < points.Count; index++)
        {
            var from = points[index - 1];
            var piece = points[index] - from;
            var length = piece.Dot(piece);

            if (length == 0 || way.DegreesTo(piece) > withinDegrees)
            {
                continue;
            }

            var spot = from + (piece * Math.Clamp((point - from).Dot(piece) / length, 0, 1));
            var metres = (point - spot).Length;

            if (metres <= withinMetres && metres < (best?.Metres ?? double.MaxValue))
            {
                best = new Nearest(spot, metres);
            }
        }

        return best;
    }

    public Track MoveRight(double metres) => new(
    [
        .. points.Select((point, index) =>
        {
            var way = WayAt(index);
            return way.Length == 0 ? point : point + (new Flat(way.North, -way.East) * (metres / way.Length));
        }),
    ]);

    public Track Smooth() => new(
    [
        .. points.Select((point, index) => index == 0 || index == points.Count - 1
            ? point
            : (points[index - 1] * 0.25) + (point * 0.5) + (points[index + 1] * 0.25)),
    ]);

    public Track Resample(double step)
    {
        List<Flat> spots = [points[0]];
        var waiting = step;

        for (var index = 1; index < points.Count; index++)
        {
            var from = points[index - 1];
            var piece = points[index] - from;
            var at = waiting;

            for (; at < piece.Length; at += step)
            {
                spots.Add(from + (piece * (at / piece.Length)));
            }

            waiting = at - piece.Length;
        }

        if ((points[^1] - spots[^1]).Length > 0)
        {
            spots.Add(points[^1]);
        }

        return new Track(spots);
    }

    public Track Tidy(double metres)
    {
        var kept = new SortedSet<int> { 0, points.Count - 1 };
        var waiting = new Stack<(int From, int To)>([(0, points.Count - 1)]);

        while (waiting.TryPop(out var part))
        {
            var line = new Track([points[part.From], points[part.To]]);
            var (furthest, index) = Enumerable.Range(part.From + 1, Math.Max(0, part.To - part.From - 1))
                .Select(index => (Metres: line.MetresTo(points[index]), Index: index))
                .DefaultIfEmpty()
                .MaxBy(found => found.Metres);

            if (furthest > metres)
            {
                kept.Add(index);
                waiting.Push((part.From, index));
                waiting.Push((index, part.To));
            }
        }

        return new Track([.. kept.Select(index => points[index])]);
    }

    private double MetresTo(Flat point) =>
        FindNearest(point, default, double.MaxValue, double.MaxValue)?.Metres ?? (point - points[0]).Length;
}
