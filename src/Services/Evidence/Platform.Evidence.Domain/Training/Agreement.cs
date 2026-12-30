namespace Platform.Evidence.Domain.Training;

public sealed record Agreement(double LeastOverlap)
{
    public bool Holds(Marking first, Marking second)
    {
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(second);
        return first.Answer == second.Answer
            && first.Light == second.Light
            && first.Weather == second.Weather
            && first.Boxes.Count == second.Boxes.Count
            && CountPairs(first.Boxes, second.Boxes) == first.Boxes.Count;
    }

    public static double OverlapOf(MarkedBox first, MarkedBox second)
    {
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(second);
        var shared = Shared(first.Left, first.Width, second.Left, second.Width)
            * Shared(first.Top, first.Height, second.Top, second.Height);
        return shared / ((first.Width * first.Height) + (second.Width * second.Height) - shared);
    }

    private int CountPairs(IReadOnlyList<MarkedBox> first, IReadOnlyList<MarkedBox> second)
    {
        var pairs = first
            .SelectMany((box, own) => second.Select((other, theirs) => (own, theirs, Overlap: Compare(box, other))))
            .Where(pair => pair.Overlap >= LeastOverlap)
            .OrderByDescending(pair => pair.Overlap);
        var used = (Own: new HashSet<int>(), Theirs: new HashSet<int>());

        foreach (var (own, theirs, _) in pairs)
        {
            if (!used.Own.Contains(own) && used.Theirs.Add(theirs))
            {
                used.Own.Add(own);
            }
        }

        return used.Own.Count;
    }

    private static double Compare(MarkedBox first, MarkedBox second) =>
        first.Type == second.Type ? OverlapOf(first, second) : 0;

    private static double Shared(double start, double length, double otherStart, double otherLength) =>
        Math.Max(0, Math.Min(start + length, otherStart + otherLength) - Math.Max(start, otherStart));
}
